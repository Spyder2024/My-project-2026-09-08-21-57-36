"""Integration tests for tinyGPT TCP Simulation Server (Port 5555).

Tests:
1. Event Order & Completeness (all 10 events over live TCP socket)
2. Determinism Across Server Restarts
3. Validation & Error Resilience (connection kept open)
4. Single-Client Enforcement & Reconnect
5. Golden Fixture Byte Identity
"""

from __future__ import annotations

import json
import os
import socket
import threading
import time
from typing import Any, Dict, List, Tuple

import pytest

try:
    from scripts.client_cli import run_client
    from scripts.serve import SimulationServer
except ImportError:
    from server.scripts.client_cli import run_client
    from server.scripts.serve import SimulationServer


class SocketLineReader:
    """Helper to buffer and read newline-delimited lines from a socket."""

    def __init__(self, sock: socket.socket, timeout: float = 3.0) -> None:
        self.sock = sock
        self.sock.settimeout(timeout)
        self.buf = bytearray()

    def readline(self) -> str:
        while b"\n" not in self.buf:
            chunk = self.sock.recv(4096)
            if not chunk:
                break
            self.buf.extend(chunk)

        if b"\n" in self.buf:
            line, _, remainder = self.buf.partition(b"\n")
            self.buf = bytearray(remainder)
            return line.decode("utf-8")

        res = self.buf.decode("utf-8")
        self.buf.clear()
        return res


def send_cmd(sock: socket.socket, cmd: Dict[str, Any]) -> None:
    line = json.dumps(cmd, sort_keys=True) + "\n"
    sock.sendall(line.encode("utf-8"))


@pytest.fixture
def running_server():
    """Spins up a SimulationServer on an ephemeral port in a daemon thread."""
    server = SimulationServer(host="127.0.0.1", port=0)
    server.start()
    actual_port = server.server_sock.getsockname()[1]

    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    time.sleep(0.05)

    yield "127.0.0.1", actual_port

    server.stop()


def test_event_order_and_completeness(running_server: Tuple[str, int]) -> None:
    """1. Event Order & Completeness: Real TCP socket run returns all 10 event types in exact protocol order."""
    host, port = running_server

    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.connect((host, port))
    reader = SocketLineReader(sock, timeout=5.0)

    # Prompt length 15 with max_tokens=3 forces context_shift on step 1 & 2
    prompt = "To be or not to"
    send_cmd(
        sock,
        {
            "type": "run",
            "prompt": prompt,
            "max_tokens": 3,
            "temperature": 0.0,
            "seed": 42,
        },
    )

    events: List[Dict[str, Any]] = []
    while True:
        line = reader.readline()
        if not line:
            break
        ev = json.loads(line)
        events.append(ev)
        # 3 tokens generation produces 71 events when 2 context_shifts occur
        if ev.get("event") == "sampled" and ev.get("step") == 2:
            # Step 2 may have an accompanying context_shift
            time.sleep(0.05)
            next_line = reader.readline()
            if next_line:
                events.append(json.loads(next_line))
            break

    sock.close()

    event_names = [e["event"] for e in events]
    unique_events = set(event_names)

    # All 10 event types must be present
    required_events = {
        "hello",
        "tokenize",
        "embeddings",
        "qkv",
        "attn_row",
        "mlp_hidden",
        "residual",
        "logits",
        "sampled",
        "context_shift",
    }
    missing = required_events - unique_events
    assert not missing, f"Missing required trace event types: {missing}"

    # Verify header handshake sequence
    assert event_names[0] == "hello"
    assert event_names[1] == "tokenize"

    # Verify per-step order: embeddings -> (qkv, attn_row)*4 -> mlp_hidden -> residual (per layer) -> logits -> sampled -> [context_shift]
    idx = 2
    for step in range(3):
        assert events[idx]["event"] == "embeddings"
        assert events[idx]["step"] == step
        idx += 1

        for l in range(2):
            for h in range(4):
                assert events[idx]["event"] == "qkv"
                assert events[idx]["layer"] == l
                assert events[idx]["head"] == h
                idx += 1

                assert events[idx]["event"] == "attn_row"
                assert events[idx]["layer"] == l
                assert events[idx]["head"] == h
                idx += 1

            assert events[idx]["event"] == "mlp_hidden"
            assert events[idx]["layer"] == l
            idx += 1

            assert events[idx]["event"] == "residual"
            assert events[idx]["layer"] == l
            idx += 1

        assert events[idx]["event"] == "logits"
        assert events[idx]["step"] == step
        idx += 1

        assert events[idx]["event"] == "sampled"
        assert events[idx]["step"] == step
        idx += 1

        if idx < len(events) and events[idx]["event"] == "context_shift":
            assert events[idx]["step"] == step
            idx += 1


def test_determinism_across_server_restarts() -> None:
    """2. Determinism Across Server Restarts: Identical prompt and seed across two server restarts produce byte-identical streams."""
    prompt = "Shall I compare thee to a summer's day?"
    cmd = {
        "type": "run",
        "prompt": prompt,
        "max_tokens": 10,
        "temperature": 0.8,
        "seed": 7777,
    }

    # Run 1: Server 1
    server1 = SimulationServer(host="127.0.0.1", port=0)
    server1.start()
    port1 = server1.server_sock.getsockname()[1]
    t1 = threading.Thread(target=server1.serve_forever, daemon=True)
    t1.start()
    time.sleep(0.05)

    _, _, lines1 = run_client(
        host="127.0.0.1",
        port=port1,
        prompt=prompt,
        max_tokens=10,
        temperature=0.8,
        seed=7777,
    )
    server1.stop()

    # Run 2: Server 2 (Fresh server instance)
    server2 = SimulationServer(host="127.0.0.1", port=0)
    server2.start()
    port2 = server2.server_sock.getsockname()[1]
    t2 = threading.Thread(target=server2.serve_forever, daemon=True)
    t2.start()
    time.sleep(0.05)

    _, _, lines2 = run_client(
        host="127.0.0.1",
        port=port2,
        prompt=prompt,
        max_tokens=10,
        temperature=0.8,
        seed=7777,
    )
    server2.stop()

    assert len(lines1) == len(lines2)
    assert len(lines1) > 0
    for i, (l1, l2) in enumerate(zip(lines1, lines2)):
        assert l1 == l2, f"Line mismatch across restarts at index {i}"

    bytes1 = "\n".join(lines1).encode("utf-8")
    bytes2 = "\n".join(lines2).encode("utf-8")
    assert bytes1 == bytes2, "Stream bytes across restarts are not byte-identical"


