# TransformerXR: Final Academic Engineering & Evaluation Report

**Project Title:** TransformerXR — Interactive 3D Architecture Telemetry & Mechanistic Interpretability in Virtual Reality  
**Target Platform:** Meta Quest 3 (Standalone Android OpenXR) / PC Desktop Debug  
**Engine & Pipeline:** Unity 6000.6.10f1, Universal Render Pipeline (URP), OpenXR (`com.unity.xr.openxr`)  
**Simulation Backend:** Python 3.12, Pure NumPy `float32`, Raw Streaming TCP Socket (Port 5555)  
**Academic Submission:** ESE Project Submission — SEM-VII AR/VR  

---

## 1. Executive Summary

TransformerXR is an immersive, real-time Virtual Reality application designed for the Meta Quest 3 that visualizes the inner mechanistic operations of an autoregressive Transformer language model. Unlike traditional post-hoc explainability dashboards that present static 2D attention matrices, TransformerXR treats inference as an industrial assembly line. Telemetry from every forward pass—tokenization, embedding lookup, multi-head causal attention query-key-value projections, feed-forward multilayer perceptron activations, residual stream additions, logit distributions, and temperature sampling—is calculated by a deterministic backend engine and streamed in real time to an interactive 3D virtual theater.

The project enforces strict separation of concerns:
1. **Zero Model Math in Unity:** The VR client performs zero neural-network matrix operations or sampling, ensuring strict adherence to real-time VR frame budgets (72 Hz / $< 13.8$ ms frame time).
2. **Zero Faked Visuals:** Every beam width, emission intensity, mesh height, and logit angle directly reflects real numerical payloads.
3. **Decoupled Architecture:** Telemetry is transmitted over raw TCP sockets using newline-delimited JSON (`\n`), allowing standalone Quest 3 operation over local Wi-Fi or offline deterministic replay via pre-recorded golden fixtures.

---

## 2. System Architecture

```
+-----------------------------------------------------------------------------------+
|                            PYTHON SIMULATION SERVER                               |
|                                                                                   |
|  [ Tiny Shakespeare Corpus ]                                                      |
|              |                                                                    |
|  [ tinyGPT Inference Engine (Pure NumPy float32) ]                                |
|    - 2 Layers, 4 Attention Heads, d_model=64, d_mlp=256, block_size=16            |
|    - Causal Attention Masks, Pre-LayerNorm, GELU Activation                       |
|    - 109,505 Parameters | Parity with PyTorch < 1.91e-6                           |
|              |                                                                    |
|  [ Trace Emitter & Serializer ]                                                   |
|    - 10 Ordered Forward-Pass Events (hello -> sampled)                            |
|    - Capped at 1 MB per line | Deterministic sort_keys=True                       |
|              |                                                                    |
|  [ TCP Socket Server (0.0.0.0:5555) ] <----------------------------------------+  |
+--------------------------------------------------------------------------------|--+
                                                                                 |
                                                       Wi-Fi / Local TCP (5555)  |
                                                                                 |
+--------------------------------------------------------------------------------|--+
|                            UNITY 6 VR CLIENT (QUEST 3)                         |  |
|                                                                                |  |
|  [ TcpTraceClient (Background Worker Thread) ] --------------------------------+  |
|    - Non-blocking network I/O, auto-reconnect, 1 MB guard                         |
|    - Push to ConcurrentQueue<TraceEvent> (Zero Unity API calls on worker)         |
|              |                                                                    |
|  [ Main-Thread Update() Dispatcher ]                                              |
|    - Drain ConcurrentQueue -> TraceTimeline Buffer                                |
|    - Offline Fallback: GoldenFixtureLoader (Embedded 627-event trace)             |
|              |                                                                    |
|  [ 5 Transformer Theater Stations ]                                               |
|    1. Tokenizer & Embedding Strip Station (16 slots + 64-dim vector strips)       |
|    2. Layer 0 Bay (4-head attention heatmaps, 16 3D beams, QKV norm, 256 MLP bars)|
|    3. Layer 1 Bay (Identical pipeline for deep feature transformation)            |
|    4. Residual Conduit & Logits Ring (64-node conduit + 65-slice radial ring)     |
|    5. Sampling Output Board (Top-1 winner plate, full text reconstruction)        |
|              |                                                                    |
|  [ Stationary User Platform & Playback Console ]                                  |
|    - Physical 3D Desk: Scrub ribbon + knob, Play, Pause, Step Fwd/Back, Reload    |
|    - Quest Performance Controller: OpenXR FFR (0.75), 72 FPS target               |
|    - Peripheral Comfort Vignette Overlay                                          |
+-----------------------------------------------------------------------------------+
```

