#!/usr/bin/env python3
"""
generate_narration.py

Generates the 10 in-depth interactive module narration audio clips for TransformerXR
using Microsoft's edge-tts Indian English neural voice (en-IN-PrabhatNeural).
Saves directly as .mp3 files into Assets/_Project/Audio/Narration/ and deletes old .wav files.
"""

import asyncio
import os
import shutil
import sys
import edge_tts

VOICE = "en-IN-PrabhatNeural"
RATE = "-4%"

SCRIPTS = [
    (
        "narration_01_tokenize.mp3",
        "Input Tokenization splits incoming text into discrete character tokens using a sixty-five symbol vocabulary. In tiny G P T, each character maps to a numerical index, loading the prompt into the initial sixteen-position context block."
    ),
    (
        "narration_02_embeddings.mp3",
        "Token and Positional Embeddings translate discrete IDs into continuous sixty-four dimensional vectors computed with num-pie. Learned token embeddings and learned positional embeddings sum together, preserving semantic identity and sequence order."
    ),
    (
        "narration_03_qkv.mp3",
        "Before attention, pre-LayerNorm stabilizes activation variance. Linear projection matrices split the sixty-four dimensional hidden state into Query, Key, and Value vectors across four parallel attention heads."
    ),
    (
        "narration_04_attention.mp3",
        "Scaled Dot-Product Causal Attention computes pairwise token affinities using Query times Key transpose divided by square root of sixteen. A lower-triangular causal mask prevents tokens from attending to future positions."
    ),
    (
        "narration_05_mlp.mp3",
        "The feed-forward network expands sixty-four dimensions up to two hundred fifty-six hidden neurons. Non-linear GELU activation filters features before projecting back down to sixty-four dimensions."
    ),
    (
        "narration_06_residual.mp3",
        "The Residual Stream acts as an identity highway across all transformer blocks. Layer outputs add directly into this stream via skip connections, preserving gradient flow and accumulating semantic state."
    ),
    (
        "narration_07_layer1.mp3",
        "Layer One stacks a second complete transformer block of attention and MLP layers. Operating on Layer Zero representations, it refines higher-level multi-token dependencies and grammatical phrasing."
    ),
    (
        "narration_08_logits.mp3",
        "After final LayerNorm, the linear Language Model head projects sixty-four dimensional hidden states into sixty-five raw unnormalized logit scores across the entire character vocabulary."
    ),
    (
        "narration_09_sampling.mp3",
        "Softmax converts logits into a valid probability distribution. Temperature scales prediction entropy, Top-K truncates unlikely tails, and random sampling picks the winning next token to extend text."
    ),
    (
        "narration_10_context.mp3",
        "In the autoregressive loop, each generated character appends to the sequence. When the sixteen-token limit is reached, the oldest character is evicted, shifting the context forward for the next autoregressive step."
    )
]

async def generate_clip(filename: str, text: str, out_dir: str):
    out_path = os.path.join(out_dir, filename)
    communicate = edge_tts.Communicate(text, voice=VOICE, rate=RATE)
    await communicate.save(out_path)
    size = os.path.getsize(out_path) if os.path.exists(out_path) else 0
    print(f"  -> Generated {filename} ({size} bytes) with {VOICE}")
    return out_path

async def main_async():
    repo_root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
    out_dir = os.path.join(repo_root, "Assets", "_Project", "Audio", "Narration")
    os.makedirs(out_dir, exist_ok=True)

    alt_out_dir = r"D:\Program Files\Unity\Projects\My project\Assets\_Project\Audio\Narration"
    has_alt = os.path.exists(r"D:\Program Files\Unity\Projects\My project\Assets\_Project")
    if has_alt:
        os.makedirs(alt_out_dir, exist_ok=True)

    print(f"[edge-tts] Cleaning up old .wav narration files...")
    for f in os.listdir(out_dir):
        if f.endswith(".wav"):
            try:
                os.remove(os.path.join(out_dir, f))
                meta_file = os.path.join(out_dir, f + ".meta")
                if os.path.exists(meta_file):
                    os.remove(meta_file)
            except Exception as e:
                print(f"  Warning removing {f}: {e}")

    if has_alt:
        for f in os.listdir(alt_out_dir):
            if f.endswith(".wav"):
                try:
                    os.remove(os.path.join(alt_out_dir, f))
                    meta_file = os.path.join(alt_out_dir, f + ".meta")
                    if os.path.exists(meta_file):
                        os.remove(meta_file)
                except Exception as e:
                    print(f"  Warning removing {f}: {e}")

    print(f"[edge-tts] Synthesizing 10 narration clips using Indian English neural voice '{VOICE}' (rate={RATE})...")
    for filename, text in SCRIPTS:
        out_path = await generate_clip(filename, text, out_dir)
        if has_alt:
            alt_path = os.path.join(alt_out_dir, filename)
            shutil.copy2(out_path, alt_path)

    print("[SUCCESS] All 10 Indian English neural narration MP3s generated and mirrored successfully.")

def main():
    asyncio.run(main_async())

if __name__ == "__main__":
    main()
