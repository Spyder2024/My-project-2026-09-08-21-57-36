(() => {
  const canvas = document.getElementById("unity-canvas");
  const overlay = document.getElementById("unity-overlay");
  const progressFill = document.getElementById("progress-fill");
  const progressPct = document.getElementById("progress-pct");
  const loadingStatus = document.getElementById("loading-status");
  const launchBtn = document.getElementById("launch-btn");
  const fullscreenBtn = document.getElementById("fullscreen-btn");
  const wrapper = document.getElementById("unity-wrapper");

  // Companion HUD Elements
  const hudPills = document.querySelectorAll(".hud-pill");
  const prevBtn = document.getElementById("hud-prev-btn");
  const playBtn = document.getElementById("hud-play-btn");
  const nextBtn = document.getElementById("hud-next-btn");
  const audioBtn = document.getElementById("hud-audio-btn");
  const infoBtn = document.getElementById("hud-info-btn");
  const statusText = document.getElementById("hud-status-text");

  // Info Card Elements
  const infoPanel = document.getElementById("hud-info-panel");
  const infoBadge = document.getElementById("info-badge");
  const infoDims = document.getElementById("info-dims");
  const infoTitle = document.getElementById("info-title");
  const infoDesc = document.getElementById("info-desc");
  const infoFormula = document.getElementById("info-formula");
  const infoTelemetry = document.getElementById("info-telemetry");

  const buildUrl = "unity-build/Build";
  const loaderUrl = `${buildUrl}/unity-build.loader.js`;

  const config = {
    dataUrl: `${buildUrl}/unity-build.data.unityweb`,
    frameworkUrl: `${buildUrl}/unity-build.framework.js.unityweb`,
    codeUrl: `${buildUrl}/unity-build.wasm.unityweb`,
    streamingAssetsUrl: "unity-build/StreamingAssets",
    companyName: "TransformerXR",
    productName: "TransformerXR",
    productVersion: "1.0",
  };

  let unityInstanceRef = null;
  let unityStarted = false;
  let audioUnlocked = false;
  let currentMod = 0;
  let isPlaying = false;
  let currentAudio = null;
  const demoVideo = document.querySelector(".demo-video-player");

  const audioFiles = {
    1: "audio/narration/narration_01_tokenize.mp3",
    2: "audio/narration/narration_02_embeddings.mp3",
    3: "audio/narration/narration_03_qkv.mp3",
    4: "audio/narration/narration_04_attention.mp3",
    5: "audio/narration/narration_05_mlp.mp3",
    6: "audio/narration/narration_06_residual.mp3",
    7: "audio/narration/narration_07_layer1.mp3",
    8: "audio/narration/narration_08_logits.mp3",
    9: "audio/narration/narration_09_sampling.mp3",
    10: "audio/narration/narration_10_context.mp3",
  };

  const moduleData = {
    0: {
      badge: "ARCHITECTURE OVERVIEW",
      dims: "Full Theater",
      title: "7-Station Transformer Theater",
      desc: "Wide overview of the complete GPT model architecture across all 7 stations and 10 interactive stages.",
      formula: "tinyGPT: 2 Layers · 64 d_model · 4 Heads · 16-Token Context · 109,505 Parameters",
      telemetry: "• All 7 stations initialized · Select any module pill above or click ◀ Prev / Next ▶"
    },
    1: {
      badge: "STATION 1 · TOKENIZATION",
      dims: "[1, 5] Tokens",
      title: "1. Input Tokenization",
      desc: "Converts raw input text characters into discrete vocabulary token IDs.",
      formula: "t_i = VocabMap(c_i) ∈ {0, 1, ..., 64}",
      telemetry: "• Prompt: \"To be\" · 5 characters loaded · Context usage: 5 / 16 (31%)"
    },
    2: {
      badge: "STATION 2 · EMBEDDINGS",
      dims: "[1, 5, 64] Floats",
      title: "2. Token & Positional Embeddings",
      desc: "Projects discrete token IDs into 64-dimensional space and adds learned positional coordinates.",
      formula: "x = E_tok[t] + E_pos[p]",
      telemetry: "• Active Token: ID = 58 · Embedding Dim: 64 floats · Mean L2 Norm: ~7.98"
    },
    3: {
      badge: "STATION 3 · QKV PROJECTIONS (L0)",
      dims: "[1, 4, 16] Projections",
      title: "3. Layer 0 QKV Linear Projections",
      desc: "Projects normalized residual stream into Query, Key, and Value vectors across 4 attention heads.",
      formula: "Q = x W_q + b_q,  K = x W_k + b_k,  V = x W_v + b_v",
      telemetry: "• Head Projections: 4 parallel heads · Head Dim: 16 (d_head = 64/4) · QKV norms active"
    },
    4: {
      badge: "STATION 3 · CAUSAL ATTENTION (L0)",
      dims: "[4, 16, 16] Attention Matrix",
      title: "4. Layer 0 Causal Self-Attention",
      desc: "Computes dot-product affinity between queries and keys with causal masking to prevent future-token leakage.",
      formula: "Attn(Q, K, V) = softmax( (Q K^T / √d_k) + M ) V",
      telemetry: "• Causal Mask: Lower triangular applied · Multi-head attention heatmaps active"
    },
    5: {
      badge: "STATION 4 · MLP FEED-FORWARD (L0)",
      dims: "[1, 256] Neurons",
      title: "5. Layer 0 MLP Feed-Forward",
      desc: "Expands representation 4x into 256 neurons through GELU non-linear activation before contracting back to 64 dims.",
      formula: "MLP(x) = GELU(x W_fc + b_fc) W_proj + b_proj",
      telemetry: "• 256-Neuron MLP Grid · GELU Activation active · Feed-Forward expansion 64 → 256 → 64"
    },
    6: {
      badge: "STATION 4 TO 5 · RESIDUAL HIGHWAY",
      dims: "[1, 64] Stream",
      title: "6. Residual Skip Connections & Highway",
      desc: "Carries identity skip connections around attention and MLP sub-layers with LayerNorm.",
      formula: "x = x + Sublayer( LayerNorm(x) )",
      telemetry: "• Residual Stream: 64-D identity stream · Additive skip connections across transformer blocks"
    },
    7: {
      badge: "STATION 5 · LAYER 1 DEEP BAY",
      dims: "49,664 Parameters",
      title: "7. Layer 1 Deep Transformer Bay",
      desc: "Second complete transformer block containing 4 attention heads and 256-neuron MLP for deeper contextual reasoning.",
      formula: "h_1 = TransformerBlock_1( h_0 )",
      telemetry: "• Layer 1 Parameters: 49,664 params (45.4% of total) · Syntactic Shakespearean depth"
    },
    8: {
      badge: "STATION 6 · UNEMBEDDING & LOGITS",
      dims: "[1, 65] Logits",
      title: "8. Unembedding Head & Vocabulary Logits",
      desc: "Projects final LayerNorm residual stream back onto vocabulary space yielding unnormalized log-probabilities.",
      formula: "logits = LayerNorm(x_final) W_unembed",
      telemetry: "• Vocabulary Size: 65 characters · Top-5 candidate token bars active"
    },
    9: {
      badge: "STATION 6 · SOFTMAX SAMPLING",
      dims: "P ∈ [0, 1]^65",
      title: "9. Softmax Sampling & Winning Token",
      desc: "Applies temperature scaling and softmax to produce probabilities, selecting the winning next character.",
      formula: "P(c_i) = exp(logits_i / T) / ∑_j exp(logits_j / T)",
      telemetry: "• Softmax Probability Distribution · Winning Token chosen · Visual flight arc to output board"
    },
    10: {
      badge: "STATION 7 · CONTEXT WINDOW",
      dims: "16 Slots Ring Buffer",
      title: "10. Context Eviction & Window Shift",
      desc: "Appends winning token to context and evicts the oldest character when window capacity exceeds 16 tokens.",
      formula: "Context_{t+1} = (Context_t \\ {c_{t-15}}) ∪ {c_{t+1}}",
      telemetry: "• Sliding Context Window: 16 tokens max · Ring buffer FIFO eviction alert"
    }
  };

  function unlockWebAudio() {
    if (audioUnlocked) return;
    audioUnlocked = true;
    try {
      const AudioCtx = window.AudioContext || window.webkitAudioContext;
      if (AudioCtx) {
        const ctx = new AudioCtx();
        if (ctx.state === "suspended") {
          ctx.resume();
        }
      }
    } catch (_) {}

    try {
      const evt = new MouseEvent("click", {
        bubbles: true,
        cancelable: true,
        view: window,
      });
      canvas.dispatchEvent(evt);
    } catch (_) {}
  }

  function playWebAudioNarration(modIndex) {
    if (currentAudio) {
      currentAudio.pause();
      currentAudio.currentTime = 0;
    }
    if (audioFiles[modIndex]) {
      currentAudio = new Audio(audioFiles[modIndex]);
      currentAudio.volume = 1.0;
      currentAudio.play().catch((err) => {
        console.warn("[TransformerXR Web Audio] Playback prevented:", err);
      });
    }
  }

  function sendUnity(method, arg) {
    if (!unityInstanceRef) return;
    try {
      if (arg !== undefined) {
        unityInstanceRef.SendMessage("[ClientRuntime]", method, arg);
      } else {
        unityInstanceRef.SendMessage("[ClientRuntime]", method);
      }
    } catch (err) {
      console.warn(`[TransformerXR Web] SendMessage error for ${method}:`, err);
    }
  }

  function updateActivePill(modIndex) {
    currentMod = modIndex;
    hudPills.forEach((p) => {
      const m = parseInt(p.getAttribute("data-mod"), 10);
      if (m === modIndex) {
        p.classList.add("active");
      } else {
        p.classList.remove("active");
      }
    });

    const d = moduleData[modIndex] || moduleData[0];
    if (statusText) statusText.textContent = `${d.title} · Ready`;
    if (infoBadge) infoBadge.textContent = d.badge;
    if (infoDims) infoDims.textContent = d.dims;
    if (infoTitle) infoTitle.textContent = d.title;
    if (infoDesc) infoDesc.textContent = d.desc;
    if (infoFormula) infoFormula.textContent = d.formula;
    if (infoTelemetry) infoTelemetry.textContent = d.telemetry;
  }

  function selectModule(modIndex) {
    unlockWebAudio();
    if (demoVideo && !demoVideo.paused) {
      demoVideo.pause();
    }
    if (currentAudio) {
      currentAudio.pause();
      currentAudio.currentTime = 0;
    }
    updateActivePill(modIndex);

    if (unityInstanceRef) {
      // Single audio source of truth: Unity AudioNarrator handles playback inside WebGL
      if (modIndex === 0) {
        sendUnity("SetOverview");
      } else {
        sendUnity("SelectModule", modIndex);
      }
    } else {
      playWebAudioNarration(modIndex);
    }
  }

  // Pill click handlers
  hudPills.forEach((pill) => {
    pill.addEventListener("click", () => {
      const m = parseInt(pill.getAttribute("data-mod"), 10);
      selectModule(m);
    });
  });

  // Transport button handlers
  if (prevBtn) {
    prevBtn.addEventListener("click", () => {
      unlockWebAudio();
      let next = currentMod <= 1 ? 0 : currentMod - 1;
      selectModule(next);
    });
  }

  if (nextBtn) {
    nextBtn.addEventListener("click", () => {
      unlockWebAudio();
      let next = currentMod >= 10 ? 0 : currentMod + 1;
      selectModule(next);
    });
  }

  if (playBtn) {
    playBtn.addEventListener("click", () => {
      unlockWebAudio();
      isPlaying = !isPlaying;
      playBtn.textContent = isPlaying ? "Pause" : "Play";
      sendUnity("TogglePlayPause");
    });
  }

  if (audioBtn) {
    audioBtn.addEventListener("click", () => {
      unlockWebAudio();
      if (demoVideo && !demoVideo.paused) {
        demoVideo.pause();
      }
      if (unityInstanceRef) {
        sendUnity("ReplayAudio");
      } else {
        playWebAudioNarration(currentMod > 0 ? currentMod : 1);
      }
    });
  }

  if (infoBtn) {
    infoBtn.addEventListener("click", () => {
      if (infoPanel) {
        infoPanel.classList.toggle("hidden");
      }
      sendUnity("ToggleInspector");
    });
  }

  fullscreenBtn.addEventListener("click", () => {
    if (unityInstanceRef) {
      unityInstanceRef.SetFullscreen(1);
    } else if (wrapper.requestFullscreen) {
      wrapper.requestFullscreen();
    }
  });

  launchBtn.addEventListener("click", () => {
    unlockWebAudio();
    if (demoVideo && !demoVideo.paused) {
      demoVideo.pause();
    }
    overlay.classList.add("hidden");
    canvas.focus();
    // Launch directly into Module 1: Input Tokenization and start Indian English narration
    setTimeout(() => {
      selectModule(1);
    }, 250);
  });

  const script = document.createElement("script");
  script.src = loaderUrl;
  script.onload = () => {
    if (window.__unityBooted || unityStarted) return;
    window.__unityBooted = true;
    unityStarted = true;
    createUnityInstance(canvas, config, (progress) => {
      const pct = Math.round(progress * 100);
      progressFill.style.width = `${pct}%`;
      progressPct.textContent = `${pct}%`;
      if (pct < 100) {
        loadingStatus.textContent = `Loading 7-Station Transformer Theater (${pct}%)...`;
      } else {
        loadingStatus.textContent = "Finalizing WebGL shaders & neural audio...";
      }
    })
      .then((unityInstance) => {
        unityInstanceRef = unityInstance;
        window.unityInstance = unityInstance;
        progressFill.style.width = "100%";
        progressPct.textContent = "100%";
        loadingStatus.textContent = "Ready! Click below to enter the 3D Theater and enable voice narration.";
        launchBtn.disabled = false;
        launchBtn.textContent = "Launch Interactive 3D Explorer";
      })
      .catch((message) => {
        loadingStatus.textContent = `Failed to load WebGL build: ${message}`;
        launchBtn.textContent = "Load Error";
      });
  };
  script.onerror = () => {
    loadingStatus.textContent = "WebGL build files not found at unity-build/Build/. Run TransformerXR/Build/WebGL Website first.";
  };

  document.body.appendChild(script);
})();
