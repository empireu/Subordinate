using System.Text.Json.Serialization;
using Subordinate.Core.Configuration;

namespace Subordinate.Core.Json;

[JsonSerializable(typeof(SubordinateConfig))]
internal sealed partial class ConfigJsonContext : JsonSerializerContext;
