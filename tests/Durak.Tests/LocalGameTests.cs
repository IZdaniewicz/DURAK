using Durak.Application;
using Durak.Engine;

namespace Durak.Tests;

public sealed class LocalGameTests
{
    [Theory]
    [InlineData(26, true)]
    [InlineData(26, false)]
    [InlineData(52, true)]
    [InlineData(52, false)]
    public void SeededGamesKeepEveryCardAndFinish(int size, bool transfers)
    {
        for (int seed = 0; seed < 100; seed++)
        {
            Card[] deck = Deck.Shuffle(size, new Random(seed));
            var game = new LocalGame(new(GameMode.Play, "local", size, transfers), new Random(seed));
            var decisions = new Random(seed);
            GameState state = game.Snapshot();
            Assert.Equal(size - 12, state.DeckCount);
            Assert.Equal(6, state.Hand.Count);
            Assert.Equal(6, state.OpponentCardCount);
            Assert.Equal(deck[^1], state.VisibleTrump);
            Assert.Equal(deck[^1].Suit, state.TrumpSuit);
            Assert.Equal(size, deck.Distinct().Count());
            Assert.Equal(size == 52 ? 4 : 2, deck.Count(c => c.Rank == "8"));

            while (state.Result is null)
            {
                Assert.InRange(state.Version, 1, 2000);
                Assert.InRange(state.Table.Count, 0, 6);
                if (state.CurrentPlayer == Player.Opponent)
                {
                    Assert.Empty(state.LegalActions);
                    game.PlayOpponent();
                }
                else
                {
                    Assert.NotEmpty(state.LegalActions);
                    if (!transfers)
                        Assert.DoesNotContain(state.LegalActions, a => a.Kind == ActionKind.Transfer);
                    LegalAction move = state.LegalActions[decisions.Next(state.LegalActions.Count)];
                    game.Play(new(move.Id, state.Version));
                }

                GameState next = game.Snapshot();
                Assert.Equal(state.Version + 1, next.Version);
                Assert.InRange(next.DeckCount, 0, state.DeckCount);
                Assert.Equal(next.DeckCount == 0 ? null : deck[^1], next.VisibleTrump);
                Assert.Equal(deck[^1].Suit, next.TrumpSuit);
                var all = game.CardsOutsideTable.ToHashSet();
                foreach (TablePair pair in next.Table)
                {
                    Assert.True(all.Add(pair.Attack));
                    if (pair.Defense is { } cover)
                        Assert.True(all.Add(cover));
                }
                Assert.True(all.SetEquals(deck));
                Assert.Equal(size, game.CardsOutsideTable.Count() + next.Table.Sum(p => p.Defense == null ? 1 : 2));
                state = next;
            }

            Assert.Null(state.CurrentPlayer);
            Assert.Empty(state.Table);
            Assert.Empty(state.LegalActions);
            Assert.Equal(0, state.DeckCount);
            Assert.Equal(GamePhase.Finished, state.Phase);
            Assert.True(state.Hand.Count == 0 || state.OpponentCardCount == 0);
            Assert.Equal(state.Hand.Count == state.OpponentCardCount ? GameResult.Draw :
                state.Hand.Count == 0 ? GameResult.Win : GameResult.Loss, state.Result);
        }
    }

    [Fact]
    public void ReplayedActionIsRejectedEvenWhenItIsStillYourTurn()
    {
        var game = new LocalGame(new(GameMode.Play, "local"), new Random(41));
        while (game.CurrentPlayer == Player.Opponent)
            game.PlayOpponent();

        GameState state = game.Snapshot();
        var request = new ExecuteActionRequest(state.LegalActions.First().Id, state.Version);
        game.Play(request);
        Assert.Throws<StateConflictException>(() => game.Play(request));
        Assert.Equal(state.Version + 1, game.Version);
    }
}
