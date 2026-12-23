using Durak.Application;
using Durak.Engine;
using static Durak.Application.ActionKind;
using static Durak.Application.Suit;

namespace Durak.Tests;

public sealed class BoutTests
{
    private static Card C(string rank, Suit suit) => new(rank + suit.Symbol(), rank, suit);

    [Fact]
    public void DefenseRequiresHigherSameSuitOrTrump()
    {
        var bout = new Bout(Player.You, 6);
        bout.Play(new(Attack, C("10", Clubs)), 5);
        var moves = bout.Choices([C("9", Clubs), C("J", Clubs), C("A", Spades), C("2", Hearts)], 5, Hearts, false);
        Assert.Equal(["J♣", "2♥"], moves.Where(m => m.Kind == Defend).Select(m => m.Card!.Id));

        var next = new Bout(Player.You, 6);
        next.Play(new(Attack, C("K", Hearts)), 5);
        var replies = next.Choices([C("A", Spades), C("A", Hearts), C("Q", Hearts)], 5, Hearts, true);
        Assert.Equal("A♥", Assert.Single(replies, m => m.Kind == Defend).Card!.Id);
    }

    [Fact]
    public void TransferCanReturnMoreThanOnceUntilFirstCover()
    {
        var bout = new Bout(Player.You, 6);
        bout.Play(new(Attack, C("8", Clubs)), 6);
        Card match = C("8", Spades);
        Assert.DoesNotContain(bout.Choices([match], 5, Hearts, false), m => m.Kind == Transfer);
        Assert.DoesNotContain(bout.Choices([match], 1, Hearts, true), m => m.Kind == Transfer);
        bout.Play(bout.Choices([match], 5, Hearts, true).Single(m => m.Kind == Transfer), 5);
        Assert.Equal(Player.You, bout.Actor);
        bout.Play(bout.Choices([C("8", Diamonds)], 5, Hearts, true).Single(m => m.Kind == Transfer), 5);
        Assert.Equal(Player.Opponent, bout.Actor);
        Assert.Equal(3, bout.Pairs.Count);

        var cover = bout.Choices([C("9", Spades)], 4, Hearts, true).Single(m => m.Kind == Defend);
        bout.Play(cover, 4);
        Assert.Equal("9♠", bout.Pairs[1].Defense!.Id);
        Assert.Equal(GamePhase.Defense, bout.Phase);
        Assert.DoesNotContain(bout.Choices([C("8", Hearts)], 4, Hearts, true), m => m.Kind == Transfer);
    }

    [Fact]
    public void ThrowInsCanMatchDefenseAndRespectDefenderCapacityAfterPickup()
    {
        var bout = new Bout(Player.You, 3);
        bout.Play(new(Attack, C("7", Clubs)), 3);
        bout.Play(new(Defend, C("J", Clubs), bout.Pairs[0]), 6);
        var extra = Assert.Single(bout.Choices([C("J", Diamonds), C("9", Hearts)], 2, Hearts, true),
            m => m.Kind == ThrowIn);
        bout.Play(extra, 2);
        bout.Play(new(Take), 6);
        Assert.Equal(GamePhase.Pickup, bout.Phase);
        bout.Play(bout.Choices([C("7", Spades)], 2, Hearts, true).First(), 2);
        Assert.Equal(GamePhase.Pickup, bout.Phase);
        Assert.Equal(Pass, Assert.Single(bout.Choices([C("J", Hearts)], 2, Hearts, true)).Kind);
    }

    [Fact]
    public void SixIsTheAbsoluteAttackLimit()
    {
        var bout = new Bout(Player.You, 12);
        bout.Play(new(Attack, C("9", Clubs)), 12);
        bout.Play(new(Defend, C("J", Clubs), bout.Pairs[0]), 8);
        bout.Play(new(ThrowIn, C("9", Spades)), 11);
        bout.Play(new(Take), 8);
        foreach (var card in new[] { C("9", Diamonds), C("9", Hearts), C("J", Spades), C("J", Hearts) })
            bout.Play(new(ThrowIn, card), 11);

        Assert.Equal(Pass, Assert.Single(bout.Choices([C("J", Diamonds)], 11, Hearts, true)).Kind);
    }
}
