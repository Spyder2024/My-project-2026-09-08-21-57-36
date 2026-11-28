---
name: txr-ese-docs
description: Generates structured academic reports, architecture diagrams, literature references, and rubric-aligned evidence logs in Docs/ for ESE project submission.
---
# TransformerXR Academic Documentation Generator

## Documentation Standards
1. **Evidence-Backed Reporting**: Every technical claim in `Docs/FINAL_REPORT.md` and `Docs/PROGRESS.md` must cite exact verifiable numbers from the workspace:
   - Exact vocabulary size, parameter count (`109,505`), training loss progression, and NumPy-vs-PyTorch max absolute logit diff (`< 0.001`).
   - Exact `pytest` pass counts, Unity frame times (`< 13.8 ms` for 72 Hz), and APK size (`> 20 MB`).
2. **Rubric-Mapped Sections**: Structure `Docs/FINAL_REPORT.md` to mirror the 10 ESE evaluation criteria:
   - Problem Definition & Functional/Non-Functional Requirements
   - Literature Survey & Technical Background (Vaswani et al. 2017 "Attention Is All You Need", Karpathy nanoGPT/Tiny Shakespeare, OpenXR 1.0 specification)
   - Compute-Split System Architecture & Data/Control Flow Diagrams (Mermaid)
   - Stack Selection & Justification (OpenXR, Python 3.12, NumPy, PyTorch, Git/GitHub)
   - Spatial Design, 3D Station Modeling, & Ergonomic Comfort Profile
   - Verification Results & Limitations