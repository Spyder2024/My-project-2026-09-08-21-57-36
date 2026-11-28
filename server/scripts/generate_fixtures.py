"""Generates golden trace fixtures via real TCP server socket.

Outputs:
  - server/fixtures/golden_trace.jsonl
  - server/fixtures/golden_trace_long.jsonl
"""

from __future__ import annotations

import os
import threading
import time
from server.scripts.client_cli import run_client
from server.scripts.serve import SimulationServer


def main() -> None:
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    fixtures_dir = os.path.join(base_dir, "fixtures")
    os.makedirs(fixtures_dir, exist_ok=True)

    golden_path = os.path.join(fixtures_dir, "golden_trace.jsonl")
    golden_long_path = os.path.join(fixtures_dir, "golden_trace_long.jsonl")

    # Start SimulationServer on port 5555 in a background thread
    server = SimulationServer(host="127.0.0.1", port=5555)
    thread = threading.Thread(target=server.serve_forever, daemon=True)
    thread.start()
    time.sleep(0.3)

    try:
        print("[*] Generating golden_trace.jsonl via TCP socket...")
        text1, counts1, lines1 = run_client(
            host="127.0.0.1",
            port=5555,
            prompt="To be",
            max_tokens=3,
            temperature=0.0,
            seed=42,
            out_path=golden_path,
        )
        print(f"    Generated text: {repr(text1)}, Total lines: {len(lines1)}")
        print(f"    File size: {os.path.getsize(golden_path)} bytes")

        print("[*] Generating golden_trace_long.jsonl via TCP socket...")
        text2, counts2, lines2 = run_client(
            host="127.0.0.1",
            port=5555,
            prompt="To be, or not to be, that is the question",
            max_tokens=25,
            temperature=0.0,
            seed=42,
            out_path=golden_long_path,
        )
        print(f"    Generated text: {repr(text2)}, Total lines: {len(lines2)}")
        print(f"    File size: {os.path.getsize(golden_long_path)} bytes")
        print(f"    Context shift count: {counts2.get('context_shift', 0)}")

        assert counts2.get("context_shift", 0) > 0, "Expected context_shift events in long trace"
        print("[*] Successfully generated and verified both golden trace fixtures.")
    finally:
        server.stop()


if __name__ == "__main__":
    main()
