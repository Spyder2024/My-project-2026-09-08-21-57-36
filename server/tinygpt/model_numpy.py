"""Pure NumPy implementation of tinyGPT (Decoder-only pre-LayerNorm Transformer).

Uses float32 and Python standard library ONLY. Zero external ML framework imports.
"""

from __future__ import annotations

import json
import math
import os
from typing import Any, Dict, List, Sequence, Tuple
import numpy as np


def layer_norm(x: np.ndarray, gamma: np.ndarray, beta: np.ndarray, eps: float = 1e-5) -> np.ndarray:
    """Applies pre-LayerNorm along the last dimension."""
    mean = np.mean(x, axis=-1, keepdims=True)
    var = np.var(x, axis=-1, keepdims=True)
    x_norm = (x - mean) / np.sqrt(var + eps)
    return (x_norm * gamma + beta).astype(np.float32)


def gelu(x: np.ndarray) -> np.ndarray:
    """GELU activation with tanh approximation (matches PyTorch approximate='tanh')."""
    return (0.5 * x * (1.0 + np.tanh(np.sqrt(2.0 / np.pi) * (x + 0.044715 * np.power(x, 3))))).astype(np.float32)


def softmax(x: np.ndarray, axis: int = -1) -> np.ndarray:
    """Numerically stable softmax."""
    x_max = np.max(x, axis=axis, keepdims=True)
    exp_x = np.exp(x - x_max)
    return (exp_x / np.sum(exp_x, axis=axis, keepdims=True)).astype(np.float32)


