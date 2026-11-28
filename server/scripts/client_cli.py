"""CLI client for tinyGPT TCP Simulation Server.

Connects to port 5555, sends a 'run' command, streams trace events,
prints generated output and an event summary, and optionally saves raw JSONL.
"""

from __future__ import annotations

import argparse
import json
import select
import socket
import sys
import time
from typing import Any, Dict, List, Optional, Tuple


def run_client(
    host: str = "127.0.0.1",
    port: int = 5555,
    prompt: str = "To be, or not to be",
    max_tokens: int = 20,
    temperature: float = 0.0,
    top_k: Optional[int] = None,
    seed: int = 42,
    out_path: Optional[str] = None,
) -> Tuple[str, Dict[str, int], List[str]]:
    """Runs client request against tinyGPT server.

    Returns:
        (generated_text, event_counts, raw_lines)
    """
    cmd: Dict[str, Any] = {
        "type": "run",
        "prompt": prompt,
        "max_tokens": max_tokens,
        "temperature": temperature,
        "top_k": top_k,
        "seed": seed,
    }
    cmd_bytes = (json.dumps(cmd, sort_keys=True) + "\n").encode("utf-8")

    sock = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
    sock.connect((host, port))

    start_time = time.perf_counter()
    sock.sendall(cmd_bytes)

    raw_lines: List[str] = []
    event_counts: Dict[str, int] = {}
    sampled_tokens: List[str] = []
    buffer = bytearray()
    sampled_count = 0

    try:
        while True:
            # Check if socket has data
            r, _, _ = select.select([sock], [], [], 2.0)
            if not r:
                # Timeout waiting for server
                break

            chunk = sock.recv(4096)
            if not chunk:
                break

            buffer.extend(chunk)

            while b"\n" in buffer:
                line_bytes, _, remainder = buffer.partition(b"\n")
                buffer = bytearray(remainder)

                line_str = line_bytes.decode("utf-8")
                raw_lines.append(line_str)

                try:
                    ev = json.loads(line_str)
                except Exception:
                    continue

                if ev.get("type") == "error":
                    print(f"[!] Server Error ({ev.get('code')}): {ev.get('message')}", file=sys.stderr)
                    sock.close()
                    return "", event_counts, raw_lines

                ev_name = ev.get("event", "unknown")
                event_counts[ev_name] = event_counts.get(ev_name, 0) + 1

                if ev_name == "sampled":
                    sampled_tokens.append(ev.get("character", ""))
                    sampled_count += 1

            if sampled_count >= max_tokens:
                # Check for any remaining context_shift event on last step
                r_last, _, _ = select.select([sock], [], [], 0.05)
                if r_last:
                    extra = sock.recv(4096)
                    if extra:
                        buffer.extend(extra)
                        while b"\n" in buffer:
                            l_bytes, _, remainder = buffer.partition(b"\n")
                            buffer = bytearray(remainder)
                            l_str = l_bytes.decode("utf-8")
                            raw_lines.append(l_str)
                            try:
                                ev = json.loads(l_str)
                                ev_name = ev.get("event", "unknown")
                                event_counts[ev_name] = event_counts.get(ev_name, 0) + 1
                            except Exception:
                                pass
                break
    finally:
        sock.close()

    elapsed = time.perf_counter() - start_time
    generated_text = "".join(sampled_tokens)

    if out_path:
        with open(out_path, "w", encoding="utf-8", newline="\n") as f:
            for l in raw_lines:
                f.write(l + "\n")
        print(f"[*] Saved {len(raw_lines)} JSONL events to {out_path}")

    return generated_text, event_counts, raw_lines


def main() -> None:
    parser = argparse.ArgumentParser(description="tinyGPT TCP Client CLI")
    parser.add_argument("--host", type=str, default="127.0.0.1", help="Server host (default: 127.0.0.1)")
    parser.add_argument("--port", type=int, default=5555, help="Server port (default: 5555)")
    parser.add_argument("--prompt", type=str, default="To be, or not to be", help="Prompt text")
    parser.add_argument("--max-tokens", type=int, default=20, help="Max tokens to generate (default: 20)")
    parser.add_argument("--temperature", type=float, default=0.0, help="Sampling temperature (default: 0.0)")
    parser.add_argument("--top-k", type=int, default=None, help="Top-K candidate filter (default: None)")
    parser.add_argument("--seed", type=int, default=42, help="RNG seed (default: 42)")
    parser.add_argument("--out", type=str, default=None, help="Output file path for raw JSONL stream")
    args = parser.parse_args()

    print(f"[*] Connecting to tinyGPT server at {args.host}:{args.port}...")
    print(f"[*] Sending prompt: {repr(args.prompt)} (max_tokens={args.max_tokens}, temp={args.temperature}, seed={args.seed})")

    t0 = time.perf_counter()
    gen_text, counts, lines = run_client(
        host=args.host,
        port=args.port,
        prompt=args.prompt,
        max_tokens=args.max_tokens,
        temperature=args.temperature,
        top_k=args.top_k,
        seed=args.seed,
        out_path=args.out,
    )
    t1 = time.perf_counter()

    print("\n" + "=" * 60)
    print("GENERATED OUTPUT:")
    print("=" * 60)
    print(args.prompt + gen_text)
    print("=" * 60)
    print("\nEVENT SUMMARY:")
    for ev_name, count in sorted(counts.items()):
        print(f"  - {ev_name:<16}: {count:>4} events")
    print(f"Total Events Received: {len(lines)}")
    print(f"Generation Latency   : {t1 - t0:.3f}s ({(args.max_tokens / max(t1 - t0, 1e-6)):.1f} tok/s)")
    print("=" * 60)


if __name__ == "__main__":
    main()
