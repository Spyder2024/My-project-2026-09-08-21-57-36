"""Deterministic and temperature-based sampler for tinyGPT using a seeded NumPy Generator.

Zero PyTorch imports; pure NumPy and Python standard library only.
"""

from __future__ import annotations

from typing import Any, Dict, List, Tuple
import numpy as np


class Sampler:
    """Samples next token from raw logits using a seeded np.random.Generator."""

    def __init__(self, seed: int = 1337) -> None:
        self.seed: int = seed
        self.rng: np.random.Generator = np.random.default_rng(seed)

    def reset_seed(self, seed: int) -> None:
        """Resets the random generator with a new seed."""
        self.seed = seed
        self.rng = np.random.default_rng(seed)

    def sample(
        self,
        logits: np.ndarray,
        temperature: float = 0.0,
        top_k: int | None = None,
    ) -> Tuple[int, float, List[Dict[str, Any]]]:
        """Samples a single token from 1D logits array of shape (vocab_size,).

        Args:
            logits: (vocab_size,) float32 raw scores.
            temperature: Sampling temperature. 0.0 = deterministic argmax.
            top_k: Optional top-k filtering and telemetry candidate count. None = report top-5 without filtering.

        Returns:
            chosen_token_id: int index of selected token.
            chosen_prob: float probability of the selected token.
            top_candidates: List of top_k dictionaries with 'id' and 'prob'.
        """
        vocab_size = len(logits)

        # Compute full softmax distribution for reporting probabilities
        logits_max = np.max(logits)
        exp_logits = np.exp(logits - logits_max)
        probs_all = (exp_logits / np.sum(exp_logits)).astype(np.float32)

        # Candidate count for telemetry
        num_candidates = min(top_k if (top_k is not None and top_k >= 1) else 5, vocab_size)
        top_indices = np.argsort(logits)[::-1][:num_candidates]
        top_candidates = [
            {"id": int(idx), "prob": float(probs_all[idx])} for idx in top_indices
        ]

        if temperature <= 0.0:
            # Deterministic argmax
            chosen_id = int(np.argmax(logits))
            chosen_prob = float(probs_all[chosen_id])
            return chosen_id, chosen_prob, top_candidates

        # Temperature scaling
        scaled_logits = logits.copy().astype(np.float64) / max(temperature, 1e-6)
        if top_k is not None and top_k < vocab_size:
            mask = np.ones(vocab_size, dtype=bool)
            mask[top_indices] = False
            scaled_logits[mask] = -np.inf

        scaled_max = np.max(scaled_logits)
        exp_scaled = np.exp(scaled_logits - scaled_max)
        probs_scaled = exp_scaled / np.sum(exp_scaled)

        # Sample using seeded generator
        chosen_id = int(self.rng.choice(vocab_size, p=probs_scaled))
        chosen_prob = float(probs_all[chosen_id])
        return chosen_id, chosen_prob, top_candidates
