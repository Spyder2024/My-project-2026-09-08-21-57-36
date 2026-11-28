"""Pure NumPy Trace Emitter for tinyGPT.

Emits all 10 schema-valid trace events in exact forward-pass order.
Zero PyTorch imports; pure NumPy and Python standard library only.
"""

from __future__ import annotations

import json
import os
from typing import Any, Dict, Generator, List, Sequence

try:
    from tinygpt.model_numpy import TinyGPTNumPy
    from tinygpt.sampler import Sampler
    from tinygpt.tokenizer import Tokenizer
except ImportError:
    from server.tinygpt.model_numpy import TinyGPTNumPy
    from server.tinygpt.sampler import Sampler
    from server.tinygpt.tokenizer import Tokenizer


class TraceEmitter:
    """Emits forward-pass trace events for tinyGPT inference."""

    def __init__(
        self,
        weights_path: str | None = None,
        config_path: str | None = None,
        vocab_path: str | None = None,
    ) -> None:
        base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
        if weights_path is None:
            weights_path = os.path.join(base_dir, "weights", "exported.npz")
        if config_path is None:
            config_path = os.path.join(base_dir, "weights", "config.json")
        if vocab_path is None:
            vocab_path = os.path.join(base_dir, "weights", "vocab.json")

        self.tokenizer: Tokenizer = Tokenizer.load(vocab_path)
        self.model: TinyGPTNumPy = TinyGPTNumPy(weights_path, config_path)
        self.sampler: Sampler = Sampler()

    def emit_trace(
        self,
        prompt: str,
        max_tokens: int = 10,
        temperature: float = 0.0,
        seed: int = 1337,
        top_k: int | None = None,
    ) -> Generator[Dict[str, Any], None, None]:
        """Yields trace event dictionaries in exact forward-pass order."""
        self.sampler.reset_seed(seed)

        # 1. Event: hello
        yield {
            "event": "hello",
            "model": "tinygpt",
            "version": "1.0",
            "config": {
                "block_size": self.model.block_size,
                "d_model": self.model.d_model,
                "head_dim": self.model.head_dim,
                "mlp_hidden": self.model.mlp_hidden,
                "n_head": self.model.n_head,
                "n_layer": self.model.n_layer,
                "vocab_size": self.model.vocab_size,
            },
            "seed": seed,
            "prompt": prompt,
            "max_tokens": max_tokens,
            "temperature": temperature,
            "top_k": top_k,
        }

        # 2. Event: tokenize
        tokens = self.tokenizer.encode(prompt)
        if not tokens:
            # Fallback to first character in vocab if empty prompt
            tokens = [0]
        context_tokens: List[int] = list(tokens)

        yield {
            "event": "tokenize",
            "prompt": prompt,
            "tokens": list(tokens),
            "characters": [self.tokenizer.decode([t]) for t in tokens],
            "count": len(tokens),
        }

        # If prompt itself exceeds block_size, slide window upfront
        while len(context_tokens) > self.model.block_size:
            evicted_id = context_tokens.pop(0)
            evicted_char = self.tokenizer.decode([evicted_id])
            yield {
                "event": "context_shift",
                "step": -1,
                "evicted_token": evicted_id,
                "evicted_char": evicted_char,
                "context_tokens": list(context_tokens),
                "context_chars": self.tokenizer.decode(context_tokens),
                "window_size": len(context_tokens),
            }

        # Autoregressive generation steps
        for step in range(max_tokens):
            # Run forward pass with trace capture
            _, trace = self.model.forward(context_tokens, capture_trace=True)

            # 3. Event: embeddings
            yield {
                "event": "embeddings",
                "step": step,
                "tokens": list(context_tokens),
                "token_embeddings": trace["tok_emb"].tolist(),
                "pos_embeddings": trace["pos_emb"].tolist(),
                "embeddings": trace["embeddings"].tolist(),
                "dim": self.model.d_model,
            }

            # Per-layer intermediates
            for l in range(self.model.n_layer):
                layer_data = trace["layers"][l]

                # Per-head QKV and attention row
                for h in range(self.model.n_head):
                    # 4. Event: qkv
                    yield {
                        "event": "qkv",
                        "step": step,
                        "layer": l,
                        "head": h,
                        "q": layer_data["q"][h, -1].tolist(),
                        "k": layer_data["k"][h, -1].tolist(),
                        "v": layer_data["v"][h, -1].tolist(),
                        "head_dim": self.model.head_dim,
                    }

                    # 5. Event: attn_row
                    yield {
                        "event": "attn_row",
                        "step": step,
                        "layer": l,
                        "head": h,
                        "weights": layer_data["attn_weights"][h, -1].tolist(),
                        "context_tokens": list(context_tokens),
                    }

                # 6. Event: mlp_hidden
                yield {
                    "event": "mlp_hidden",
                    "step": step,
                    "layer": l,
                    "activations": layer_data["mlp_hidden"][-1].tolist(),
                    "hidden_dim": self.model.mlp_hidden,
                }

                # 7. Event: residual
                yield {
                    "event": "residual",
                    "step": step,
                    "layer": l,
                    "residual": layer_data["residual"][-1].tolist(),
                    "dim": self.model.d_model,
                }

            # 8. Event: logits
            last_logits = trace["last_logits"]
            yield {
                "event": "logits",
                "step": step,
                "logits": last_logits.tolist(),
                "vocab_size": self.model.vocab_size,
            }

            # 9. Event: sampled
            chosen_id, prob, candidate_list = self.sampler.sample(
                last_logits,
                temperature=temperature,
                top_k=top_k,
            )
            chosen_char = self.tokenizer.decode([chosen_id])
            yield {
                "event": "sampled",
                "step": step,
                "token_id": chosen_id,
                "character": chosen_char,
                "probability": prob,
                "top_k": [
                    {
                        "id": c["id"],
                        "char": self.tokenizer.decode([c["id"]]),
                        "prob": c["prob"],
                    }
                    for c in candidate_list
                ],
            }

            # Append chosen token to context
            context_tokens.append(chosen_id)

            # 10. Event: context_shift (when context exceeds 16 tokens)
            if len(context_tokens) > self.model.block_size:
                evicted_id = context_tokens.pop(0)
                evicted_char = self.tokenizer.decode([evicted_id])
                yield {
                    "event": "context_shift",
                    "step": step,
                    "evicted_token": evicted_id,
                    "evicted_char": evicted_char,
                    "context_tokens": list(context_tokens),
                    "context_chars": self.tokenizer.decode(context_tokens),
                    "window_size": len(context_tokens),
                }

    def emit_json_lines(
        self,
        prompt: str,
        max_tokens: int = 10,
        temperature: float = 0.0,
        seed: int = 1337,
        top_k: int | None = None,
    ) -> Generator[str, None, None]:
        """Yields byte-identical JSON lines with sort_keys=True."""
        for event in self.emit_trace(
            prompt,
            max_tokens=max_tokens,
            temperature=temperature,
            seed=seed,
            top_k=top_k,
        ):
            yield json.dumps(event, sort_keys=True)
