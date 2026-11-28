"""Export trained PyTorch weights to NumPy format and create reference test fixtures."""

from __future__ import annotations

import json
import math
import os
import numpy as np
import torch
import torch.nn as nn

from server.scripts.train import TinyGPT, BLOCK_SIZE, D_MODEL, N_LAYER, N_HEAD, MLP_HIDDEN, HEAD_DIM, VOCAB_SIZE
from server.tinygpt.tokenizer import Tokenizer

def export() -> None:
    base_dir = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    weights_dir = os.path.join(base_dir, "weights")
    fixtures_dir = os.path.join(base_dir, "fixtures")
    os.makedirs(weights_dir, exist_ok=True)
    os.makedirs(fixtures_dir, exist_ok=True)

    ckpt_path = os.path.join(weights_dir, "tinygpt_model.pt")
    if not os.path.exists(ckpt_path):
        print(f"Checkpoint not found at {ckpt_path}. Running training first...")
        from server.scripts.train import train
        train()

    # Load Tokenizer
    vocab_path = os.path.join(weights_dir, "vocab.json")
    tokenizer = Tokenizer.load(vocab_path)
    vocab_size = tokenizer.vocab_size

    # Load Model
    model = TinyGPT(vocab_size=vocab_size)
    state_dict = torch.load(ckpt_path, map_location="cpu", weights_only=True)
    model.load_state_dict(state_dict)
    model.eval()

    # Export NumPy weights dictionary
    np_weights: dict[str, np.ndarray] = {}
    for name, param in model.named_parameters():
        np_weights[name] = param.detach().cpu().numpy().astype(np.float32)

    exported_npz = os.path.join(weights_dir, "exported.npz")
    np.savez_compressed(exported_npz, **np_weights)
    print(f"Exported {len(np_weights)} parameter tensors to {exported_npz}")

    # Export config.json
    config = {
        "vocab_size": vocab_size,
        "block_size": BLOCK_SIZE,
        "d_model": D_MODEL,
        "n_layer": N_LAYER,
        "n_head": N_HEAD,
        "head_dim": HEAD_DIM,
        "mlp_hidden": MLP_HIDDEN,
        "dropout": 0.0,
    }
    config_path = os.path.join(weights_dir, "config.json")
    with open(config_path, "w", encoding="utf-8") as f:
        json.dump(config, f, indent=2, sort_keys=True)
    print(f"Saved model config to {config_path}")

    # Generate reference fixture with detailed intermediates
    prompt = "ROMEO:\n"
    tokens = tokenizer.encode(prompt)
    idx = torch.tensor([tokens], dtype=torch.long)
    B, T = idx.size()

    with torch.no_grad():
        pos = torch.arange(0, T, dtype=torch.long)
        tok_emb = model.wte(idx)
        pos_emb = model.wpe(pos)
        x = tok_emb + pos_emb
        emb_init = x.clone()

        fixtures: dict[str, np.ndarray] = {
            "prompt_tokens": np.array(tokens, dtype=np.int32),
            "embeddings_init": emb_init.squeeze(0).numpy().astype(np.float32),
            "tok_emb": tok_emb.squeeze(0).numpy().astype(np.float32),
            "pos_emb": pos_emb.numpy().astype(np.float32),
        }

        for l, block in enumerate(model.blocks):
            # ln1
            x_norm1 = block.ln_1(x)
            # attn qkv
            qkv = block.attn.c_attn(x_norm1)
            q, k, v = qkv.split(D_MODEL, dim=2)
            k_t = k.view(B, T, N_HEAD, HEAD_DIM).transpose(1, 2)
            q_t = q.view(B, T, N_HEAD, HEAD_DIM).transpose(1, 2)
            v_t = v.view(B, T, N_HEAD, HEAD_DIM).transpose(1, 2)
            att = (q_t @ k_t.transpose(-2, -1)) * (1.0 / math.sqrt(HEAD_DIM))
            att = att.masked_fill(block.attn.bias[:, :, :T, :T] == 0, float("-inf"))
            att_weights = torch.softmax(att, dim=-1)
            y = att_weights @ v_t
            y = y.transpose(1, 2).contiguous().view(B, T, D_MODEL)
            attn_out = block.attn.c_proj(y)
            x_after_attn = x + attn_out

            # ln2
            x_norm2 = block.ln_2(x_after_attn)
            # mlp
            mlp_fc = block.mlp.c_fc(x_norm2)
            mlp_act = block.mlp.gelu(mlp_fc)
            mlp_out = block.mlp.c_proj(mlp_act)
            x = x_after_attn + mlp_out

            fixtures[f"layer_{l}_qkv"] = qkv.squeeze(0).numpy().astype(np.float32)
            fixtures[f"layer_{l}_attn_weights"] = att_weights.squeeze(0).numpy().astype(np.float32)
            fixtures[f"layer_{l}_mlp_hidden"] = mlp_act.squeeze(0).numpy().astype(np.float32)
            fixtures[f"layer_{l}_residual"] = x.squeeze(0).numpy().astype(np.float32)

        x_final = model.ln_f(x)
        logits = model.lm_head(x_final)

        fixtures["ln_f_out"] = x_final.squeeze(0).numpy().astype(np.float32)
        fixtures["logits"] = logits.squeeze(0).numpy().astype(np.float32)
        fixtures["last_logits"] = logits[0, -1].numpy().astype(np.float32)

    ref_fixture_path = os.path.join(fixtures_dir, "reference_trace.npz")
    np.savez_compressed(ref_fixture_path, **fixtures)
    print(f"Saved PyTorch reference trace fixture to {ref_fixture_path}")


if __name__ == "__main__":
    export()
