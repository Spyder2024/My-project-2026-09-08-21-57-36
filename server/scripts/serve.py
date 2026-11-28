"""TCP Simulation Server for tinyGPT on Port 5555.

Accepts synchronous single-client TCP connections, rejects concurrent connections
with structured error lines, and streams deterministic forward-pass trace events.
"""

from __future__ import annotations

import argparse
import os
import select
import socket
import sys
from typing import Any, Dict, Optional, Tuple

try:
    from tinygpt.protocol import (
        MAX_LINE_BYTES,
        ProtocolError,
        parse_and_validate_line,
        serialize_line,
    )
    from tinygpt.trace_emitter import TraceEmitter
except ImportError:
    from server.tinygpt.protocol import (
        MAX_LINE_BYTES,
        ProtocolError,
        parse_and_validate_line,
        serialize_line,
    )
    from server.tinygpt.trace_emitter import TraceEmitter


class SimulationServer:
    """TCP simulation server for streaming tinyGPT trace events."""

    def __init__(
        self,
        host: str = "0.0.0.0",
        port: int = 5555,
        weights_dir: Optional[str] = None,
    ) -> None:
        self.host = host
        self.port = port
        if weights_dir is None:
            base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
            weights_dir = os.path.join(base_dir, "weights")
        self.weights_dir = weights_dir

        weights_path = os.path.join(self.weights_dir, "exported.npz")
        config_path = os.path.join(self.weights_dir, "config.json")
        vocab_path = os.path.join(self.weights_dir, "vocab.json")

        self.emitter = TraceEmitter(
            weights_path=weights_path,
            config_path=config_path,
            vocab_path=vocab_path,
        )

        self.server_sock: Optional[socket.socket] = None
        self.active_client: Optional[socket.socket] = None
        self.active_addr: Optional[Tuple[str, int]] = None
        self.client_buffer = bytearray()
        self.running = False

    def start(self, backlog: int = 5) -> None:
        """Binds and starts listening on TCP port."""
        self.server_sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        self.server_sock.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
        self.server_sock.bind((self.host, self.port))
        self.server_sock.listen(backlog)
        self.server_sock.setblocking(False)
        self.running = True

    def stop(self) -> None:
        """Stops the server and closes all open sockets."""
        self.running = False
        self._close_active_client()
        if self.server_sock:
            try:
                self.server_sock.close()
            except Exception:
                pass
            self.server_sock = None

    def _close_active_client(self) -> None:
        if self.active_client:
            try:
                self.active_client.close()
            except Exception:
                pass
            self.active_client = None
            self.active_addr = None
            self.client_buffer = bytearray()

    def _reject_connection(self, client_sock: socket.socket) -> None:
        """Immediately rejects a concurrent connection with structured error line."""
        err_line = serialize_line({
            "type": "error",
            "code": "SERVER_BUSY",
            "message": "Another client is currently connected",
        })
        try:
            client_sock.sendall(err_line)
        except Exception:
            pass
        finally:
            try:
                client_sock.close()
            except Exception:
                pass

    def _send_error(self, code: str, message: str) -> None:
        if not self.active_client:
            return
        err_line = serialize_line({
            "type": "error",
            "code": code,
            "message": message,
        })
        try:
            self.active_client.sendall(err_line)
        except (BrokenPipeError, ConnectionResetError, OSError):
            self._close_active_client()

    def _check_and_reject_concurrent(self) -> None:
        """Polls server socket to immediately reject any concurrent client knocking during generation."""
        if not self.server_sock:
            return
        try:
            r, _, _ = select.select([self.server_sock], [], [], 0)
            if r:
                second_sock, _ = self.server_sock.accept()
                self._reject_connection(second_sock)
        except Exception:
            pass

    def _handle_run(self, cmd: Dict[str, Any]) -> None:
        if not self.active_client:
            return

        prompt = cmd["prompt"]
        max_tokens = cmd["max_tokens"]
        temperature = cmd["temperature"]
        top_k = cmd.get("top_k")
        seed = cmd["seed"]

        try:
            for event in self.emitter.emit_trace(
                prompt=prompt,
                max_tokens=max_tokens,
                temperature=temperature,
                seed=seed,
                top_k=top_k,
            ):
                self._check_and_reject_concurrent()
                if not self.active_client:
                    break
                line_bytes = serialize_line(event)
                self.active_client.sendall(line_bytes)
        except (BrokenPipeError, ConnectionResetError, OSError):
            self._close_active_client()
        except Exception as e:
            try:
                self._send_error("GENERATION_ERROR", str(e))
            except Exception:
                self._close_active_client()

    def _handle_stop(self) -> None:
        if not self.active_client:
            return
        reply = serialize_line({"type": "stopped"})
        try:
            self.active_client.sendall(reply)
        except (BrokenPipeError, ConnectionResetError, OSError):
            self._close_active_client()

    def step(self, timeout: float = 0.05) -> None:
        """Performs a single select/accept/recv iteration."""
        if not self.server_sock or not self.running:
            return

        readers = [self.server_sock]
        if self.active_client:
            readers.append(self.active_client)

        try:
            readable, _, _ = select.select(readers, [], [], timeout)
        except (OSError, ValueError):
            return

        for r in readable:
            if r is self.server_sock:
                try:
                    sock, addr = self.server_sock.accept()
                except (BlockingIOError, OSError):
                    continue

                if self.active_client is None:
                    self.active_client = sock
                    self.active_addr = addr
                    self.client_buffer = bytearray()
                    self.active_client.setblocking(True)
                else:
                    self._reject_connection(sock)

            elif r is self.active_client:
                try:
                    chunk = self.active_client.recv(4096)
                except (ConnectionResetError, BrokenPipeError, OSError):
                    self._close_active_client()
                    continue

                if not chunk:
                    self._close_active_client()
                    continue

                self.client_buffer.extend(chunk)

                if len(self.client_buffer) > MAX_LINE_BYTES and b"\n" not in self.client_buffer:
                    self._send_error("LINE_TOO_LARGE", f"Line size exceeds maximum allowed {MAX_LINE_BYTES} bytes")
                    self.client_buffer.clear()
                    continue

                while b"\n" in self.client_buffer:
                    line, _, remainder = self.client_buffer.partition(b"\n")
                    self.client_buffer = bytearray(remainder)

                    if len(line) > MAX_LINE_BYTES:
                        self._send_error("LINE_TOO_LARGE", f"Line size {len(line)} exceeds maximum allowed 1MB")
                        continue

                    try:
                        cmd = parse_and_validate_line(line)
                    except ProtocolError as pe:
                        self._send_error(pe.code, pe.message)
                        continue
                    except Exception as e:
                        self._send_error("SERVER_ERROR", str(e))
                        continue

                    if cmd["type"] == "run":
                        self._handle_run(cmd)
                    elif cmd["type"] == "stop":
                        self._handle_stop()

    def serve_forever(self) -> None:
        """Runs the server event loop until interrupted or stopped."""
        if not self.server_sock:
            self.start()
        try:
            while self.running:
                self.step(timeout=0.1)
        finally:
            self.stop()


def main() -> None:
    parser = argparse.ArgumentParser(description="tinyGPT TCP Simulation Server (Port 5555)")
    parser.add_argument("--host", type=str, default="0.0.0.0", help="Host address to bind (default: 0.0.0.0)")
    parser.add_argument("--port", type=int, default=5555, help="Port to bind (default: 5555)")
    parser.add_argument("--weights-dir", type=str, default=None, help="Directory containing exported weights")
    args = parser.parse_args()

    server = SimulationServer(host=args.host, port=args.port, weights_dir=args.weights_dir)
    print(f"[*] Starting tinyGPT TCP Simulation Server on {args.host}:{args.port}...")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\n[*] Server shutdown requested by user.")
        server.stop()
    print("[*] Server terminated cleanly.")


if __name__ == "__main__":
    main()
