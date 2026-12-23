using Durak.Application;

namespace Durak.Engine;

internal static class Deck
{
    private static readonly string[] Ranks = ["2", "3", "4", "5", "6", "7", "8", "9", "10", "J", "Q", "K", "A"];

    public static Card[] Shuffle(int size, Random random)
    {
        if (size is not (26 or 52))
            throw new DurakApiException("Nieobsługiwana wielkość talii.");

        List<Card> cards = new(size);
        Suit[] suits = Enum.GetValues<Suit>();
        int start = size == 52 ? 0 : Array.IndexOf(Ranks, "9");
        foreach (Suit suit in suits)
            foreach (string rank in Ranks.AsSpan(start))
                cards.Add(Create(rank, suit));

        if (size == 26)
        {
            random.Shuffle(suits);
            cards.Add(Create("8", suits[0]));
            cards.Add(Create("8", suits[1]));
        }

        Card[] deck = cards.ToArray();
        random.Shuffle(deck);
        return deck;
    }

    private static Card Create(string rank, Suit suit) => new($"{rank}-{suit}", rank, suit);
}