class TinyGPTNumPy:
    """Pure NumPy inference model for tinyGPT."""

    def __init__(self, weights_path: str, config_path: str | None = None) -> None:
        self.weights: Dict[str, np.ndarray] = dict(np.load(weights_path))

        if config_path is None:
            config_path = os.path.join(os.path.dirname(weights_path), "config.json")
        with open(config_path, "r", encoding="utf-8") as f:
            self.config: Dict[str, Any] = json.load(f)

        self.vocab_size: int = int(self.config["vocab_size"])
        self.block_size: int = int(self.config["block_size"])
        self.d_model: int = int(self.config["d_model"])
        self.n_layer: int = int(self.config["n_layer"])
        self.n_head: int = int(self.config["n_head"])
        self.head_dim: int = int(self.config["head_dim"])
        self.mlp_hidden: int = int(self.config["mlp_hidden"])

    def forward(
        self, tokens: Sequence[int], capture_trace: bool = False
    ) -> Tuple[np.ndarray, Dict[str, Any]]:
        """Runs the forward pass for token sequence of length T <= block_size.

        Args:
            tokens: Sequence of token integer IDs of length T.
            capture_trace: If True, returns detailed per-layer intermediates.

        Returns:
            logits: (T, vocab_size) float32 array.
            trace: Dictionary of intermediate activation tensors for trace emission.
        """
        tok_arr = np.array(tokens, dtype=np.int32)
        T = len(tok_arr)
        if T > self.block_size:
            raise ValueError(f"Sequence length {T} exceeds block_size {self.block_size}")

        pos_arr = np.arange(T, dtype=np.int32)

        # 1. Embeddings: token + positional
        tok_emb = self.weights["wte.weight"][tok_arr]  # (T, d_model)
        pos_emb = self.weights["wpe.weight"][pos_arr]  # (T, d_model)
        x = (tok_emb + pos_emb).astype(np.float32)

        trace: Dict[str, Any] = {}
        if capture_trace:
            trace["tokens"] = tok_arr.tolist()
            trace["tok_emb"] = tok_emb
            trace["pos_emb"] = pos_emb
            trace["embeddings"] = x
            trace["layers"] = []

        # 2. Transformer Blocks
        for l in range(self.n_layer):
            layer_prefix = f"blocks.{l}"
            layer_trace: Dict[str, Any] = {}

            # Pre-LayerNorm 1
            ln1_w = self.weights[f"{layer_prefix}.ln_1.weight"]
            ln1_b = self.weights[f"{layer_prefix}.ln_1.bias"]
            x_norm1 = layer_norm(x, ln1_w, ln1_b)

            # Causal Self-Attention
            c_attn_w = self.weights[f"{layer_prefix}.attn.c_attn.weight"]  # (192, 64)
            c_attn_b = self.weights[f"{layer_prefix}.attn.c_attn.bias"]    # (192,)
            qkv = (x_norm1 @ c_attn_w.T + c_attn_b).astype(np.float32)    # (T, 192)

            # Split into Q, K, V each (T, d_model)
            q, k, v = np.split(qkv, 3, axis=-1)

            # Reshape to (n_head, T, head_dim)
            q = q.reshape(T, self.n_head, self.head_dim).transpose(1, 0, 2)
            k = k.reshape(T, self.n_head, self.head_dim).transpose(1, 0, 2)
            v = v.reshape(T, self.n_head, self.head_dim).transpose(1, 0, 2)

            # Attention scores: (q @ k.T) / sqrt(head_dim)
            scale = 1.0 / math.sqrt(self.head_dim)
            att = (q @ k.transpose(0, 2, 1)) * scale  # (n_head, T, T)

            # Causal Mask (upper triangle masked with -1e9)
            mask = np.triu(np.ones((T, T), dtype=bool), k=1)
            att = np.where(mask, -1e9, att)
            attn_weights = softmax(att, axis=-1)  # (n_head, T, T)

            # Value aggregation
            y = attn_weights @ v  # (n_head, T, head_dim)
            y = y.transpose(1, 0, 2).reshape(T, self.d_model)  # (T, d_model)

            # Output projection + residual
            c_proj_w = self.weights[f"{layer_prefix}.attn.c_proj.weight"]  # (64, 64)
            c_proj_b = self.weights[f"{layer_prefix}.attn.c_proj.bias"]    # (64,)
            attn_out = (y @ c_proj_w.T + c_proj_b).astype(np.float32)
            x = (x + attn_out).astype(np.float32)

            # Pre-LayerNorm 2
            ln2_w = self.weights[f"{layer_prefix}.ln_2.weight"]
            ln2_b = self.weights[f"{layer_prefix}.ln_2.bias"]
            x_norm2 = layer_norm(x, ln2_w, ln2_b)

            # MLP
            c_fc_w = self.weights[f"{layer_prefix}.mlp.c_fc.weight"]    # (256, 64)
            c_fc_b = self.weights[f"{layer_prefix}.mlp.c_fc.bias"]      # (256,)
            h = (x_norm2 @ c_fc_w.T + c_fc_b).astype(np.float32)
            h_act = gelu(h)

            c_mlp_proj_w = self.weights[f"{layer_prefix}.mlp.c_proj.weight"]  # (64, 256)
            c_mlp_proj_b = self.weights[f"{layer_prefix}.mlp.c_proj.bias"]    # (64,)
            mlp_out = (h_act @ c_mlp_proj_w.T + c_mlp_proj_b).astype(np.float32)
            x = (x + mlp_out).astype(np.float32)

            if capture_trace:
                layer_trace["qkv"] = qkv
                layer_trace["q"] = q
                layer_trace["k"] = k
                layer_trace["v"] = v
                layer_trace["attn_weights"] = attn_weights
                layer_trace["mlp_hidden"] = h_act
                layer_trace["residual"] = x
                trace["layers"].append(layer_trace)

        # 3. Final LayerNorm
        ln_f_w = self.weights["ln_f.weight"]
        ln_f_b = self.weights["ln_f.bias"]
        x_final = layer_norm(x, ln_f_w, ln_f_b)

        # 4. Output Logits
        lm_head_w = self.weights["lm_head.weight"]  # (vocab_size, d_model)
        lm_head_b = self.weights["lm_head.bias"]    # (vocab_size,)
        logits = (x_final @ lm_head_w.T + lm_head_b).astype(np.float32)

        if capture_trace:
            trace["ln_f_out"] = x_final
            trace["logits"] = logits
            trace["last_logits"] = logits[-1]

        return logits, trace
