"""Acceptance tests: Logit Parity Gate and Import Guard Gate."""

from __future__ import annotations

import ast
import os
import numpy as np
import pytest

try:
    from tinygpt.model_numpy import TinyGPTNumPy
    from tinygpt.tokenizer import Tokenizer
except ImportError:
    from server.tinygpt.model_numpy import TinyGPTNumPy
    from server.tinygpt.tokenizer import Tokenizer


def test_logit_parity_gate() -> None:
    """Verifies max absolute difference between NumPy and PyTorch reference logits < 0.001 (and < 0.0001)."""
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    ref_path = os.path.join(base_dir, "fixtures", "reference_trace.npz")
    weights_path = os.path.join(base_dir, "weights", "exported.npz")
    config_path = os.path.join(base_dir, "weights", "config.json")

    assert os.path.exists(ref_path), f"Reference fixture missing: {ref_path}"
    assert os.path.exists(weights_path), f"Weights missing: {weights_path}"

    ref = np.load(ref_path)
    tokens = ref["prompt_tokens"]
    ref_logits = ref["logits"]
    ref_last_logits = ref["last_logits"]

    model = TinyGPTNumPy(weights_path, config_path)
    logits, trace = model.forward(tokens, capture_trace=True)

    # 1. Full sequence logits difference
    max_diff_logits = float(np.max(np.abs(logits - ref_logits)))
    print(f"\n[PARITY] Max full logits difference: {max_diff_logits:.8e}")
    assert max_diff_logits < 0.001, f"Logits parity failed: max diff {max_diff_logits} >= 0.001"
    assert max_diff_logits < 0.0001, f"Logits parity failed to reach < 0.0001 target: max diff {max_diff_logits}"

    # 2. Last token logits difference
    max_diff_last = float(np.max(np.abs(logits[-1] - ref_last_logits)))
    print(f"[PARITY] Max last-token logits difference: {max_diff_last:.8e}")
    assert max_diff_last < 0.0001

    # 3. Intermediates checks
    diff_emb = float(np.max(np.abs(trace["embeddings"] - ref["embeddings_init"])))
    assert diff_emb < 1e-6, f"Embeddings diff {diff_emb} >= 1e-6"

    for l in range(model.n_layer):
        diff_qkv = float(np.max(np.abs(trace["layers"][l]["qkv"] - ref[f"layer_{l}_qkv"])))
        diff_attn = float(np.max(np.abs(trace["layers"][l]["attn_weights"] - ref[f"layer_{l}_attn_weights"])))
        diff_mlp = float(np.max(np.abs(trace["layers"][l]["mlp_hidden"] - ref[f"layer_{l}_mlp_hidden"])))
        diff_res = float(np.max(np.abs(trace["layers"][l]["residual"] - ref[f"layer_{l}_residual"])))

        assert diff_qkv < 1e-4, f"Layer {l} QKV diff {diff_qkv} >= 1e-4"
        assert diff_attn < 1e-4, f"Layer {l} Attn diff {diff_attn} >= 1e-4"
        assert diff_mlp < 1e-4, f"Layer {l} MLP diff {diff_mlp} >= 1e-4"
        assert diff_res < 1e-4, f"Layer {l} Residual diff {diff_res} >= 1e-4"


def test_import_guard_gate() -> None:
    """AST/source inspection proving nothing in server/tinygpt/ imports torch or other ML frameworks."""
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    tinygpt_dir = os.path.join(base_dir, "tinygpt")

    prohibited_frameworks = {
        "torch",
        "pytorch",
        "tensorflow",
        "tf",
        "jax",
        "flax",
        "keras",
        "sklearn",
        "scipy",
        "onnx",
        "caffe",
    }

    py_files = [
        os.path.join(tinygpt_dir, f)
        for f in os.listdir(tinygpt_dir)
        if f.endswith(".py")
    ]
    assert len(py_files) >= 5, f"Expected at least 5 modules in tinygpt, found {len(py_files)}"

    for file_path in py_files:
        with open(file_path, "r", encoding="utf-8") as f:
            tree = ast.parse(f.read(), filename=file_path)

        for node in ast.walk(tree):
            if isinstance(node, ast.Import):
                for alias in node.names:
                    root_pkg = alias.name.split(".")[0].lower()
                    assert (
                        root_pkg not in prohibited_frameworks
                    ), f"Prohibited import '{alias.name}' detected in {file_path} (line {node.lineno})"
            elif isinstance(node, ast.ImportFrom):
                if node.module:
                    root_pkg = node.module.split(".")[0].lower()
                    assert (
                        root_pkg not in prohibited_frameworks
                    ), f"Prohibited from-import '{node.module}' detected in {file_path} (line {node.lineno})"
