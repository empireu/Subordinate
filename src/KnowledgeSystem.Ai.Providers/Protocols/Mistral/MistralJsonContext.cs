using System.Text.Json.Serialization;

namespace KnowledgeSystem.Ai.Providers.Protocols.Mistral;

[JsonSerializable(typeof(MistralChatRequest))]
[JsonSerializable(typeof(MistralCompletionChunk))]
internal sealed partial class MistralJsonContext : JsonSerializerContext;
