---
name: txr-god-mode
description: Autonomous high-speed execution mode that batches modular code generation, enforces zero-allocation GPU instancing, and self-verifies via MCP and pytest without wasting turns.
---
# TransformerXR God Mode (High-Velocity Engineering)

## Execution Directives
1. **Zero-Fluff Batching**: Never output conversational filler. Batch related C# scripts or Python modules in a single pass, followed by one compile/test verification call.
2. **Visual & Performance Excellence**:
   - Upgrade procedural stations with **URP Emission shaders**, smooth `Mathf.SmoothDamp` interpolation on bar heights/beams (driven strictly by real trace values), and world-space **TextMeshPro** floating labels for layer/head indices and token characters so a reviewer immediately understands every station.
   - Use `MaterialPropertyBlock` or `Graphics.RenderMeshInstanced` so 512+ MLP bars and 128 attention cells render in < 5 draw calls.
3. **Self-Healing Verification Gate**:
   - Never ask the user to manually check something you can verify via MCP (`read_console`, Play Mode test) or CLI (`pytest`).
   - Automatically log timestamped evidence into `Docs/PROGRESS.md` after every verified milestone.