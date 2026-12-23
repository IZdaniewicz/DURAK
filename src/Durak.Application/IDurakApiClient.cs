namespace Durak.Application;

public interface IDurakApiClient
{
    bool SupportsExperiments { get; }

    Task<GameState> CreateGameAsync(CreateGameRequest request, CancellationToken cancellationToken);
    Task<GameState> GetGameStateAsync(string gameId, CancellationToken cancellationToken);
    Task<LegalActions> GetLegalActionsAsync(string gameId, CancellationToken cancellationToken);
    Task<GameState> ExecuteActionAsync(string gameId, ExecuteActionRequest request, CancellationToken cancellationToken);
    Task<AiAnalysis> GetAiAnalysisAsync(string gameId, CancellationToken cancellationToken);
    Task<IReadOnlyList<AiModel>> GetAvailableModelsAsync(CancellationToken cancellationToken);
    Task<GameHistory> GetGameHistoryAsync(string gameId, CancellationToken cancellationToken);
    IAsyncEnumerable<GameState> SubscribeToGameEventsAsync(string gameId, long afterVersion, CancellationToken cancellationToken);
}

public class DurakApiException(string message, Exception? inner = null) : Exception(message, inner);

public sealed class StateConflictException()
    : DurakApiException("Stan gry uległ zmianie. Odśwież stół.");
