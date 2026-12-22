using Durak.Application;

namespace Durak.Infrastructure;

/// <summary>A scripted mid-game and endgame preview. Each instance owns a single demo table.</summary>
public sealed class MockDurakApiClient : IDurakApiClient
{
    private static readonly AiModel[] Models =
    [
        new("atlas-42", "Atlas", "Demo checkpoint 042"),
        new("nova-18", "Nova", "Demo checkpoint 018")
    ];

    private readonly List<HistoryEntry> _entries = [];
    private GameState? _state;
    private GameState? _queued;
    private long _readyAt;

    public Task<IReadOnlyList<AiModel>> GetAvailableModelsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<AiModel>>(Models);
    }

    public Task<GameState> CreateGameAsync(CreateGameRequest request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!Models.Any(model => model.Id == request.ModelId))
            throw new DurakApiException("Unknown checkpoint.");

        _queued = null;
        _entries.Clear();
        _state = DemoPositions.Opening(request);
        _entries.Add(new(1, null, "Mid-game preview · defend the ten of diamonds"));
        return Task.FromResult(_state);
    }

    public Task<GameState> GetGameStateAsync(string gameId, CancellationToken cancellationToken)
    {
        GameState current = Current(gameId, cancellationToken);
        if (_queued is null || Environment.TickCount64 < _readyAt)
            return Task.FromResult(current);

        _state = _queued;
        _queued = null;
        _entries.Add(new(_state.Version, Player.Opponent, _state.Version switch
        {
            3 => "Preview advanced to the endgame",
            5 => "Covered the attack",
            _ => "Opened a new attack"
        }));
        return Task.FromResult(_state);
    }

    public Task<LegalActions> GetLegalActionsAsync(string gameId, CancellationToken cancellationToken)
    {
        GameState state = Current(gameId, cancellationToken);
        return Task.FromResult(new LegalActions(gameId, state.Version, state.LegalActions));
    }

    public Task<GameState> ExecuteActionAsync(string gameId, ExecuteActionRequest request, CancellationToken cancellationToken)
    {
        GameState state = Current(gameId, cancellationToken);
        if (state.Version != request.ExpectedVersion)
            throw new StateConflictException();

        LegalAction action = state.LegalActions.FirstOrDefault(a => a.Id == request.ActionId)
            ?? throw new DurakApiException("Unknown demo action.");
        (_state, _queued) = DemoPositions.Next(state, action);
        _readyAt = Environment.TickCount64 + 1100;
        _entries.Add(new(_state.Version, Player.You, action.Label));
        return Task.FromResult(_state);
    }

    public Task<AiAnalysis> GetAiAnalysisAsync(string gameId, CancellationToken cancellationToken)
    {
        GameState state = Current(gameId, cancellationToken);
        return Task.FromResult(DemoPositions.Analysis(state));
    }

    public Task<GameHistory> GetGameHistoryAsync(string gameId, CancellationToken cancellationToken)
    {
        GameState state = Current(gameId, cancellationToken);
        return Task.FromResult(new GameHistory(gameId, state.Version, _entries.ToArray()));
    }

    public IAsyncEnumerable<GameState> SubscribeToGameEventsAsync(string gameId, long afterVersion, CancellationToken cancellationToken) =>
        StatePolling.Subscribe(this, gameId, afterVersion, cancellationToken);

    private GameState Current(string gameId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return _state?.GameId == gameId ? _state : throw new DurakApiException("Demo game not found.");
    }
}
