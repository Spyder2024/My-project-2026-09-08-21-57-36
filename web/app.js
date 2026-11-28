(() => {
  const canvas = document.getElementById("unity-canvas");
  const overlay = document.getElementById("unity-overlay");
  const progressFill = document.getElementById("progress-fill");
  const progressPct = document.getElementById("progress-pct");
  const loadingStatus = document.getElementById("loading-status");
  const launchBtn = document.getElementById("launch-btn");
  const fullscreenBtn = document.getElementById("fullscreen-btn");
  const wrapper = document.getElementById("unity-wrapper");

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
  let audioUnlocked = false;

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
    } catch (_) {
      // Ignore if browser restricts early AudioContext creation
    }

    // Also trigger user interaction event directly on the canvas so Unity's WEBAudio listener activates
    try {
      const evt = new MouseEvent("click", {
        bubbles: true,
        cancelable: true,
        view: window,
      });
      canvas.dispatchEvent(evt);
    } catch (_) {}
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
    overlay.classList.add("hidden");
    canvas.focus();
  });

  const script = document.createElement("script");
  script.src = loaderUrl;
  script.onload = () => {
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
