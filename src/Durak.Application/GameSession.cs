namespace Durak.Application;

/// <summary>One table per UI scope. The session never applies moves speculatively.</summary>
public sealed class GameSession(IDurakApiClient api)
{
    private int _busy;
    public bool IsBusy => Volatile.Read(ref _busy) != 0;
    public GameState? State { get; private set; }
    public bool RequiresRefresh { get; private set; }
    public event Action? Changed;

    public Task StartAsync(CreateGameRequest request, CancellationToken cancellationToken) =>
        RunExclusiveAsync(async () =>
        {
            State = await api.CreateGameAsync(request, cancellationToken);
            RequiresRefresh = false;
        });

    public Task SubmitAsync(GameState displayed, string actionId, CancellationToken cancellationToken) =>
        RunExclusiveAsync(async () =>
        {
            // A queued click can arrive after the previous submission has already completed.
            if (RequiresRefresh || !ReferenceEquals(displayed, State) ||
                !displayed.LegalActions.Any(action => action.Id == actionId))
                return;

            // Even a timeout can mean the server accepted the move. Never replay a POST.
            RequiresRefresh = true;
            var request = new ExecuteActionRequest(actionId, displayed.Version);
            GameState next = await api.ExecuteActionAsync(displayed.GameId, request, cancellationToken);
            if (!TryAdvance(next))
                throw new StateConflictException();

            RequiresRefresh = false;
        });

    public Task RefreshAsync(CancellationToken cancellationToken) =>
        RunExclusiveAsync(async () =>
        {
            if (State is not { } current)
                return;

            GameState snapshot = await api.GetGameStateAsync(current.GameId, cancellationToken);
            if (snapshot.GameId != current.GameId || snapshot.Version < current.Version)
                throw new StateConflictException();

            TryAdvance(snapshot);
            RequiresRefresh = false;
        });

    public async Task WatchOpponentAsync(CancellationToken cancellationToken)
    {
        if (State is not { CurrentPlayer: Player.Opponent, Result: null } initial)
            return;

        await foreach (GameState update in api.SubscribeToGameEventsAsync(
            initial.GameId, initial.Version, cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (State?.GameId != initial.GameId || State.CurrentPlayer != Player.Opponent)
                return;

            if (!TryAdvance(update))
                continue;

            Changed?.Invoke();
            if (update.CurrentPlayer != Player.Opponent || update.Result is not null)
                return;
        }

        throw new DurakApiException("Updates stopped. Refresh to reconnect.");
    }

    private bool TryAdvance(GameState next)
    {
        if (State is null || State.GameId != next.GameId || next.Version <= State.Version)
            return false;

        State = next;
        return true;
    }

    private async Task RunExclusiveAsync(Func<Task> operation)
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            return;

        try
        {
            Changed?.Invoke();
            await operation();
        }
        finally
        {
            Volatile.Write(ref _busy, 0);
            Changed?.Invoke();
        }
    }
}
