using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Durak.Application;

namespace Durak.Infrastructure;

public sealed class HttpDurakApiClient(HttpClient http) : IDurakApiClient
{
    private static ApiJson Json => ApiJson.Default;

    public Task<GameState> CreateGameAsync(CreateGameRequest request, CancellationToken cancellationToken) =>
        SendAsync("api/games", Json.GameState, cancellationToken, JsonContent.Create(request, Json.CreateGameRequest));

    public Task<GameState> GetGameStateAsync(string gameId, CancellationToken cancellationToken) =>
        SendAsync(GamePath(gameId), Json.GameState, cancellationToken);

    public Task<LegalActions> GetLegalActionsAsync(string gameId, CancellationToken cancellationToken) =>
        SendAsync($"{GamePath(gameId)}/actions", Json.LegalActions, cancellationToken);

    public Task<GameState> ExecuteActionAsync(string gameId, ExecuteActionRequest request, CancellationToken cancellationToken) =>
        SendAsync($"{GamePath(gameId)}/actions", Json.GameState, cancellationToken,
            JsonContent.Create(request, Json.ExecuteActionRequest));

    public Task<AiAnalysis> GetAiAnalysisAsync(string gameId, CancellationToken cancellationToken) =>
        SendAsync($"{GamePath(gameId)}/analysis", Json.AiAnalysis, cancellationToken);

    public async Task<IReadOnlyList<AiModel>> GetAvailableModelsAsync(CancellationToken cancellationToken) =>
        await SendAsync("api/models", Json.AiModelArray, cancellationToken);

    public Task<GameHistory> GetGameHistoryAsync(string gameId, CancellationToken cancellationToken) =>
        SendAsync($"{GamePath(gameId)}/history", Json.GameHistory, cancellationToken);

    public IAsyncEnumerable<GameState> SubscribeToGameEventsAsync(string gameId, long afterVersion, CancellationToken cancellationToken) =>
        StatePolling.Subscribe(this, gameId, afterVersion, cancellationToken);

    private static string GamePath(string gameId) => $"api/games/{Uri.EscapeDataString(gameId)}";

    private async Task<T> SendAsync<T>(string path, JsonTypeInfo<T> type, CancellationToken cancellationToken,
        HttpContent? body = null) where T : class
    {
        using var request = new HttpRequestMessage(body is null ? HttpMethod.Get : HttpMethod.Post, path)
        {
            Content = body
        };

        try
        {
            using HttpResponseMessage response = await http.SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Conflict)
                throw new StateConflictException();
            if (!response.IsSuccessStatusCode)
                throw new DurakApiException($"The game server returned HTTP {(int)response.StatusCode}.");

            T result = await response.Content.ReadFromJsonAsync(type, cancellationToken)
                ?? throw new DurakApiException("The server returned an empty response.");
            ResponseValidation.Validate(result);
            return result;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DurakApiException("The server timed out. Check your connection.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DurakApiException("Cannot reach the game server. Check your connection and server address.", ex);
        }
        catch (JsonException ex)
        {
            throw new DurakApiException("The server response did not match the game contract.", ex);
        }
    }
}
