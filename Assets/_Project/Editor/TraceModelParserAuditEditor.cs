#if UNITY_EDITOR
namespace TransformerXR.Editor;

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using TransformerXR;

public static class TraceModelParserAuditEditor
{
    [MenuItem("TransformerXR/Tests/Audit Trace Models")]
    public static void AuditTraceModels()
    {
        Debug.Log("=== TransformerXR TraceModels & Parser Audit Started ===");
        int passCount = 0;
        int failCount = 0;

        // 1. HelloEvent
        string helloJson = "{\"event\":\"hello\",\"model\":\"tinygpt\",\"version\":\"0.1.0\",\"config\":{\"block_size\":16,\"d_model\":64,\"head_dim\":16,\"mlp_hidden\":256,\"n_head\":4,\"n_layer\":2,\"vocab_size\":65},\"prompt\":\"To be\",\"max_tokens\":3,\"temperature\":0.0,\"top_k\":null,\"seed\":42}";
        var helloEv = TraceEventParser.Parse(helloJson) as HelloEvent;
        if (helloEv != null && helloEv.EventType == TraceEventType.Hello && helloEv.Config.DModel == 64 && helloEv.Prompt == "To be")
        {
            passCount++;
            Debug.Log("[PASS] 1/10 HelloEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 1/10 HelloEvent failed."); }

        // 2. TokenizeEvent
        string tokenizeJson = "{\"event\":\"tokenize\",\"prompt\":\"To be\",\"count\":5,\"tokens\":[32,53,1,40,43],\"characters\":[\"T\",\"o\",\" \",\"b\",\"e\"]}";
        var tokEv = TraceEventParser.Parse(tokenizeJson) as TokenizeEvent;
        if (tokEv != null && tokEv.EventType == TraceEventType.Tokenize && tokEv.Tokens.Count == 5 && tokEv.Characters[0] == "T")
        {
            passCount++;
            Debug.Log("[PASS] 2/10 TokenizeEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 2/10 TokenizeEvent failed."); }

        // 3. EmbeddingsEvent
        string embJson = "{\"event\":\"embeddings\",\"step\":0,\"dim\":64,\"tokens\":[32],\"token_embeddings\":[[0.1]],\"pos_embeddings\":[[0.2]],\"embeddings\":[[0.3]]}";
        var embEv = TraceEventParser.Parse(embJson) as EmbeddingsEvent;
        if (embEv != null && embEv.EventType == TraceEventType.Embeddings && embEv.Dim == 64)
        {
            passCount++;
            Debug.Log("[PASS] 3/10 EmbeddingsEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 3/10 EmbeddingsEvent failed."); }

        // 4. QkvEvent
        string qkvJson = "{\"event\":\"qkv\",\"step\":0,\"layer\":0,\"head\":0,\"head_dim\":16,\"q\":[0.1,0.2],\"k\":[0.3,0.4],\"v\":[0.5,0.6]}";
        var qkvEv = TraceEventParser.Parse(qkvJson) as QkvEvent;
        if (qkvEv != null && qkvEv.EventType == TraceEventType.Qkv && qkvEv.Layer == 0 && qkvEv.Head == 0 && qkvEv.Q.Count == 2)
        {
            passCount++;
            Debug.Log("[PASS] 4/10 QkvEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 4/10 QkvEvent failed."); }

        // 5. AttnRowEvent
        string attnJson = "{\"event\":\"attn_row\",\"step\":0,\"layer\":0,\"head\":0,\"context_tokens\":[32],\"weights\":[1.0]}";
        var attnEv = TraceEventParser.Parse(attnJson) as AttnRowEvent;
        if (attnEv != null && attnEv.EventType == TraceEventType.AttnRow && attnEv.Weights.Count == 1 && Mathf.Approximately(attnEv.Weights[0], 1.0f))
        {
            passCount++;
            Debug.Log("[PASS] 5/10 AttnRowEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 5/10 AttnRowEvent failed."); }

        // 6. MlpHiddenEvent
        string mlpJson = "{\"event\":\"mlp_hidden\",\"step\":0,\"layer\":0,\"hidden_dim\":256,\"activations\":[0.1,0.2]}";
        var mlpEv = TraceEventParser.Parse(mlpJson) as MlpHiddenEvent;
        if (mlpEv != null && mlpEv.EventType == TraceEventType.MlpHidden && mlpEv.HiddenDim == 256 && mlpEv.Activations.Count == 2)
        {
            passCount++;
            Debug.Log("[PASS] 6/10 MlpHiddenEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 6/10 MlpHiddenEvent failed."); }

        // 7. ResidualEvent
        string resJson = "{\"event\":\"residual\",\"step\":0,\"layer\":0,\"dim\":64,\"residual\":[0.5,0.6]}";
        var resEv = TraceEventParser.Parse(resJson) as ResidualEvent;
        if (resEv != null && resEv.EventType == TraceEventType.Residual && resEv.Dim == 64 && resEv.Residual.Count == 2)
        {
            passCount++;
            Debug.Log("[PASS] 7/10 ResidualEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 7/10 ResidualEvent failed."); }

        // 8. LogitsEvent
        string logitsJson = "{\"event\":\"logits\",\"step\":0,\"vocab_size\":65,\"logits\":[1.0,2.0]}";
        var logitsEv = TraceEventParser.Parse(logitsJson) as LogitsEvent;
        if (logitsEv != null && logitsEv.EventType == TraceEventType.Logits && logitsEv.VocabSize == 65 && logitsEv.Logits.Count == 2)
        {
            passCount++;
            Debug.Log("[PASS] 8/10 LogitsEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 8/10 LogitsEvent failed."); }

        // 9. SampledEvent
        string sampledJson = "{\"event\":\"sampled\",\"step\":0,\"token_id\":1,\"character\":\" \",\"probability\":0.95,\"top_k\":[{\"id\":1,\"char\":\" \",\"prob\":0.95}]}";
        var sampledEv = TraceEventParser.Parse(sampledJson) as SampledEvent;
        if (sampledEv != null && sampledEv.EventType == TraceEventType.Sampled && sampledEv.TokenId == 1 && sampledEv.TopK.Count == 1)
        {
            passCount++;
            Debug.Log("[PASS] 9/10 SampledEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 9/10 SampledEvent failed."); }

        // 10. ContextShiftEvent
        string shiftJson = "{\"event\":\"context_shift\",\"step\":1,\"evicted_token\":32,\"evicted_char\":\"T\",\"context_tokens\":[53,1],\"context_chars\":\"o \",\"window_size\":16}";
        var shiftEv = TraceEventParser.Parse(shiftJson) as ContextShiftEvent;
        if (shiftEv != null && shiftEv.EventType == TraceEventType.ContextShift && shiftEv.EvictedToken == 32 && shiftEv.EvictedChar == "T")
        {
            passCount++;
            Debug.Log("[PASS] 10/10 ContextShiftEvent parsed accurately.");
        }
        else { failCount++; Debug.LogError("[FAIL] 10/10 ContextShiftEvent failed."); }

        // Fixture parsing check
        string fixturePath = Path.Combine(Application.streamingAssetsPath, "golden_trace.jsonl");
        if (File.Exists(fixturePath))
        {
            var lines = File.ReadAllLines(fixturePath);
            int parsedLines = 0;
            var counts = new Dictionary<TraceEventType, int>();
            foreach (var line in lines)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                var ev = TraceEventParser.Parse(line);
                if (ev != null && ev.EventType != TraceEventType.Unknown)
                {
                    parsedLines++;
                    counts[ev.EventType] = counts.GetValueOrDefault(ev.EventType) + 1;
                }
            }
            Debug.Log($"[FIXTURE CHECK] Successfully parsed {parsedLines}/{lines.Length} events from StreamingAssets/golden_trace.jsonl across {counts.Count} distinct types.");
        }

        Debug.Log($"=== TraceModels Audit Finished: {passCount}/10 PASS, {failCount} FAIL ===");
    }
}
#endif