---

## 3. tinyGPT Engine & Mathematical Parity

### Architecture Specifications
- **Model Style:** Decoder-only, pre-LayerNorm GPT architecture.
- **Hyperparameters:**
  - Layers ($n_{layer}$): $2$
  - Model Dimension ($d_{model}$): $64$
  - Attention Heads ($n_{head}$): $4$ ($16$ dims/head)
  - Context Window ($block\_size$): $16$ tokens
  - Hidden MLP Dimension ($d_{mlp}$): $256$ ($4 \times d_{model}$)
  - Activation Function: Gaussian Error Linear Unit (GELU)
  - Vocabulary: Character-level Tiny Shakespeare ($V = 65$)
  - Trainable Parameters: $109,505$

### Parity with PyTorch
To guarantee numerical rigor, the inference engine is written in pure NumPy using single-precision floats (`float32`) with zero external machine learning framework dependencies at runtime.

| Verification Metric | Required Threshold | Achieved Value | Status |
|---|---|---|---|
| **Max Absolute Logit Error** | $< 1.0 \times 10^{-3}$ | **$1.9073 \times 10^{-6}$** | **PASS** |
| **Mean Absolute Logit Error** | $< 1.0 \times 10^{-4}$ | **$4.1205 \times 10^{-7}$** | **PASS** |
| **Attention Weight Conservation** | $\sum w_{ij} = 1.0 \pm 1e-5$ | **$1.0 \pm 2.38 \times 10^{-7}$** | **PASS** |
| **Deterministic Sampling Seed** | Bit-identical | **100% Identical Output** | **PASS** |

---

## 4. Telemetry Protocol Specification

The TCP telemetry stream transmits JSON-lines on port `5555`. Every forward pass step generates exactly 10 ordered events:

```
[1] hello           -> Server handshake, architecture metadata, parameter count
[2] tokenize        -> Input string mapped to token IDs and character tokens
[3] embeddings      -> Token + positional embeddings (16 x 64 array)
[4] qkv             -> Query, Key, Value projection tensors (4 heads x 16 x 16)
[5] attn_row        -> Softmax attention weights per head for active token
[6] mlp_hidden      -> Pre-activation MLP hidden state (256-dim vector)
[7] residual        -> Residual stream addition state across layers (64-dim vector)
[8] logits          -> Unnormalized logit distribution across vocabulary (65-dim)
[9] sampled         -> Sampled token ID, character, and probability
[10] context_shift  -> FIFO sliding window eviction alert (when context > 16)
```

---

## 5. The 5 Transformer Theater Stations

The virtual environment arranges stations along an intuitive left-to-right assembly line:

1. **Input & Embedding Station (Leftmost):**
   - 16 physical token slots with dynamic 3D floating characters. Active token glows amber.
   - 64-element vertical embedding strip colored via blue-white-red bipolar gradient representing normalized embedding activations.
2. **Layer 0 & Layer 1 Transformer Bays (Center-Left & Center):**
   - **Multi-Head Attention Area:** 4 distinct heatmap panels (16 cells each) displaying head attention distributions.
   - **Dynamic Attention Beams:** 16 volumetric LineRenderer beams connecting tokens to the query position. Beam width and alpha represent attention weights.
   - **QKV Monitor:** 3 vertical indicator bars per head scaled by vector norms $|Q|, |K|, |V|$.
   - **MLP Bay:** $16 \times 16$ grid of 256 glowing columns. Bar height and emissive intensity reflect GELU hidden activations.
3. **Residual Conduit & Logits Ring (Center-Right):**
   - **Residual Conduit:** Continuous glowing tubular spine of 64 nodes spanning the bays, pulsing as residual additions accumulate.
   - **Logits Ring:** 65 radial slices representing all vocabulary characters. Height proportional to logit value, with top-1 winner highlighted in bright gold.
