"""Train tinyGPT on Tiny Shakespeare (CPU) and save PyTorch checkpoint."""

from __future__ import annotations

import json
import math
import os
import time
import torch
import torch.nn as nn
from torch.utils.data import Dataset, DataLoader

from server.tinygpt.tokenizer import Tokenizer

# Hyperparameters
VOCAB_SIZE = 65
BLOCK_SIZE = 16
N_LAYER = 2
N_HEAD = 4
D_MODEL = 64
MLP_HIDDEN = 256
HEAD_DIM = D_MODEL // N_HEAD  # 16
BATCH_SIZE = 64
MAX_ITERS = 600
LR = 2e-3
DEVICE = "cpu"
SEED = 1337

class CausalSelfAttention(nn.Module):
    def __init__(self, d_model: int = D_MODEL, n_head: int = N_HEAD, block_size: int = BLOCK_SIZE) -> None:
        super().__init__()
        self.n_head = n_head
        self.head_dim = d_model // n_head
        self.c_attn = nn.Linear(d_model, 3 * d_model, bias=True)
        self.c_proj = nn.Linear(d_model, d_model, bias=True)
        self.register_buffer(
            "bias",
            torch.tril(torch.ones(block_size, block_size)).view(1, 1, block_size, block_size),
        )

    def forward(self, x: torch.Tensor) -> torch.Tensor:
        B, T, C = x.size()
        qkv = self.c_attn(x)
        q, k, v = qkv.split(C, dim=2)
        k = k.view(B, T, self.n_head, self.head_dim).transpose(1, 2)
        q = q.view(B, T, self.n_head, self.head_dim).transpose(1, 2)
        v = v.view(B, T, self.n_head, self.head_dim).transpose(1, 2)
        att = (q @ k.transpose(-2, -1)) * (1.0 / math.sqrt(self.head_dim))
        att = att.masked_fill(self.bias[:, :, :T, :T] == 0, float("-inf"))
        att = torch.softmax(att, dim=-1)
        y = att @ v
        y = y.transpose(1, 2).contiguous().view(B, T, C)
        return self.c_proj(y)


class MLP(nn.Module):
    def __init__(self, d_model: int = D_MODEL, mlp_hidden: int = MLP_HIDDEN) -> None:
        super().__init__()
        self.c_fc = nn.Linear(d_model, mlp_hidden, bias=True)
        self.gelu = nn.GELU(approximate="tanh")
        self.c_proj = nn.Linear(mlp_hidden, d_model, bias=True)

    def forward(self, x: torch.Tensor) -> torch.Tensor:
        return self.c_proj(self.gelu(self.c_fc(x)))


class Block(nn.Module):
    def __init__(self, d_model: int = D_MODEL, n_head: int = N_HEAD, block_size: int = BLOCK_SIZE, mlp_hidden: int = MLP_HIDDEN) -> None:
        super().__init__()
        self.ln_1 = nn.LayerNorm(d_model)
        self.attn = CausalSelfAttention(d_model, n_head, block_size)
        self.ln_2 = nn.LayerNorm(d_model)
        self.mlp = MLP(d_model, mlp_hidden)

    def forward(self, x: torch.Tensor) -> torch.Tensor:
        x = x + self.attn(self.ln_1(x))
        x = x + self.mlp(self.ln_2(x))
        return x


class TinyGPT(nn.Module):
    def __init__(
        self,
        vocab_size: int = VOCAB_SIZE,
        d_model: int = D_MODEL,
        block_size: int = BLOCK_SIZE,
        n_layer: int = N_LAYER,
        n_head: int = N_HEAD,
        mlp_hidden: int = MLP_HIDDEN,
    ) -> None:
        super().__init__()
        self.vocab_size = vocab_size
        self.block_size = block_size
        self.d_model = d_model
        self.n_layer = n_layer
        self.n_head = n_head
        self.mlp_hidden = mlp_hidden

        self.wte = nn.Embedding(vocab_size, d_model)
        self.wpe = nn.Embedding(block_size, d_model)
        self.blocks = nn.ModuleList([Block(d_model, n_head, block_size, mlp_hidden) for _ in range(n_layer)])
        self.ln_f = nn.LayerNorm(d_model)
        self.lm_head = nn.Linear(d_model, vocab_size, bias=True)

    def forward(self, idx: torch.Tensor, targets: torch.Tensor | None = None) -> tuple[torch.Tensor, torch.Tensor | None]:
        B, T = idx.size()
        pos = torch.arange(0, T, dtype=torch.long, device=idx.device)
        x = self.wte(idx) + self.wpe(pos)
        for block in self.blocks:
            x = block(x)
        x = self.ln_f(x)
        logits = self.lm_head(x)

        loss = None
        if targets is not None:
            loss = nn.functional.cross_entropy(logits.view(-1, logits.size(-1)), targets.view(-1))
        return logits, loss


class CharDataset(Dataset):
    def __init__(self, data: torch.Tensor, block_size: int) -> None:
        self.data = data
        self.block_size = block_size

    def __len__(self) -> int:
        return len(self.data) - self.block_size

    def __getitem__(self, idx: int) -> tuple[torch.Tensor, torch.Tensor]:
        chunk = self.data[idx : idx + self.block_size + 1]
        x = chunk[:-1]
        y = chunk[1:]
        return x, y


def train() -> None:
    torch.manual_seed(SEED)
    data_path = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "data", "tiny_shakespeare.txt")
    with open(data_path, "r", encoding="utf-8") as f:
        text = f.read()

    tokenizer = Tokenizer.from_text(text)
    weights_dir = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "weights")
    os.makedirs(weights_dir, exist_ok=True)
    tokenizer.save(os.path.join(weights_dir, "vocab.json"))

    tokens = torch.tensor(tokenizer.encode(text), dtype=torch.long)
    dataset = CharDataset(tokens, BLOCK_SIZE)
    loader = DataLoader(dataset, batch_size=BATCH_SIZE, shuffle=True, drop_last=True)

    model = TinyGPT(vocab_size=tokenizer.vocab_size).to(DEVICE)
    total_params = sum(p.numel() for p in model.parameters() if p.requires_grad)
    print(f"TinyGPT initialized: {total_params} trainable parameters.")

    optimizer = torch.optim.AdamW(model.parameters(), lr=LR, weight_decay=1e-2)

    print("Beginning training...")
    iter_count = 0
    t0 = time.time()
    initial_loss = None
    final_loss = None

    for epoch in range(100):
        for x, y in loader:
            x, y = x.to(DEVICE), y.to(DEVICE)
            logits, loss = model(x, y)

            if initial_loss is None:
                initial_loss = loss.item()

            optimizer.zero_grad()
            loss.backward()
            optimizer.step()

            iter_count += 1
            if iter_count % 100 == 0 or iter_count == MAX_ITERS:
                print(f"Iter {iter_count}/{MAX_ITERS}: Loss = {loss.item():.4f}")

            if iter_count >= MAX_ITERS:
                final_loss = loss.item()
                break
        if iter_count >= MAX_ITERS:
            break

    elapsed = time.time() - t0
    print(f"Training completed in {elapsed:.2f}s. Initial loss: {initial_loss:.4f} -> Final loss: {final_loss:.4f}")

    ckpt_path = os.path.join(weights_dir, "tinygpt_model.pt")
    torch.save(model.state_dict(), ckpt_path)
    print(f"Saved PyTorch checkpoint to {ckpt_path}")


if __name__ == "__main__":
    train()
