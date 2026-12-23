using System.Text.Json.Serialization;
using Subordinate.Core.Sessions;

namespace Subordinate.Core.Json;

[JsonSerializable(typeof(SessionRecord))]
[JsonSerializable(typeof(StopRequest))]
internal sealed partial class SessionJsonContext : JsonSerializerContext;
