# TransformerXR Setup & Environment Documentation

## Project Overview
- **Project Name:** TransformerXR
- **Target Platform:** Meta Quest 3 (Standalone VR via OpenXR)
- **Target OS:** Android (API Level 29 minimum, ARM64, IL2CPP)
- **Render Pipeline:** Universal Render Pipeline (URP)

---

## Environment Audit (Milestone M0)
- **Unity Editor Version:** `6000.6.10f1` (Revision: `40e81493c67d`)
  *(Note: Request prompt referenced `6000.6.2f1`; active installed editor is `6000.6.10f1`)*
- **Unity MCP Bridge:** Connected and responsive on port 8080 (`http://127.0.0.1:8080`)
- **Android Build Support:** **INSTALLED & VERIFIED**
  - Verification: `BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android) == True`
  - **Android NDK:** `r27c` (Revision: `27.2.12479018`)
  - **OpenJDK:** `Temurin-17.0.21+9` (Java 17.0.21)
  - **Android SDK Build Tools:** `36.0.0`
- **Host Tools:**
  - **Git:** `2.52.0.windows.1`
  - **uv:** `0.11.26`
  - **Python (System):** `3.14.0`
  - **Python (Project Simulation Server):** `3.12` (`py -3.12` / `server/.venv`)

---

## Package Dependencies (Milestone M2 Resolved List)
| Package Identifier | Resolved Version | Status |
|---|---|---|
| `com.unity.inputsystem` | `1.20.1` | Installed |
| `com.unity.xr.management` | `4.7.0` | Installed |
| `com.unity.xr.openxr` | `1.19.0` | Installed |
| `com.unity.xr.interaction.toolkit` | `3.7.0` | Installed |
| `com.unity.nuget.newtonsoft-json` | `3.2.2` | Installed |
| `com.unity.burst` | `2.0.0` | Installed |
| `com.unity.mathematics` | `1.4.0` | Installed |
| `com.unity.collections` | `6.6.0` | Installed |
| `com.unity.recorder` | `5.1.8` | Installed (Desktop Demo Recording) |

*Strictly excluded: `com.unity.xr.oculus`, Meta XR SDK, and AR Foundation.*

---

## Python Server Environment (Phase 2 & 3)
- **Python Version:** `3.12.10` (Windows x64)
- **Virtual Environment:** `server/.venv`
- **Installed Packages:**
  - `numpy==2.5.5`
  - `pytest==9.2.0`
  - `torch==2.15.0+cpu` (Strictly used for offline training/export only; zero runtime inference import)
- **Model Specifications (tinyGPT):**
  - `vocab_size`: `65` (derived from Tiny Shakespeare)
  - `block_size`: `16`
  - `d_model`: `64`
  - `n_layer`: `2`
  - `n_head`: `4`
  - `mlp_hidden`: `256`
  - **Exact Trainable Parameters:** `109,505`
