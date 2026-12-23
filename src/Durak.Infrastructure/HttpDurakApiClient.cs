using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Durak.Application;

namespace Durak.Infrastructure;

public sealed class HttpDurakApiClient(HttpClient http) : IDurakApiClient
{
    public bool SupportsExperiments => true;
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
                throw new DurakApiException($"Serwer gry zwrócił kod HTTP {(int)response.StatusCode}.");

            T result = await response.Content.ReadFromJsonAsync(type, cancellationToken)
                ?? throw new DurakApiException("Serwer zwrócił pustą odpowiedź.");
            ResponseValidation.Validate(result);
            return result;
        }
        catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            throw new DurakApiException("Serwer nie odpowiedział na czas.", ex);
        }
        catch (HttpRequestException ex)
        {
            throw new DurakApiException("Brak połączenia z serwerem gry.", ex);
        }
        catch (JsonException ex)
        {
            throw new DurakApiException("Odpowiedź serwera jest niezgodna z formatem gry.", ex);
        }
    }
}