def test_validation_and_error_resilience(running_server: Tuple[str, int]) -> None:
    """3. Validation & Error Resilience: Malformed commands return structured error replies without dropping socket."""
    host, port = running_server

    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.connect((host, port))
    reader = SocketLineReader(sock, timeout=3.0)

    # 1. Malformed JSON
    sock.sendall(b"this is definitely not json\n")
    err1 = json.loads(reader.readline())
    assert err1["type"] == "error"
    assert err1["code"] == "MALFORMED_JSON"

    # 2. Unknown command
    sock.sendall(b'{"type": "unknown_action"}\n')
    err2 = json.loads(reader.readline())
    assert err2["type"] == "error"
    assert err2["code"] == "UNKNOWN_COMMAND"

    # 3. Empty prompt
    send_cmd(sock, {"type": "run", "prompt": "", "max_tokens": 5, "temperature": 0.0, "seed": 42})
    err3 = json.loads(reader.readline())
    assert err3["type"] == "error"
    assert err3["code"] == "INVALID_FIELD"

    # 4. Out-of-range max_tokens (> 512)
    send_cmd(sock, {"type": "run", "prompt": "Hi", "max_tokens": 1000, "temperature": 0.0, "seed": 42})
    err4 = json.loads(reader.readline())
    assert err4["type"] == "error"
    assert err4["code"] == "INVALID_FIELD"

    # 5. Negative temperature (< 0)
    send_cmd(sock, {"type": "run", "prompt": "Hi", "max_tokens": 5, "temperature": -0.5, "seed": 42})
    err5 = json.loads(reader.readline())
    assert err5["type"] == "error"
    assert err5["code"] == "INVALID_FIELD"

    # 6. 'stop' command returns 'stopped'
    send_cmd(sock, {"type": "stop"})
    stopped = json.loads(reader.readline())
    assert stopped["type"] == "stopped"

    # 7. Socket is STILL alive and usable: valid 'run' command succeeds on the same connection!
    send_cmd(sock, {"type": "run", "prompt": "Hi", "max_tokens": 2, "temperature": 0.0, "seed": 42})
    first_ev = json.loads(reader.readline())
    assert first_ev["event"] == "hello"

    sock.close()


def test_single_client_enforcement_and_reconnect(running_server: Tuple[str, int]) -> None:
    """4. Single-Client Enforcement & Reconnect: 2nd concurrent client is rejected; new client can connect after disconnect."""
    host, port = running_server

    # Connect Client 1
    c1 = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    c1.connect((host, port))
    reader1 = SocketLineReader(c1, timeout=3.0)

    # Handshake / ping Client 1
    send_cmd(c1, {"type": "stop"})
    res1 = json.loads(reader1.readline())
    assert res1["type"] == "stopped"

    # Connect Client 2 while Client 1 is active -> must receive error and be closed
    c2 = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    c2.connect((host, port))
    reader2 = SocketLineReader(c2, timeout=3.0)

    err2 = json.loads(reader2.readline())
    assert err2["type"] == "error"
    assert err2["code"] == "SERVER_BUSY"

    # Confirm Client 2 connection is closed by server
    rem = c2.recv(1024)
    assert rem == b""
    c2.close()

    # Confirm Client 1 is STILL fully operational
    send_cmd(c1, {"type": "stop"})
    res1_again = json.loads(reader1.readline())
    assert res1_again["type"] == "stopped"

    # Disconnect Client 1
    c1.close()
    time.sleep(0.1)

    # Connect Client 3 -> Should be accepted cleanly now that Client 1 has disconnected
    c3 = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    c3.connect((host, port))
    reader3 = SocketLineReader(c3, timeout=3.0)

    send_cmd(c3, {"type": "stop"})
    res3 = json.loads(reader3.readline())
    assert res3["type"] == "stopped"
    c3.close()


def test_golden_fixture_byte_identity() -> None:
    """5. Golden Fixture Byte Identity: serve.py output matches golden_trace.jsonl byte-for-byte."""
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    golden_path = os.path.join(base_dir, "fixtures", "golden_trace.jsonl")
    assert os.path.exists(golden_path), f"Golden fixture missing at {golden_path}"

    with open(golden_path, "rb") as f:
        expected_bytes = f.read()

    server = SimulationServer(host="127.0.0.1", port=0)
    server.start()
    port = server.server_sock.getsockname()[1]
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    time.sleep(0.05)

    try:
        _, _, lines = run_client(
            host="127.0.0.1",
            port=port,
            prompt="To be",
            max_tokens=3,
            temperature=0.0,
            seed=42,
        )
        actual_bytes = ("\n".join(lines) + "\n").encode("utf-8")
        assert actual_bytes == expected_bytes, "Live TCP stream does not match golden_trace.jsonl byte-for-byte"
    finally:
        server.stop()
