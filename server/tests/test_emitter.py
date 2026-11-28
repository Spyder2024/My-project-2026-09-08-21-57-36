"""Acceptance tests: Schema & Order Gate and Determinism Gate for TraceEmitter."""

from __future__ import annotations

import json
import os
import pytest

try:
    from tinygpt.trace_emitter import TraceEmitter
except ImportError:
    from server.tinygpt.trace_emitter import TraceEmitter


def test_schema_and_order_gate() -> None:
    """Verifies every emitted trace yields all 10 schema-valid events in exact forward-pass order."""
    emitter = TraceEmitter()

    # Use a prompt of length 15 and max_tokens=3 so context exceeds 16 at step 1 and step 2,
    # ensuring all 10 event types are exercised.
    prompt = "To be or not to"  # 15 chars
    events = list(emitter.emit_trace(prompt=prompt, max_tokens=3, temperature=0.0, seed=42))

    event_names = [e["event"] for e in events]
    unique_events = set(event_names)

    # 1. Verify presence of all 10 distinct event types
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

    # 2. Check initial handshake sequence
    assert event_names[0] == "hello"
    assert event_names[1] == "tokenize"
    hello_ev = events[0]
    assert hello_ev["config"]["vocab_size"] == 65
    assert hello_ev["config"]["d_model"] == 64
    assert hello_ev["config"]["n_head"] == 4
    assert hello_ev["config"]["head_dim"] == 16
    assert hello_ev["config"]["block_size"] == 16
    assert hello_ev["config"]["mlp_hidden"] == 256

    tok_ev = events[1]
    assert tok_ev["count"] == len(prompt)
    assert len(tok_ev["tokens"]) == len(prompt)

    # 3. Check exact forward-pass order per step
    # After tokenize, for each step:
    # embeddings -> [qkv, attn_row]*4 -> mlp_hidden -> residual (per layer) -> logits -> sampled -> [context_shift]
    idx = 2
    for step in range(3):
        assert events[idx]["event"] == "embeddings"
        assert events[idx]["step"] == step
        assert len(events[idx]["embeddings"][0]) == 64
        idx += 1

        for l in range(2):
            for h in range(4):
                assert events[idx]["event"] == "qkv"
                assert events[idx]["layer"] == l
                assert events[idx]["head"] == h
                assert len(events[idx]["q"]) == 16
                assert len(events[idx]["k"]) == 16
                assert len(events[idx]["v"]) == 16
                idx += 1

                assert events[idx]["event"] == "attn_row"
                assert events[idx]["layer"] == l
                assert events[idx]["head"] == h
                assert abs(sum(events[idx]["weights"]) - 1.0) < 1e-4
                idx += 1

            assert events[idx]["event"] == "mlp_hidden"
            assert events[idx]["layer"] == l
            assert len(events[idx]["activations"]) == 256
            idx += 1

            assert events[idx]["event"] == "residual"
            assert events[idx]["layer"] == l
            assert len(events[idx]["residual"]) == 64
            idx += 1

        assert events[idx]["event"] == "logits"
        assert events[idx]["step"] == step
        assert len(events[idx]["logits"]) == 65
        idx += 1

        assert events[idx]["event"] == "sampled"
        assert events[idx]["step"] == step
        assert isinstance(events[idx]["token_id"], int)
        assert 0 <= events[idx]["token_id"] < 65
        assert 0.0 <= events[idx]["probability"] <= 1.0
        idx += 1

        # On steps where context > 16, context_shift follows sampled
        if idx < len(events) and events[idx]["event"] == "context_shift":
            cs_ev = events[idx]
            assert cs_ev["step"] == step
            assert isinstance(cs_ev["evicted_token"], int)
            assert cs_ev["window_size"] == 16
            idx += 1

    assert idx == len(events), f"Extra unprocessed events found: {events[idx:]}"


def test_determinism_gate_zero_temp() -> None:
    """Verifies running the emitter twice with temperature 0 produces byte-identical JSON lines."""
    emitter = TraceEmitter()
    prompt = "Shall I compare thee to a summer's day?"

    lines1 = list(emitter.emit_json_lines(prompt=prompt, max_tokens=12, temperature=0.0, seed=1337))
    lines2 = list(emitter.emit_json_lines(prompt=prompt, max_tokens=12, temperature=0.0, seed=1337))

    assert len(lines1) == len(lines2)
    for i, (l1, l2) in enumerate(zip(lines1, lines2)):
        assert l1 == l2, f"Determinism mismatch at line {i}"

    raw_bytes1 = "\n".join(lines1).encode("utf-8")
    raw_bytes2 = "\n".join(lines2).encode("utf-8")
    assert raw_bytes1 == raw_bytes2, "Byte-level stream mismatch between runs"


def test_determinism_gate_stochastic() -> None:
    """Verifies temperature sampling with fixed integer seed produces byte-identical JSON lines."""
    emitter = TraceEmitter()
    prompt = "What light through yonder window breaks?"

    lines1 = list(emitter.emit_json_lines(prompt=prompt, max_tokens=12, temperature=0.8, seed=9999))
    lines2 = list(emitter.emit_json_lines(prompt=prompt, max_tokens=12, temperature=0.8, seed=9999))

    assert len(lines1) == len(lines2)
    for i, (l1, l2) in enumerate(zip(lines1, lines2)):
        assert l1 == l2, f"Stochastic determinism mismatch at line {i}"

    raw_bytes1 = "\n".join(lines1).encode("utf-8")
    raw_bytes2 = "\n".join(lines2).encode("utf-8")
    assert raw_bytes1 == raw_bytes2, "Byte-level stochastic stream mismatch"
