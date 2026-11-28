"""Protocol framing, validation, and serialization for tinyGPT TCP Server (Port 5555).

Strict UTF-8 JSON-line protocol with 1MB line guard and deterministic sort_keys=True serialization.
"""

from __future__ import annotations

import json
from typing import Any, Dict, Optional, Tuple

MAX_LINE_BYTES: int = 1024 * 1024  # 1 MB


class ProtocolError(Exception):
    """Custom protocol exception with error code and human-readable message."""

    def __init__(self, code: str, message: str) -> None:
        super().__init__(message)
        self.code = code
        self.message = message

    def to_dict(self) -> Dict[str, str]:
        return {
            "type": "error",
            "code": self.code,
            "message": self.message,
        }


def serialize_message(data: Dict[str, Any]) -> str:
    """Serializes a dictionary to a deterministic JSON string with sorted keys."""
    return json.dumps(data, sort_keys=True)


def serialize_line(data: Dict[str, Any]) -> bytes:
    """Serializes a dictionary to a UTF-8 encoded, newline-terminated JSON line."""
    return (serialize_message(data) + "\n").encode("utf-8")


def parse_and_validate_line(line_bytes: bytes) -> Dict[str, Any]:
    """Parses a raw line and validates command schema.

    Raises:
        ProtocolError: If line exceeds max size, has invalid encoding, is not valid JSON,
                       or fails schema validation.
    """
    if len(line_bytes) > MAX_LINE_BYTES:
        raise ProtocolError("LINE_TOO_LARGE", f"Line size {len(line_bytes)} exceeds maximum allowed 1MB")

    try:
        text = line_bytes.decode("utf-8")
    except UnicodeDecodeError as e:
        raise ProtocolError("INVALID_ENCODING", f"Invalid UTF-8 encoding: {e}") from e

    text = text.strip()
    if not text:
        raise ProtocolError("EMPTY_COMMAND", "Received empty command line")

    try:
        cmd = json.loads(text)
    except json.JSONDecodeError as e:
        raise ProtocolError("MALFORMED_JSON", f"Malformed JSON: {e}") from e

    if not isinstance(cmd, dict):
        raise ProtocolError("INVALID_COMMAND", "Command must be a JSON object")

    cmd_type = cmd.get("type")
    if cmd_type == "run":
        return _validate_run_command(cmd)
    elif cmd_type == "stop":
        return _validate_stop_command(cmd)
    else:
        raise ProtocolError("UNKNOWN_COMMAND", f"Unknown command type: {cmd_type}")


def _validate_run_command(cmd: Dict[str, Any]) -> Dict[str, Any]:
    """Validates the 'run' command schema strictly:

    {
        "type": "run",
        "prompt": str (non-empty),
        "max_tokens": int (1..512),
        "temperature": float (>= 0.0),
        "top_k": int (>= 1) | null,
        "seed": int
    }
    """
    # 1. prompt
    if "prompt" not in cmd:
        raise ProtocolError("INVALID_FIELD", "Missing required field 'prompt'")
    prompt = cmd["prompt"]
    if not isinstance(prompt, str) or len(prompt) == 0:
        raise ProtocolError("INVALID_FIELD", "'prompt' must be a non-empty string")

    # 2. max_tokens
    if "max_tokens" not in cmd:
        raise ProtocolError("INVALID_FIELD", "Missing required field 'max_tokens'")
    max_tokens = cmd["max_tokens"]
    if isinstance(max_tokens, bool) or not isinstance(max_tokens, int) or max_tokens < 1 or max_tokens > 512:
        raise ProtocolError("INVALID_FIELD", "'max_tokens' must be an integer between 1 and 512")

    # 3. temperature
    if "temperature" not in cmd:
        raise ProtocolError("INVALID_FIELD", "Missing required field 'temperature'")
    temperature = cmd["temperature"]
    if isinstance(temperature, bool) or not isinstance(temperature, (int, float)) or temperature < 0.0:
        raise ProtocolError("INVALID_FIELD", "'temperature' must be a float >= 0.0")
    temperature = float(temperature)

    # 4. top_k
    top_k = cmd.get("top_k")
    if top_k is not None:
        if isinstance(top_k, bool) or not isinstance(top_k, int) or top_k < 1:
            raise ProtocolError("INVALID_FIELD", "'top_k' must be an integer >= 1 or null")

    # 5. seed
    if "seed" not in cmd:
        raise ProtocolError("INVALID_FIELD", "Missing required field 'seed'")
    seed = cmd["seed"]
    if isinstance(seed, bool) or not isinstance(seed, int):
        raise ProtocolError("INVALID_FIELD", "'seed' must be an integer")

    return {
        "type": "run",
        "prompt": prompt,
        "max_tokens": int(max_tokens),
        "temperature": temperature,
        "top_k": top_k,
        "seed": int(seed),
    }


def _validate_stop_command(cmd: Dict[str, Any]) -> Dict[str, Any]:
    """Validates the 'stop' command."""
    return {"type": "stop"}
