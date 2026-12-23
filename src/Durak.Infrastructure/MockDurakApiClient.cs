using System.Runtime.CompilerServices;
using Durak.Application;
using Durak.Engine;

namespace Durak.Infrastructure;

/// <summary>Offline implementation of the server API, backed by an actual game per scope.</summary>
public sealed class MockDurakApiClient(TimeSpan? opponentDelay = null) : IDurakApiClient
{
    private static readonly AiModel LocalOpponent = new("local", "Atlas", "Lokalny");
    private readonly TimeSpan _moveDelay = opponentDelay ?? TimeSpan.FromMilliseconds(470);
    public bool SupportsExperiments => false;
    private LocalGame? _game;

    public Task<IReadOnlyList<AiModel>> GetAvailableModelsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AiModel>>([LocalOpponent]);
    }

    public Task<GameState> CreateGameAsync(CreateGameRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (request.ModelId != LocalOpponent.Id || request.Mode != GameMode.Play)
            throw new DurakApiException("Niedostępny tryb gry lokalnej.");

        _game = new LocalGame(request, Random.Shared);
        return Task.FromResult(_game.Snapshot());
    }

    public Task<GameState> GetGameStateAsync(string gameId, CancellationToken cancellationToken) =>
        Task.FromResult(Current(gameId, cancellationToken).Snapshot());

    public Task<LegalActions> GetLegalActionsAsync(string gameId, CancellationToken cancellationToken)
    {
        GameState state = Current(gameId, cancellationToken).Snapshot();
        return Task.FromResult(new LegalActions(gameId, state.Version, state.LegalActions));
    }

    public Task<GameState> ExecuteActionAsync(string gameId, ExecuteActionRequest request, CancellationToken cancellationToken)
    {
        LocalGame game = Current(gameId, cancellationToken);
        game.Play(request);
        return Task.FromResult(game.Snapshot());
    }

    public Task<AiAnalysis> GetAiAnalysisAsync(string gameId, CancellationToken cancellationToken)
    {
        LocalGame game = Current(gameId, cancellationToken);
        return Task.FromResult(new AiAnalysis(gameId, game.Version, null, [], []));
    }

    public Task<GameHistory> GetGameHistoryAsync(string gameId, CancellationToken cancellationToken) =>
        Task.FromResult(Current(gameId, cancellationToken).History);

    public async IAsyncEnumerable<GameState> SubscribeToGameEventsAsync(
        string gameId, long afterVersion, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        LocalGame game = Current(gameId, cancellationToken);
        if (game.Version > afterVersion)
            yield return game.Snapshot();

        while (game.CurrentPlayer == Player.Opponent)
        {
            long expected = game.Version;
            await Task.Delay(_moveDelay, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (_game != game || game.Version != expected)
                yield break;

            game.PlayOpponent();
            yield return game.Snapshot();
        }
    }

    private LocalGame Current(string gameId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _game?.Id == gameId ? _game : throw new DurakApiException("Partia nie jest już aktywna.");
    }
}
