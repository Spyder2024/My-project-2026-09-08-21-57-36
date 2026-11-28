"""Character-level Tokenizer for tinyGPT."""

from __future__ import annotations

import json
from typing import Dict, List, Sequence


class Tokenizer:
    """Character-level tokenizer supporting encoding, decoding, and JSON persistence."""

    def __init__(self, chars: Sequence[str] | None = None) -> None:
        if chars is not None:
            self.chars: List[str] = sorted(list(set(chars)))
            self.vocab_size: int = len(self.chars)
            self.stoi: Dict[str, int] = {ch: i for i, ch in enumerate(self.chars)}
            self.itos: Dict[int, str] = {i: ch for i, ch in enumerate(self.chars)}
        else:
            self.chars = []
            self.vocab_size = 0
            self.stoi = {}
            self.itos = {}

    @classmethod
    def from_text(cls, text: str) -> Tokenizer:
        """Derives vocabulary from the distinct characters in the given corpus."""
        chars = sorted(list(set(text)))
        return cls(chars)

    def encode(self, text: str) -> List[int]:
        """Encodes a string into a list of token integer IDs."""
        return [self.stoi[c] for c in text if c in self.stoi]

    def decode(self, tokens: Sequence[int]) -> str:
        """Decodes a sequence of integer token IDs into a string."""
        return "".join(self.itos[t] for t in tokens if t in self.itos)

    def save(self, filepath: str) -> None:
        """Saves vocabulary mapping to a sorted JSON file."""
        data = {
            "vocab_size": self.vocab_size,
            "chars": self.chars,
            "stoi": self.stoi,
            "itos": {str(k): v for k, v in self.itos.items()},
        }
        with open(filepath, "w", encoding="utf-8") as f:
            json.dump(data, f, indent=2, sort_keys=True)

    @classmethod
    def load(cls, filepath: str) -> Tokenizer:
        """Loads vocabulary mapping from a JSON file."""
        with open(filepath, "r", encoding="utf-8") as f:
            data = json.load(f)
        tok = cls(data["chars"])
        return tok