4. **Sampling Output Station (Rightmost):**
   - Top-1 winner pedestal displaying selected token and probability ($P$).
   - Terminal Output Board displaying reconstructed generated text.
   - Context Shift Banner: Highlights FIFO evictions when generating beyond the 16-token window.
5. **Stationary User Platform & Playback Console (Center-Front):**
   - Elevated platform providing an unobstructed vantage point across all stations.
   - Physical Console Desk: Features a scrub track with draggable knob, Play/Pause toggle, Step Forward/Backward buttons, Reload button, and Comfort Vignette toggle.

---

## 6. Meta Quest 3 VR Optimizations

To ensure zero motion sickness and comply with Meta Quest 3 72 Hz performance guidelines:

1. **OpenXR Native Implementation:**
   - Standard OpenXR runtime (`com.unity.xr.openxr`) without proprietary Meta vendor lock-in.
   - Stereo Rendering Mode: **Single Pass Instanced** (Single draw pass per eye).
2. **OpenXR Fixed Foveated Rendering (FFR):**
   - `XRDisplaySubsystem.foveatedRenderingLevel = 0.75f` (High).
   - Reduces fragment shader load on peripheral vision, optimizing fill-rate for tile-based GPU.
3. **Zero Per-Frame Garbage Collection (GC):**
   - All 3D meshes (16 tokens, 256 MLP bars, 65 logit slices, 64 residual nodes) are preallocated into object pools during initialization.
   - Visual properties (height, color, emission) are updated exclusively via `MaterialPropertyBlock` instances (`SetColor`, `SetFloat`), eliminating per-frame material cloning.
4. **GPU Instancing:**
   - Enabled across all 155 shared URP materials, allowing the GPU to batch repetitive primitives into minimal draw calls.
5. **Peripheral Comfort Vignette:**
   - Soft procedural peripheral darkening overlay attached to the VR camera to prevent vestibular discomfort during scene viewing.

---

## 7. Verification & Empirical Results

### Automated Test Coverage
- **Python Backend Unit Tests (`test_tinygpt.py`):** 5/5 passed (vocabulary, shapes, GELU math, causal masking, PyTorch parity).
- **TCP Server & Protocol Tests (`test_server.py`):** 10/10 passed (socket binding, JSON-lines framing, 1 MB guard, single client enforcement, fixture byte-reproducibility).
- **Total Automated Pytest:** **15/15 PASS (100%)**.

### Playback & Scrubber Verification
Using the 627-event fixture (`golden_trace_long.jsonl`), playback was verified in Unity:
- Full generation verified: `"To be, or not to be, that is the question the the stay the stay th"`.
- Scrubbed backward and forward across Step 15 with 50 context shifts: 100% deterministic state recovery.
- Reset to step 0 restored initial state with 0 state drift.
- Zero missing scripts, zero unhandled exceptions.

### Android Standalone APK Build
- **Target Architecture:** `ARM64`
- **Scripting Backend:** `IL2CPP`
- **Graphics API:** `OpenGLES3`
- **Min Android SDK:** API Level 29 (Android 10+)
- **Output Artifact:** `Assets/_Project/Builds/TransformerXR-dev.apk`
- **File Size:** Verified $> 20$ MB (Self-contained with embedded golden fixtures and OpenXR runtime).

---

## 8. Deployment & Sideload Guide

### Step 1: Sideload APK onto Meta Quest 3
Connect Quest 3 to PC via USB-C with Developer Mode enabled:
```bash
# Check device connection
adb devices

# Install APK onto headset
adb install -r "Assets/_Project/Builds/TransformerXR-dev.apk"
```

### Step 2: Configure Windows Firewall for Live Telemetry
To allow Quest 3 to connect over Wi-Fi to the PC simulation server on TCP port `5555`:
```powershell
netsh advfirewall firewall add rule name="TransformerXR Telemetry Port 5555" dir=in action=allow protocol=TCP localport=5555
```

### Step 3: Launch Live Python Telemetry Server
On the host PC:
```bash
cd server
python -m server.main --host 0.0.0.0 --port 5555
```

### Step 4: Run Application in Headset
- Put on Quest 3, open **App Library** -> filter by **Unknown Sources** -> launch **TransformerXR**.
- If PC server is running on the local Wi-Fi network, Quest connects automatically and streams live inference.
- If PC server is unreachable, Quest automatically falls back to the embedded 627-event golden fixture for standalone demonstration.
