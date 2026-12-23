using Durak.Application;

namespace Durak.Engine;

// The offline opponent sees only its own choices. No model or hidden player cards are needed.
internal static class TableOpponent
{
    public static Move Choose(IReadOnlyList<Move> moves, Suit trump)
    {
        Move? cheapest = moves.Where(move => move.Card is not null)
            .OrderBy(move => move.Card!.Suit == trump)
            .ThenBy(move => CardOrder.Value(move.Card!.Rank))
            .FirstOrDefault();

        if (cheapest is null)
            return moves.Single();

        if (cheapest.Kind == ActionKind.ThrowIn && cheapest.Card!.Suit == trump)
            return moves.First(move => move.Kind == ActionKind.Pass);

        return cheapest;
    }
}
