"""Unit tests for tinygpt.protocol (Phase 3 Milestone M1)."""
from __future__ import annotations

import json
import pytest

try:
    from tinygpt.protocol import (
        MAX_LINE_BYTES,
        ProtocolError,
        parse_and_validate_line,
        serialize_line,
        serialize_message,
    )
except ImportError:
    from server.tinygpt.protocol import (
        MAX_LINE_BYTES,
        ProtocolError,
        parse_and_validate_line,
        serialize_line,
        serialize_message,
    )


def test_serialize_message_sorted_keys():
    """Verify keys are deterministically sorted."""
    data = {"z": 1, "a": 2, "m": 3}
    serialized = serialize_message(data)
    assert serialized == '{"a": 2, "m": 3, "z": 1}'


def test_serialize_line_newline_and_utf8():
    """Verify serialize_line outputs UTF-8 bytes with trailing newline."""
    data = {"type": "run", "prompt": "test"}
    line = serialize_line(data)
    assert line.endswith(b"\n")
    assert line.decode("utf-8") == '{"prompt": "test", "type": "run"}\n'


def test_valid_run_command():
    """Verify valid run command is parsed and types normalized."""
    cmd_bytes = b'{"type": "run", "prompt": "Hello", "max_tokens": 10, "temperature": 0.8, "top_k": 5, "seed": 42}\n'
    parsed = parse_and_validate_line(cmd_bytes)
    assert parsed["type"] == "run"
    assert parsed["prompt"] == "Hello"
    assert parsed["max_tokens"] == 10
    assert parsed["temperature"] == 0.8
    assert parsed["top_k"] == 5
    assert parsed["seed"] == 42


def test_valid_run_command_null_top_k():
    """Verify run command with null top_k."""
    cmd_bytes = b'{"type": "run", "prompt": "A", "max_tokens": 1, "temperature": 0.0, "top_k": null, "seed": 0}\n'
    parsed = parse_and_validate_line(cmd_bytes)
    assert parsed["top_k"] is None


def test_valid_stop_command():
    """Verify valid stop command."""
    cmd_bytes = b'{"type": "stop"}\n'
    parsed = parse_and_validate_line(cmd_bytes)
    assert parsed["type"] == "stop"


def test_line_too_large():
    """Verify lines exceeding 1MB raise LINE_TOO_LARGE."""
    oversized = b"a" * (MAX_LINE_BYTES + 1)
    with pytest.raises(ProtocolError) as exc_info:
        parse_and_validate_line(oversized)
    assert exc_info.value.code == "LINE_TOO_LARGE"
    assert exc_info.value.to_dict()["type"] == "error"


def test_invalid_utf8():
    """Verify invalid UTF-8 bytes raise INVALID_ENCODING."""
    bad_bytes = b"\xff\xfe\xfd\n"
    with pytest.raises(ProtocolError) as exc_info:
        parse_and_validate_line(bad_bytes)
    assert exc_info.value.code == "INVALID_ENCODING"


def test_empty_line():
    """Verify whitespace/empty line raises EMPTY_COMMAND."""
    with pytest.raises(ProtocolError) as exc_info:
        parse_and_validate_line(b"   \n")
    assert exc_info.value.code == "EMPTY_COMMAND"


def test_malformed_json():
    """Verify invalid JSON syntax raises MALFORMED_JSON."""
    with pytest.raises(ProtocolError) as exc_info:
        parse_and_validate_line(b"{not valid json}\n")
    assert exc_info.value.code == "MALFORMED_JSON"


def test_unknown_command():
    """Verify unknown command type raises UNKNOWN_COMMAND."""
    with pytest.raises(ProtocolError) as exc_info:
        parse_and_validate_line(b'{"type": "invalid_cmd"}\n')
    assert exc_info.value.code == "UNKNOWN_COMMAND"


@pytest.mark.parametrize(
    "bad_cmd,expected_code",
    [
        ({"type": "run"}, "INVALID_FIELD"),  # missing prompt
        ({"type": "run", "prompt": ""}, "INVALID_FIELD"),  # empty prompt
        ({"type": "run", "prompt": "ok", "max_tokens": 0}, "INVALID_FIELD"),  # max_tokens < 1
        ({"type": "run", "prompt": "ok", "max_tokens": 513}, "INVALID_FIELD"),  # max_tokens > 512
        ({"type": "run", "prompt": "ok", "max_tokens": 10, "temperature": -0.1}, "INVALID_FIELD"),  # temp < 0
        ({"type": "run", "prompt": "ok", "max_tokens": 10, "temperature": 0.5, "top_k": 0}, "INVALID_FIELD"),  # top_k < 1
        ({"type": "run", "prompt": "ok", "max_tokens": 10, "temperature": 0.5, "seed": "not_an_int"}, "INVALID_FIELD"),
    ],
)
def test_invalid_field_validations(bad_cmd, expected_code):
    """Verify field constraints raise INVALID_FIELD."""
    cmd_bytes = json.dumps(bad_cmd).encode("utf-8")
    with pytest.raises(ProtocolError) as exc_info:
        parse_and_validate_line(cmd_bytes)
    assert exc_info.value.code == expected_code
