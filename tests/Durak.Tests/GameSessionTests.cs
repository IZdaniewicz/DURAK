using System.Net;
using System.Net.Http.Json;
using Durak.Application;
using Durak.Infrastructure;
using static Durak.Tests.TestTransport;

namespace Durak.Tests;

public sealed class GameSessionTests : IDisposable
{
    private readonly TestTransport _transport = new();
    private readonly HttpClient _http;
    private readonly GameSession _session;

    public GameSessionTests()
    {
        _http = _transport.CreateClient();
        _session = new GameSession(new HttpDurakApiClient(_http));
    }

    public void Dispose() => _http.Dispose();

    private async Task<GameState> StartAsync(GameState? initial = null)
    {
        _transport.Respond(initial ?? Snapshot);
        await _session.StartAsync(new(GameMode.Play, "v1"), default);
        return _session.State!;
    }

    [Fact]
    public async Task ConcurrentAndQueuedClicksProduceOnePost()
    {
        GameState displayed = await StartAsync();
        var completion = new TaskCompletionSource<HttpResponseMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _transport.Respond(token => completion.Task.WaitAsync(token));
        List<bool> notifications = [];
        _session.Changed += () => notifications.Add(_session.IsBusy);

        Task first = _session.SubmitAsync(displayed, "pick", default);
        Assert.True(_session.IsBusy);
        await _session.SubmitAsync(displayed, "pick", default);
        completion.SetResult(new HttpResponseMessage
        {
            Content = JsonContent.Create(Snapshot with { Version = 9 }, ApiJson.Default.GameState)
        });
        await first;
        Assert.Equal([true, false], notifications);
        await _session.SubmitAsync(displayed, "pick", default);
        Assert.Equal(2, _transport.Requests.Count);
        Assert.Equal(9, _session.State!.Version);
        Assert.False(_session.RequiresRefresh);
    }

    [Fact]
    public async Task UnknownIdentifierNeverReachesServer()
    {
        GameState state = await StartAsync();
        await _session.SubmitAsync(state, "invented-id", default);
        Assert.Single(_transport.Requests);
        Assert.Same(state, _session.State);
    }

    [Theory]
    [InlineData("demo", 7)]
    [InlineData("demo", 8)]
    [InlineData("other", 99)]
    public async Task WrongGameOrOldReplyCannotReplaceDisplayedPosition(string gameId, long version)
    {
        GameState state = await StartAsync();
        _transport.Respond(state with { GameId = gameId, Version = version });
        await Assert.ThrowsAsync<StateConflictException>(() => _session.SubmitAsync(state, "pick", default));
        Assert.Same(state, _session.State);
        Assert.True(_session.RequiresRefresh);
        Assert.False(_session.IsBusy);
    }

    [Fact]
    public async Task ConflictLocksMovesUntilSuccessfulResync()
    {
        GameState state = await StartAsync();
        _transport.Respond(new HttpResponseMessage(HttpStatusCode.Conflict));
        await Assert.ThrowsAsync<StateConflictException>(() => _session.SubmitAsync(state, "pick", default));
        await _session.SubmitAsync(state, "pick", default);
        Assert.Equal(2, _transport.Requests.Count);
        _transport.Respond(state with { Version = 1 });
        await Assert.ThrowsAsync<StateConflictException>(() => _session.RefreshAsync(default));
        Assert.True(_session.RequiresRefresh);
        _transport.Respond(state with { Version = 12 });
        await _session.RefreshAsync(default);
        Assert.False(_session.RequiresRefresh);
        Assert.Equal(12, _session.State!.Version);
    }

    [Fact]
    public async Task CancelledPostRequiresReadbackEvenIfVersionIsUnchanged()
    {
        GameState state = await StartAsync();
        using var cancellation = new CancellationTokenSource();
        _transport.Respond(async token =>
        {
            await Task.Delay(Timeout.Infinite, token);
            return new HttpResponseMessage();
        });
        Task submit = _session.SubmitAsync(state, "pick", cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => submit);
        Assert.False(_session.IsBusy);
        Assert.True(_session.RequiresRefresh);
        _transport.Respond(state);
        await _session.RefreshAsync(default);
        Assert.False(_session.RequiresRefresh);
        Assert.Same(state, _session.State);
    }

    [Fact]
    public async Task PollingSkipsStaleSnapshotAndStopsWhenTurnReturns()
    {
        GameState thinking = Snapshot with { CurrentPlayer = Player.Opponent, LegalActions = [] };
        await StartAsync(thinking);
        _transport.Respond(thinking with { Version = 7 });
        _transport.Respond(Snapshot with { Version = 9 });
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(8));
        await _session.WatchOpponentAsync(timeout.Token);
        Assert.Equal(9, _session.State!.Version);
        Assert.Equal(Player.You, _session.State.CurrentPlayer);
        Assert.Equal(3, _transport.Requests.Count);
    }

    [Fact]
    public async Task CancellingSubscriptionDoesNotChangeThePosition()
    {
        GameState state = await StartAsync(Snapshot with { CurrentPlayer = Player.Opponent, LegalActions = [] });
        using var cancellation = new CancellationTokenSource();
        Task watching = _session.WatchOpponentAsync(cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => watching);
        Assert.Same(state, _session.State);
    }
}
