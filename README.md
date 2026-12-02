# Attention Is All You Need: The Transformer Architecture Explained Virtually (TransformerXR)

[![Live WebGL Portal](https://img.shields.io/badge/Live_Demo-WebGL_2.0-10B981?style=for-the-badge&logo=unity)](https://spyder2024.github.io/My-project-2026-09-08-21-57-36/)
[![Android Phone APK](https://img.shields.io/badge/Download-Android_Phone_APK-3DDC84?style=for-the-badge&logo=android)](https://github.com/Spyder2024/My-project-2026-09-08-21-57-36/releases/download/Android/TransformerXR-Phone.apk)
[![Meta Quest 3 APK](https://img.shields.io/badge/Download-Meta_Quest_3_APK-0467DF?style=for-the-badge&logo=meta)](https://github.com/Spyder2024/My-project-2026-09-08-21-57-36/releases/download/Meta-Quest/TransformerXR-dev.apk)
[![GitHub Repo](https://img.shields.io/badge/Source-GitHub-181717?style=for-the-badge&logo=github)](https://github.com/Spyder2024/My-project-2026-09-08-21-57-36)

**Authors:** More Kshitij (`MIS: 612302037`) & Patadiya Vishesh (`MIS: 612302042`)  
**Program:** B.Tech Robotics & Artificial Intelligence, Department of Mechanical Engineering, COEP Technological University, Pune  
**Subject:** Augmented Reality and Virtual Reality (ARVR)

---

## Quick Links

| Resource | Link |
| :--- | :--- |
| **Live Interactive WebGL Website** | https://spyder2024.github.io/My-project-2026-09-08-21-57-36/ |
| **Android Phone / Tablet APK** | https://github.com/Spyder2024/My-project-2026-09-08-21-57-36/releases/download/Android/TransformerXR-Phone.apk |
| **Meta Quest 3 VR APK** | https://github.com/Spyder2024/My-project-2026-09-08-21-57-36/releases/download/Meta-Quest/TransformerXR-dev.apk |
| **GitHub Repository** | https://github.com/Spyder2024/My-project-2026-09-08-21-57-36 |

---

## Project Overview & Architecture

**TransformerXR** is a cross-platform interactive 3D and Virtual Reality educational environment that lets learners step inside a **Bright AI Research Lab Classroom** (`28 m × 24 m × 9 m`) and inspect every mathematical operation of an autoregressive Decoder-only Transformer (`tinyGPT`) in real time.

### Compute-Split Architecture
- **Deterministic Inference Backend (`server/`):** A PyTorch-trained, pure-NumPy `tinyGPT` engine (`2` layers, `4` attention heads, `d_model = 64`, `256`-wide GELU MLP, `16`-token context window, `65`-character vocabulary, **`109,505` float32 parameters**, `< 1.91e-6` max logit parity vs. PyTorch, **`15/15` passing `pytest` tests**). It streams **10 structured JSON-Lines event types** over **TCP port `5555`**.
- **Offline Golden Trace Fallback:** A bundled `627`-event deterministic golden trace (`golden_trace_long.jsonl`) is embedded inside the Unity client so WebGL, Android Phone, and Meta Quest 3 builds run standalone with zero server setup required.
- **Spatial Classroom & Guided Pedagogy (`Assets/_Project/`):**
  - **7 spatial hardware/tensor stations** arranged across the `28 m × 24 m × 9 m` AI Research Lab Classroom.
  - **10 selectable interactive modules** with smooth camera transitions and spotlight focus.
  - **Indian English neural voiceover** (`en-IN-PrabhatNeural`) synchronized to each module.
  - **Live Telemetry Inspector** displaying exact tensor shapes, parameter counts, and equations.
  - **Bidirectional timeline scrubbing** (`< Prev` / `Next >`, `Play/Pause`, and direct 3D station clicking).

### 10 Interactive Modules & Spatial Stations

| # | Module | Spatial Station | Key Operation / Footprint |
| :---: | :--- | :--- | :--- |
| **1** | Input Tokenization | Station 1: Tokenizer Rack | UTF-8 chars → 65-vocab IDs, `16`-slot context (`0` params) |
| **2** | Token & Positional Embeddings | Station 2: Embedding Studio | `E_tok (65×64) + E_pos (16×64)` (`5,184` params, `4.7%`) |
| **3** | Pre-LayerNorm & QKV Projections | Station 3: Layer 0 QKV Bars | `LN_1` + `W_qkv` across `4` heads (`12,416` params, `11.3%`) |
| **4** | Scaled Dot-Product Causal Attention | Station 3: 4-Head Magma Heatmaps | Causal `softmax(QK^T / 4)V` + `W_proj` (`4,096` params, `3.7%`) |
| **5** | Feed-Forward MLP & GELU | Station 4: 256-Bar 3D MLP Grid | `64 → 256 (GELU) → 64` expansion (`33,088` params, `30.2%`) |
| **6** | Residual Stream Highway | Station 7: Pearl & Gold Conduit | Gradient-preserving identity stream (`0` params) |
| **7** | Deep Layer 1 Refinement | Station 5: Layer 1 Deep Block | Second full Transformer block (`49,664` params, `45.4%`) |
| **8** | Final LayerNorm & Logits Ring | Station 6 Left: 65-Char Logits Ring | `LN_final` + LM Head `64×65` (`4,225` params, `3.9%`) |
| **9** | Softmax & Stochastic Sampling | Station 6 Right: Top-5 Probability Bars | Temperature `T=0.8`, Top-K=`5` sampling (`0` params) |
| **10** | Autoregressive Loop & Context Shift | Station 7: Live Output Board | Sliding `16`-token window loop (`109,505` total params) |

---

## Complete Usage Instructions (All 4 Platforms)

### Option 1 — Web Browser (WebGL 2.0, No Installation)
1. Open the Live Interactive WebGL Website:  
   **https://spyder2024.github.io/My-project-2026-09-08-21-57-36/**
2. Click **Launch Interactive 3D Explorer** (this unlocks WebGL audio playback in modern browsers).
3. Use the bottom module bar (**`Overview`**, **`1`**–**`10`**), **`< Prev`** / **`Next >`**, **`Play/Pause`**, **`Replay Audio`**, and **`Hide Info`** / **`Show Info`** buttons, or click directly on any 3D station in the classroom.

---

### Option 2 — Android Phone / Tablet (Touch, Landscape)
1. Download **`TransformerXR-Phone.apk`** from the Android release:  
   **https://github.com/Spyder2024/My-project-2026-09-08-21-57-36/releases/download/Android/TransformerXR-Phone.apk**
2. Enable **"Install unknown apps"** for your browser/file manager on Android and install the APK.
3. Open **TransformerXR** in **Landscape** orientation.
4. Tap any module pill (`Overview`, `1`–`10`) or tap a 3D station directly; use **pinch-to-zoom** and **drag-to-pan** in Overview mode to explore the classroom.

---

### Option 3 — Meta Quest 3 VR Headset (OpenXR 1.1)
1. Download **`TransformerXR-dev.apk`** from the Meta Quest release:  
   **https://github.com/Spyder2024/My-project-2026-09-08-21-57-36/releases/download/Meta-Quest/TransformerXR-dev.apk**
2. Connect your Meta Quest 3 via USB-C with **Developer Mode** enabled in the Meta Horizon mobile app.
3. Sideload the APK using `adb`:
   ```powershell
   adb install -r TransformerXR-dev.apk
   ```
4. Put on the headset and launch from **App Library → Unknown Sources → TransformerXR**.
5. **Standalone or Live Mode:** Runs completely offline out of the box using the bundled `627`-event golden trace, or connects automatically to a local Python server over Wi-Fi on **TCP port `5555`**.

---

### Option 4 — Local Python Server & Unity Editor (Developer / Live Inference Mode)

#### A. Python `tinyGPT` TCP Server (Windows 11 PowerShell)
```powershell
# 1. Clone the repository
git clone https://github.com/Spyder2024/My-project-2026-09-08-21-57-36.git
cd My-project-2026-09-08-21-57-36/server

# 2. Create and activate a Python 3.12 virtual environment
python -m venv .venv
.\.venv\Scripts\Activate.ps1

# 3. Install dependencies and verify unit tests (15/15 passing)
pip install -r requirements.txt
pytest

# 4. Start the live TCP simulation server on port 5555
$env:PYTHONPATH = (Get-Location).Path
python scripts/serve.py --host 0.0.0.0 --port 5555
```

**Optional — Allow Quest 3 Wi-Fi Connections through Windows Firewall (Admin PowerShell):**
```powershell
New-NetFirewallRule -DisplayName "TransformerXR TCP 5555" -Direction Inbound -Protocol TCP -LocalPort 5555 -Action Allow
```

#### B. Unity Editor (`Unity 6000.6.2f1` / `Unity 6`)
1. Open the project in **Unity 6** and load **`Assets/_Project/Scenes/02_TransformerTheater.unity`**.
2. Press **Play** to run interactively in the Game view (ensure **XR Plug-in Management → Windows, Mac, Linux → Initialize XR on Startup** is unchecked for desktop preview).
3. Use the custom build menu items under **`TransformerXR/Build/`**:
   - `TransformerXR/Build/Quest APK` → builds `Assets/_Project/Builds/TransformerXR-dev.apk`
   - `TransformerXR/Build/Android Phone APK` → builds `Assets/_Project/Builds/TransformerXR-Phone.apk`
   - `TransformerXR/Build/WebGL Website` → builds `web/unity-build/`

---

## Interactive Controls Reference

| Input | WebGL / Desktop | Android Phone / Tablet | Meta Quest 3 VR |
| :--- | :--- | :--- | :--- |
| **Select Station / Module** | Click station or `1`–`10` / `O` (`Overview`) | Tap station or bottom module bar | XR Ray + Trigger / UI pointer |
| **Play / Pause Trace** | `Space` or **Play/Pause** button | **Play/Pause** touch button | Trigger on **Play/Pause** HUD button |
| **Step Forward / Back** | `Right` / `Left` Arrow keys | **Step** / timeline controls | Controller thumbstick / UI buttons |
| **Next / Prev Module** | **Next >** / **< Prev** or `.` / `,` | **Next >** / **< Prev** buttons | UI **Next >** / **< Prev** |
| **Replay Audio / Mute** | `A` (**Replay Audio**) / `M` (Mute) | **Replay Audio** button | HUD **Replay Audio** button |
| **Toggle Telemetry Card** | `I` or **Hide Info** / **Show Info** | **Hide Info** / **Show Info** | HUD **Hide Info** / **Show Info** |
| **Overview Navigation** | Orbit / pan in Overview | Pinch-to-zoom & drag-to-pan | Thumbstick locomotion / teleport |

---

## Repository Structure

```text
LLM_Simulation/
├── Assets/
│   ├── _Project/
│   │   ├── Builds/                  # Compiled APKs and full submission demo video
│   │   ├── Editor/                  # Classroom builder, APK/WebGL build menus, recorder
│   │   ├── Resources/               # Bundled golden_trace_long.jsonl & narration MP3s
│   │   ├── Scenes/                  # 02_TransformerTheater.unity & 01_DesktopDebug.unity
│   │   └── Scripts/                 # Runtime timeline, stations, HUD, audio, XR/mobile guards
│   └── XR/                          # OpenXR & XR Plug-in Management settings
├── Packages/                        # Unity package manifest & lockfile
├── ProjectSettings/                 # Unity 6 project, URP, Input, and Player settings
├── server/
│   ├── fixtures/                    # Pre-generated golden_trace_long.jsonl (627 events)
│   ├── scripts/                     # train.py, export.py, serve.py, generate_narration.py
│   ├── tests/                       # 15 pytest unit & parity tests
│   ├── tinygpt/                     # Pure-NumPy tinyGPT inference, tokenizer, trace emitter
│   └── weights/                     # Exported float32 model weights & vocab
├── web/
│   ├── assets/                      # Companion demo.mp4 walkthrough & audio fallback clips
│   ├── unity-build/                 # Compiled Unity WebGL 2.0 build
│   ├── index.html                   # TransformerXR Web Portal UI
│   ├── styles.css                   # Responsive dark-glass portal styling
│   └── app.js                       # Single-audio WebGL bridge & interactive controls
├── Docs/                            # B.Tech LaTeX/PDF report, diagrams, and audit utilities
├── .github/workflows/               # deploy-pages.yml (GitHub Pages CI/CD)
└── README.md                        # This documentation
```
