# TransformerXR TCP Simulation Server Protocol (Port 5555)

## 1. Network Transport & Framing

- **Transport:** Raw TCP socket.
- **Port:** `5555` (`0.0.0.0:5555` for dual localhost and Quest 3 Wi-Fi connectivity).
- **Framing:** UTF-8 newline-terminated JSON lines (`\n`, LF).
- **Line Limit:** Strict **1 MB** (`1,048,576` bytes) per incoming line. Oversized lines trigger a `LINE_TOO_LARGE` error.
- **Serialization Standard:** All JSON messages are serialized deterministically with `json.dumps(..., sort_keys=True)`.
- **Concurrency & Client Model:** Synchronous single-client loop. If a second client attempts to connect while a client is active, the server immediately returns a structured `SERVER_BUSY` error line to the second client and closes its socket. When the active client disconnects, the socket accepts new connections cleanly.

---

## 2. Client Commands

### 2.1 `run` Command
Initiates a forward-pass autoregressive generation and immediately streams the ordered trace events.

**Schema:**
```json
{
  "type": "run",
  "prompt": "To be",
  "max_tokens": 3,
  "temperature": 0.0,
  "top_k": null,
  "seed": 42
}
```

**Field Constraints:**
| Field | Type | Description / Constraints |
|---|---|---|
| `type` | `string` | Must be `"run"`. |
| `prompt` | `string` | Non-empty text string. |
| `max_tokens` | `integer` | Number of tokens to generate (`1` to `512`). |
| `temperature` | `number` | Sampling temperature (`>= 0.0`). `0.0` indicates deterministic argmax. |
| `top_k` | `integer` or `null` | Optional top-k candidate filter (`>= 1` or `null`). |
| `seed` | `integer` | Integer seed initializing the single `np.random.Generator`. |

### 2.2 `stop` Command
Resets any pending generation state and returns an acknowledgement reply.

**Schema:**
```json
{
  "type": "stop"
}
```

---

## 3. Server Replies

### 3.1 `stopped` Reply
Acknowledges receipt of a `stop` command.

```json
{
  "type": "stopped"
}
```

### 3.2 `error` Reply
Emitted on malformed JSON, oversized lines (> 1 MB), unknown commands, or invalid field values. For the active client, errors keep the connection open and usable for subsequent commands.

```json
{
  "type": "error",
  "code": "INVALID_FIELD",
  "message": "'prompt' must be a non-empty string"
}
```

**Common Error Codes:**
- `MALFORMED_JSON`: Input is not valid JSON.
- `LINE_TOO_LARGE`: Line exceeded the 1 MB buffer limit.
- `UNKNOWN_COMMAND`: Unsupported command `type`.
- `INVALID_FIELD`: Missing or invalid field constraint in command.
- `SERVER_BUSY`: Second concurrent connection rejected.

---

## 4. The 10 Ordered Forward-Pass Trace Events

When a valid `run` command is received, the server streams the following events in exact forward-pass execution order:

### 1. `hello`
Handshake event providing model hyperparameters and run configuration.
```json
{
  "config": {
    "block_size": 16,
    "d_model": 64,
    "head_dim": 16,
    "mlp_hidden": 256,
    "n_head": 4,
    "n_layer": 2,
    "vocab_size": 65
  },
  "event": "hello",
  "max_tokens": 3,
  "model": "tinygpt",
  "prompt": "To be",
  "seed": 42,
  "temperature": 0.0,
  "top_k": null,
  "version": "1.0"
}
```

### 2. `tokenize`
Encodes the prompt characters into integer token IDs.
```json
{
  "characters": ["T", "o", " ", "b", "e"],
  "count": 5,
  "event": "tokenize",
  "prompt": "To be",
  "tokens": [32, 53, 1, 40, 43]
}
```

*(Note: If the initial prompt exceeds `block_size = 16`, one or more `context_shift` events are emitted prior to the first generation step to slide the active window).*

### 3. `embeddings` (Per Step)
Captures token, position, and combined embedding vectors (64-dim).
```json
{
  "dim": 64,
  "embeddings": [[...]],
  "event": "embeddings",
  "pos_embeddings": [[...]],
  "step": 0,
  "token_embeddings": [[...]],
  "tokens": [32, 53, 1, 40, 43]
}
```

### 4. `qkv` (Per Step, Per Layer `0..1`, Per Head `0..3`)
Query, Key, and Value vectors (16-dim per head).
```json
{
  "event": "qkv",
  "head": 0,
  "head_dim": 16,
  "k": [...],
  "layer": 0,
  "q": [...],
  "step": 0,
  "v": [...]
}
```

### 5. `attn_row` (Per Step, Per Layer `0..1`, Per Head `0..3`)
Attention softmax weights for the current token over the active context window.
```json
{
  "context_tokens": [32, 53, 1, 40, 43],
  "event": "attn_row",
  "head": 0,
  "layer": 0,
  "step": 0,
  "weights": [0.15, 0.22, 0.18, 0.25, 0.20]
}
```

### 6. `mlp_hidden` (Per Step, Per Layer `0..1`)
Hidden activations from the feed-forward network after GELU (`mlp_hidden = 256`).
```json
{
  "activations": [...],
  "event": "mlp_hidden",
  "hidden_dim": 256,
  "layer": 0,
  "step": 0
}
```

### 7. `residual` (Per Step, Per Layer `0..1`)
Residual stream state vector (`d_model = 64`) after block addition.
```json
{
  "dim": 64,
  "event": "residual",
  "layer": 0,
  "residual": [...],
  "step": 0
}
```

### 8. `logits` (Per Step)
Raw output scores across the full vocabulary (`vocab_size = 65`).
```json
{
  "event": "logits",
  "logits": [...],
  "step": 0,
  "vocab_size": 65
}
```

### 9. `sampled` (Per Step)
Selected next-token ID, decoded character, probability, and top-k candidate telemetry.
```json
{
  "character": " ",
  "event": "sampled",
  "probability": 0.4285,
  "step": 0,
  "token_id": 1,
  "top_k": [
    {"char": " ", "id": 1, "prob": 0.4285},
    {"char": "t", "id": 58, "prob": 0.2110}
  ]
}
```

### 10. `context_shift` (Conditional, When Context Exceeds `block_size = 16`)
Emitted immediately when context exceeds the 16-token window, capturing the evicted token and updated context window.
```json
{
  "context_chars": "o be, or not to ",
  "context_tokens": [53, 1, 40, 43, ...],
  "evicted_char": "T",
  "evicted_token": 32,
  "event": "context_shift",
  "step": 0,
  "window_size": 16
}
```

---

## 5. Golden Trace Fixtures

The server fixtures are generated over real TCP sockets on port `5555` and tested for byte-identical determinism:

1. **`server/fixtures/golden_trace.jsonl`**:
   - **Prompt:** `"To be"`
   - **Parameters:** `max_tokens=3`, `temperature=0.0`, `seed=42`, `top_k=null`
   - **Generated Text:** `' th'`
   - **Event Count:** `71` JSON lines (`150,367` bytes)
   - **Purpose:** Fast byte-identity regression testing for protocol determinism.

2. **`server/fixtures/golden_trace_long.jsonl`**:
   - **Prompt:** `"To be, or not to be, that is the question"`
   - **Parameters:** `max_tokens=25`, `temperature=0.0`, `seed=42`, `top_k=null`
   - **Generated Text:** `' the the stay the stay th'`
   - **Event Count:** `627` JSON lines (`2,307,216` bytes)
   - **Context Shift Count:** `50` events
   - **Purpose:** Full sliding window eviction and long-horizon sequence verification.
