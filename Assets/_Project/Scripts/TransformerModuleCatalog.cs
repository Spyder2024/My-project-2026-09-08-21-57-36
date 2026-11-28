namespace TransformerXR;

using System;
using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public sealed class TransformerModuleInfo
{
    public int ModuleNumber;
    public string Title;
    public string ShortName;
    public string StationName;
    public string EventTypeName;
    public int TargetLayer; // -1 if not layer-specific, 0 for Layer 0, 1 for Layer 1
    public Vector3 CameraPosition;
    public Color AccentColor;
    public string ParameterCount;
    public string TensorShapes;
    public string Formula;
    public string AudioFileName;
    [TextArea(2, 4)]
    public string Description;
}

public static class TransformerModuleCatalog
{
    public static readonly Vector3 OverviewCameraPos = new Vector3(0.0f, 3.8f, -14.5f);

    private static readonly List<TransformerModuleInfo> s_Modules = new List<TransformerModuleInfo>
    {
        // Module 1: Tokenization -> Station 1: Tokenizer Rack (X = -10.8)
        new TransformerModuleInfo
        {
            ModuleNumber = 1,
            Title = "1. Input Tokenization",
            ShortName = "1. Tokenize",
            StationName = "Station 1: Tokenizer Rack",
            EventTypeName = "tokenize",
            TargetLayer = -1,
            CameraPosition = new Vector3(-10.05f, 2.4f, -4.6f),
            AccentColor = new Color(0.96f, 0.62f, 0.04f), // Warm Amber #F59E0B
            ParameterCount = "Vocab Table: 0 params (Fixed 65-char ASCII dictionary)",
            TensorShapes = "Input: String -> Tokens: (B, T) in [0, 64]",
            Formula = "token_ids = [vocab[ch] for ch in prompt]",
            AudioFileName = "narration_01_tokenize.mp3",
            Description = "Character-level tokenizer mapping incoming UTF-8 characters to 65 vocabulary indices. Fills up to 16 context slots."
        },

        // Module 2: Embeddings -> Station 2: Embedding Studio (X = -6.8)
        new TransformerModuleInfo
        {
            ModuleNumber = 2,
            Title = "2. Token & Positional Embeddings",
            ShortName = "2. Embeddings",
            StationName = "Station 2: Embedding Studio",
            EventTypeName = "embeddings",
            TargetLayer = -1,
            CameraPosition = new Vector3(-6.05f, 2.4f, -4.6f),
            AccentColor = new Color(0.08f, 0.72f, 0.65f), // Teal #14B8A6
            ParameterCount = "E_tok: 4,160 params + E_pos: 1,024 params = 5,184 (4.7%)",
            TensorShapes = "E_tok: (65, 64), E_pos: (16, 64) -> x_0: (B, T, 64)",
            Formula = "x[t] = E_tok[token_ids[t]] + E_pos[t]",
            AudioFileName = "narration_02_embeddings.mp3",
            Description = "Learned 64-dimensional token embeddings added elementwise to learned 16-position embeddings, preserving identity & order."
        },

        // Module 3: Pre-LayerNorm & QKV -> Station 3: Layer 0 Attention & QKV (X = -2.6)
        new TransformerModuleInfo
        {
            ModuleNumber = 3,
            Title = "3. Pre-LayerNorm & QKV Projections",
            ShortName = "3. QKV Proj",
            StationName = "Station 3: Layer 0 QKV Bars",
            EventTypeName = "qkv",
            TargetLayer = 0,
            CameraPosition = new Vector3(-1.85f, 2.1f, -4.3f),
            AccentColor = new Color(0.55f, 0.36f, 0.96f), // Electric Violet #8B5CF6
            ParameterCount = "LN_1: 128 + W_qkv: 12,288 params = 12,416 (11.3%)",
            TensorShapes = "x: (B, T, 64) -> Q, K, V: (B, 4 heads, T, 16 d_head)",
            Formula = "Q, K, V = Linear_qkv( LayerNorm(x) )",
            AudioFileName = "narration_03_qkv.mp3",
            Description = "Pre-LayerNorm normalizes activation variance before projecting into Query, Key, and Value vectors across 4 parallel heads."
        },

        // Module 4: Scaled Dot-Product Causal Attention -> Station 3: Attention Deck (X = -2.6)
        new TransformerModuleInfo
        {
            ModuleNumber = 4,
            Title = "4. Scaled Dot-Product Causal Attention",
            ShortName = "4. Attention",
            StationName = "Station 3: 4-Head Magma Heatmaps",
            EventTypeName = "attn_row",
            TargetLayer = 0,
            CameraPosition = new Vector3(-1.85f, 3.1f, -4.5f),
            AccentColor = new Color(0.55f, 0.36f, 0.96f), // Electric Violet #8B5CF6
            ParameterCount = "Attention Math: 0 params, W_proj: 4,096 params (3.7%)",
            TensorShapes = "QK^T / 4: (B, 4, T, T) -> Attn Weights: (B, 4, T, T)",
            Formula = "A = softmax( (Q K^T / sqrt(16)) + Mask ) V",
            AudioFileName = "narration_04_attention.mp3",
            Description = "Pairwise token affinities scaled by sqrt(16)=4, masked so past tokens cannot attend to future characters."
        },

        // Module 5: Feed-Forward MLP & GELU -> Station 4: Layer 0 MLP & GELU (X = +2.2)
        new TransformerModuleInfo
        {
            ModuleNumber = 5,
            Title = "5. Feed-Forward MLP & GELU",
            ShortName = "5. MLP Grid",
            StationName = "Station 4: 256-Bar 3D MLP Grid",
            EventTypeName = "mlp_hidden",
            TargetLayer = 0,
            CameraPosition = new Vector3(+2.95f, 2.4f, -4.6f),
            AccentColor = new Color(0.93f, 0.28f, 0.60f), // Magenta #EC4899
            ParameterCount = "W1 (64x256) + W2 (256x64): 33,088 params (30.2%)",
            TensorShapes = "In: (B, T, 64) -> Hidden: (B, T, 256) -> Out: (B, T, 64)",
            Formula = "MLP(x) = ( GELU( LN(x) W_1 + b_1 ) ) W_2 + b_2",
            AudioFileName = "narration_05_mlp.mp3",
            Description = "Nonlinear feature expansion into 256 hidden neurons activated by GELU, filtering representations."
        },

        // Module 6: Residual Stream Highway -> Station 7 Underneath (X = 0, Y = 0.35)
        new TransformerModuleInfo
        {
            ModuleNumber = 6,
            Title = "6. Residual Stream Highway",
            ShortName = "6. Residual",
            StationName = "Station 7: Pearl & Gold Conduit",
            EventTypeName = "residual",
            TargetLayer = -1,
            CameraPosition = new Vector3(+0.75f, 1.3f, -5.6f),
            AccentColor = new Color(0.99f, 0.88f, 0.28f), // Gold & Pearl #FDE047
            ParameterCount = "Identity Highway: 0 params (Gradient Preserving)",
            TensorShapes = "Residual State Vector: (B, T, 64) continuous accumulator",
            Formula = "x_next = x_prev + Sublayer( LayerNorm(x_prev) )",
            AudioFileName = "narration_06_residual.mp3",
            Description = "Identity highway linking Stations 2 -> 3 -> 4 -> 5 -> 6, accumulating features without vanishing gradients."
        },

        // Module 7: Deep Layer 1 Block -> Station 5: Layer 1 Deep Block (X = +6.8)
        new TransformerModuleInfo
        {
            ModuleNumber = 7,
            Title = "7. Deep Layer 1 Refinement",
            ShortName = "7. Layer 1",
            StationName = "Station 5: Layer 1 Deep Block",
            EventTypeName = "layer1",
            TargetLayer = 1,
            CameraPosition = new Vector3(+7.55f, 2.4f, -4.6f),
            AccentColor = new Color(0.98f, 0.45f, 0.09f), // Sunset Coral #F97316
            ParameterCount = "Layer 1 Block: 49,664 params (45.4% of total tinyGPT)",
            TensorShapes = "Layer 1 In: (B, T, 64) -> Layer 1 Out: (B, T, 64)",
            Formula = "Block_1(x) = MLP_1( Attn_1( LN(x) ) + x ) + x",
            AudioFileName = "narration_07_layer1.mp3",
            Description = "Second identical transformer block composing higher-level syntax and Shakespearean grammar on Layer 0."
        },

        // Module 8: Logits Ring -> Station 6 Left Half (X = +10.4)
        new TransformerModuleInfo
        {
            ModuleNumber = 8,
            Title = "8. Final LayerNorm & Logits Ring",
            ShortName = "8. Logits",
            StationName = "Station 6 Left: 65-Char Logits Ring",
            EventTypeName = "logits",
            TargetLayer = -1,
            CameraPosition = new Vector3(+11.15f, 2.4f, -4.4f),
            AccentColor = new Color(0.06f, 0.73f, 0.51f), // Emerald #10B981
            ParameterCount = "LN_final: 128 + LM Head (64x65): 4,225 params (3.9%)",
            TensorShapes = "Hidden: (B, 1, 64) -> Unnormalized Logits: (B, 1, 65)",
            Formula = "logits = LN_final(x[:, -1, :]) W_head + b_head",
            AudioFileName = "narration_08_logits.mp3",
            Description = "Projects final normalized hidden state into raw unnormalized prediction scores for all 65 vocabulary symbols."
        },

        // Module 9: Softmax & Sampling -> Station 6 Right Half (X = +12.0)
        new TransformerModuleInfo
        {
            ModuleNumber = 9,
            Title = "9. Softmax & Stochastic Sampling",
            ShortName = "9. Sampling",
            StationName = "Station 6 Right: Top-5 Probability Bars",
            EventTypeName = "sampled",
            TargetLayer = -1,
            CameraPosition = new Vector3(+12.75f, 2.4f, -4.4f),
            AccentColor = new Color(0.06f, 0.73f, 0.51f), // Emerald #10B981
            ParameterCount = "Softmax / Sampling: 0 params (Config: T=0.8, Top-K=5)",
            TensorShapes = "Logits: (65,) -> Probabilities: (65,) -> Chosen: (1,)",
            Formula = "P(i) = exp(logits[i] / T) / sum_j exp(logits[j] / T)",
            AudioFileName = "narration_09_sampling.mp3",
            Description = "Temperature scales sharpness; Top-5 probability bars show candidates; random sampling picks winning next token."
        },

        // Module 10: Autoregressive Loop -> Station 7 (X = 0, Y = 6.4)
        new TransformerModuleInfo
        {
            ModuleNumber = 10,
            Title = "10. Autoregressive Loop & Context Shift",
            ShortName = "10. Context Shift",
            StationName = "Station 7: Live Output Board",
            EventTypeName = "context_shift",
            TargetLayer = -1,
            CameraPosition = new Vector3(+0.85f, 6.4f, -5.2f),
            AccentColor = new Color(0.89f, 0.91f, 0.94f), // Brushed Silver #E2E8F0
            ParameterCount = "Total Model Footprint: 109,505 Parameters",
            TensorShapes = "Context Window: max 16 chars; shift drops t=0",
            Formula = "if len(seq) > 16: seq = seq[-16:]  # sliding window",
            AudioFileName = "narration_10_context.mp3",
            Description = "Sampled character appends to context. Oldest character slides out when full (T=16), looping indefinitely."
        }
    };

    public static int Count => s_Modules.Count;

    public static TransformerModuleInfo GetModule(int index1Based)
    {
        int idx = Mathf.Clamp(index1Based - 1, 0, s_Modules.Count - 1);
        return s_Modules[idx];
    }

    public static List<TransformerModuleInfo> GetAllModules()
    {
        return s_Modules;
    }
}
