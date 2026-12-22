using System.Text.Json.Serialization;
using Durak.Application;

namespace Durak.Infrastructure;

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true)]
[JsonSerializable(typeof(CreateGameRequest))]
[JsonSerializable(typeof(ExecuteActionRequest))]
[JsonSerializable(typeof(GameState))]
[JsonSerializable(typeof(LegalActions))]
[JsonSerializable(typeof(AiAnalysis))]
[JsonSerializable(typeof(AiModel[]))]
[JsonSerializable(typeof(GameHistory))]
[JsonSerializable(typeof(ClientSettings))]
public partial class ApiJson : JsonSerializerContext;
