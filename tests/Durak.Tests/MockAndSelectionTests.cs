using Durak.Application;
using Durak.Infrastructure;
using Durak.UI.State;

namespace Durak.Tests;

public sealed class MockAndSelectionTests
{
    [Fact]
    public void HandOrderIsSuitThenNumericRankWithTrumpsLast()
    {
        Card[] cards = [
            new("a", "10", Suit.Clubs), new("b", "8", Suit.Hearts), new("c", "J", Suit.Diamonds),
            new("d", "2", Suit.Clubs), new("e", "A", Suit.Diamonds), new("f", "K", Suit.Diamonds),
            new("g", "3", Suit.Spades), new("h", "9", Suit.Diamonds)
        ];
        Assert.Equal(["h", "c", "f", "e", "b", "g", "d", "a"],
            CardOrder.BySuit(cards, Suit.Clubs).Select(c => c.Id));
    }

    [Fact]
    public void SameCardCanCoverOrTransferDependingOnDropLocation()
    {
        GameState state = TestTransport.Snapshot with
        {
            LegalActions = [
                new("cover", ActionKind.Defend, "Cover", "c", "pair"),
                new("shift", ActionKind.Transfer, "Transfer", "c", null),
                new("take", ActionKind.Take, "Take", null, null)
            ]
        };
        Assert.Equal("cover", HandSelection.Resolve(state, "c", "pair")!.Id);
        Assert.Equal("shift", HandSelection.Resolve(state, "c", null)!.Id);
        Assert.Null(HandSelection.Resolve(state, "other", "pair"));
    }

    [Fact]
    public void AmbiguousDropAndWrongPairAreRejected()
    {
        GameState state = TestTransport.Snapshot;
        var first = state.LegalActions[0] with { TargetPairId = "left" };
        var second = first with { Id = "alternative" };
        state = state with { LegalActions = [first, second] };
        Assert.Null(HandSelection.Resolve(state, "c", "left"));
        Assert.Null(HandSelection.Resolve(state, "c", "right"));
    }

    [Fact]
    public async Task OfflineAdapterCanFinishAWholeGameWithoutPollingOrAServer()
    {
        var api = new MockDurakApiClient(TimeSpan.Zero);
        var session = new GameSession(api);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        AiModel model = Assert.Single(await api.GetAvailableModelsAsync(default));
        await session.StartAsync(new(GameMode.Play, model.Id, 26, true), default);
        string gameId = session.State!.GameId;
        while (session.State!.Result is null)
        {
            GameState state = session.State;
            if (state.CurrentPlayer == Player.Opponent)
            {
                Assert.Empty(state.LegalActions);
                await session.WatchOpponentAsync(timeout.Token);
                continue;
            }

            LegalActions legal = await api.GetLegalActionsAsync(gameId, timeout.Token);
            Assert.Equal(state.Version, legal.Version);
            await session.SubmitAsync(state, legal.Actions[0].Id, timeout.Token);
            Assert.True(session.State.Version > state.Version);
        }
        Assert.Equal(GamePhase.Finished, session.State.Phase);
        Assert.Empty(session.State.LegalActions);
        GameHistory history = await api.GetGameHistoryAsync(gameId, default);
        Assert.Equal(session.State.Version, history.Entries.Last().Version);
    }
}
