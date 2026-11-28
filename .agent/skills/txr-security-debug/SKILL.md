---
name: txr-security-debug
description: Audits TCP sockets, JSON-lines parsing, C# thread-safety, and Unity Editor console errors to debug and resolve issues without breaking architecture rules.
---
# TransformerXR Security & Debug Protocol

## Automated Audit Checklist
1. **Network & Protocol Hardening (`server/` & `TcpTraceClient.cs`)**:
   - Verify TCP port `5555` enforces a strict **1 MB max line limit** (`readline(1_048_576)`) to prevent memory-exhaustion DoS.
   - Verify port `6400` is NEVER referenced in any runtime C# or Python file.
   - Confirm strict input validation on `run` commands (`prompt` non-empty, `max_tokens` in `1..512`, `temperature >= 0`, `top_k >= 1` or `null`, `seed` integer) and ensure malformed JSON returns an `error` reply without crashing the server loop.
   - Ensure `server/` inference modules (`server/tinygpt/`) contain zero `torch`, `pickle`, `eval`, or `exec` calls.
2. **Unity Thread-Safety & Allocation Audit (`Assets/_Project/Scripts/`)**:
   - Scan background socket threads to guarantee **zero UnityEngine API calls** off the main thread; all events must pass through `ConcurrentQueue<TraceEvent>`.
   - Check `Update()` and `OnCursorChanged` for per-frame heap allocations (`new`, LINQ, string concatenation) and replace with preallocated pools/buffers.
3. **3-Strike Fix Loop**:
   - Read Unity Console or `pytest` traceback -> apply minimal surgical fix -> recompile/re-run -> verify clean output (stop and report if 3 attempts fail).