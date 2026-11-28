namespace TransformerXR;

using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

public enum TraceEventType
{
    Hello,
    Tokenize,
    Embeddings,
    Qkv,
    AttnRow,
    MlpHidden,
    Residual,
    Logits,
    Sampled,
    ContextShift,
    Stopped,
    Error,
    Unknown
}

public abstract class TraceEvent
{
    [JsonProperty("event")]
    public string EventName { get; set; }

    [JsonProperty("type")]
    public string MessageType { get; set; }

    [JsonIgnore]
    public abstract TraceEventType EventType { get; }
}

public sealed class ModelConfig
{
    [JsonProperty("block_size")] public int BlockSize { get; set; }
    [JsonProperty("d_model")] public int DModel { get; set; }
    [JsonProperty("head_dim")] public int HeadDim { get; set; }
    [JsonProperty("mlp_hidden")] public int MlpHidden { get; set; }
    [JsonProperty("n_head")] public int NHead { get; set; }
    [JsonProperty("n_layer")] public int NLayer { get; set; }
    [JsonProperty("vocab_size")] public int VocabSize { get; set; }
}

public sealed class HelloEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Hello;
    [JsonProperty("model")] public string Model { get; set; }
    [JsonProperty("version")] public string Version { get; set; }
    [JsonProperty("config")] public ModelConfig Config { get; set; }
    [JsonProperty("prompt")] public string Prompt { get; set; }
    [JsonProperty("max_tokens")] public int MaxTokens { get; set; }
    [JsonProperty("temperature")] public float Temperature { get; set; }
    [JsonProperty("top_k")] public int? TopK { get; set; }
    [JsonProperty("seed")] public int Seed { get; set; }
}

public sealed class TokenizeEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Tokenize;
    [JsonProperty("prompt")] public string Prompt { get; set; }
    [JsonProperty("count")] public int Count { get; set; }
    [JsonProperty("tokens")] public List<int> Tokens { get; set; } = new();
    [JsonProperty("characters")] public List<string> Characters { get; set; } = new();
}

public sealed class EmbeddingsEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Embeddings;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("dim")] public int Dim { get; set; }
    [JsonProperty("tokens")] public List<int> Tokens { get; set; } = new();
    [JsonProperty("token_embeddings")] public List<List<float>> TokenEmbeddings { get; set; } = new();
    [JsonProperty("pos_embeddings")] public List<List<float>> PosEmbeddings { get; set; } = new();
    [JsonProperty("embeddings")] public List<List<float>> Embeddings { get; set; } = new();
}

public sealed class QkvEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Qkv;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("layer")] public int Layer { get; set; }
    [JsonProperty("head")] public int Head { get; set; }
    [JsonProperty("head_dim")] public int HeadDim { get; set; }
    [JsonProperty("q")] public List<float> Q { get; set; } = new();
    [JsonProperty("k")] public List<float> K { get; set; } = new();
    [JsonProperty("v")] public List<float> V { get; set; } = new();
}

public sealed class AttnRowEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.AttnRow;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("layer")] public int Layer { get; set; }
    [JsonProperty("head")] public int Head { get; set; }
    [JsonProperty("context_tokens")] public List<int> ContextTokens { get; set; } = new();
    [JsonProperty("weights")] public List<float> Weights { get; set; } = new();
}

public sealed class MlpHiddenEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.MlpHidden;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("layer")] public int Layer { get; set; }
    [JsonProperty("hidden_dim")] public int HiddenDim { get; set; }
    [JsonProperty("activations")] public List<float> Activations { get; set; } = new();
}

public sealed class ResidualEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Residual;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("layer")] public int Layer { get; set; }
    [JsonProperty("dim")] public int Dim { get; set; }
    [JsonProperty("residual")] public List<float> Residual { get; set; } = new();
}

public sealed class LogitsEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Logits;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("vocab_size")] public int VocabSize { get; set; }
    [JsonProperty("logits")] public List<float> Logits { get; set; } = new();
}

public sealed class TopKCandidate
{
    [JsonProperty("id")] public int Id { get; set; }
    [JsonProperty("char")] public string Char { get; set; }
    [JsonProperty("prob")] public float Prob { get; set; }
}

public sealed class SampledEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Sampled;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("token_id")] public int TokenId { get; set; }
    [JsonProperty("character")] public string Character { get; set; }
    [JsonProperty("probability")] public float Probability { get; set; }
    [JsonProperty("top_k")] public List<TopKCandidate> TopK { get; set; } = new();
}

public sealed class ContextShiftEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.ContextShift;
    [JsonProperty("step")] public int Step { get; set; }
    [JsonProperty("evicted_token")] public int EvictedToken { get; set; }
    [JsonProperty("evicted_char")] public string EvictedChar { get; set; }
    [JsonProperty("context_tokens")] public List<int> ContextTokens { get; set; } = new();
    [JsonProperty("context_chars")] public string ContextChars { get; set; }
    [JsonProperty("window_size")] public int WindowSize { get; set; }
}

public sealed class ErrorEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Error;
    [JsonProperty("code")] public string Code { get; set; }
    [JsonProperty("message")] public string Message { get; set; }
}

public sealed class StoppedEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Stopped;
}

public sealed class UnknownEvent : TraceEvent
{
    [JsonIgnore] public override TraceEventType EventType => TraceEventType.Unknown;
    [JsonProperty("raw_json")] public string RawJson { get; set; }
}

public static class TraceEventParser
{
    public static TraceEvent Parse(string jsonLine)
    {
        if (string.IsNullOrWhiteSpace(jsonLine))
            return null;

        var token = JToken.Parse(jsonLine);
        if (token is not JObject obj)
            return null;

        if (obj.TryGetValue("event", out var evToken))
        {
            var eventName = evToken.Value<string>();
            return eventName switch
            {
                "hello" => obj.ToObject<HelloEvent>(),
                "tokenize" => obj.ToObject<TokenizeEvent>(),
                "embeddings" => obj.ToObject<EmbeddingsEvent>(),
                "qkv" => obj.ToObject<QkvEvent>(),
                "attn_row" => obj.ToObject<AttnRowEvent>(),
                "mlp_hidden" => obj.ToObject<MlpHiddenEvent>(),
                "residual" => obj.ToObject<ResidualEvent>(),
                "logits" => obj.ToObject<LogitsEvent>(),
                "sampled" => obj.ToObject<SampledEvent>(),
                "context_shift" => obj.ToObject<ContextShiftEvent>(),
                _ => new UnknownEvent { RawJson = jsonLine, EventName = eventName }
            };
        }

        if (obj.TryGetValue("type", out var typeToken))
        {
            var msgType = typeToken.Value<string>();
            return msgType switch
            {
                "error" => obj.ToObject<ErrorEvent>(),
                "stopped" => obj.ToObject<StoppedEvent>(),
                _ => new UnknownEvent { RawJson = jsonLine, MessageType = msgType }
            };
        }

        return new UnknownEvent { RawJson = jsonLine };
    }
}
