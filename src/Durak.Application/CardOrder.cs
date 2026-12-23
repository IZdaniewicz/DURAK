namespace Durak.Application;

public static class CardOrder
{
    public static int Value(string rank) => rank switch
    {
        "J" => 11,
        "Q" => 12,
        "K" => 13,
        "A" => 14,
        _ => int.TryParse(rank, out int number) ? number : 0
    };

    public static IEnumerable<Card> BySuit(IEnumerable<Card> cards, Suit trump) =>
        cards.OrderBy(card => card.Suit == trump)
             .ThenBy(card => card.Suit)
             .ThenBy(card => Value(card.Rank));

    public static string Symbol(this Suit suit) => suit switch
    {
        Suit.Clubs => "♣", Suit.Diamonds => "♦", Suit.Hearts => "♥", Suit.Spades => "♠",
        _ => throw new ArgumentOutOfRangeException(nameof(suit))
    };

    public static string ShortName(this Card card) => card.Rank + card.Suit.Symbol();
}
