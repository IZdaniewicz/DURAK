using Durak.Application;

namespace Durak.Engine;

/// <summary>One exchange from the first attack through pickup or discard.</summary>
internal sealed class Bout(Player leader, int defenderCount)
{
    private const int MaxAttacks = 6;
    private readonly List<TablePair> _pairs = [];
    private int _limit = Math.Min(MaxAttacks, defenderCount);

    public Player Leader { get; } = leader;
    public Player Attacker { get; private set; } = leader;
    public Player Defender => Other(Attacker);
    public GamePhase Phase { get; private set; } = GamePhase.Attack;
    public Player Actor => Phase == GamePhase.Defense ? Defender : Attacker;
    public IReadOnlyList<TablePair> Pairs => _pairs;

    public static Player Other(Player player) => player == Player.You ? Player.Opponent : Player.You;

    public IEnumerable<Move> Choices(List<Card> hand, int otherCount, Suit trump, bool allowTransfers)
    {
        if (Phase == GamePhase.Attack)
        {
            foreach (Card card in hand)
                yield return new(ActionKind.Attack, card);
            yield break;
        }

        if (Phase == GamePhase.Defense)
        {
            bool canTransfer = allowTransfers && _pairs.Count < Math.Min(MaxAttacks, otherCount)
                               && _pairs.All(pair => pair.Defense is null);
            foreach (Card card in hand)
            {
                if (canTransfer && card.Rank == _pairs[0].Attack.Rank)
                    yield return new(ActionKind.Transfer, card);

                foreach (TablePair pair in _pairs)
                    if (pair.Defense is null && Beats(card, pair.Attack, trump))
                        yield return new(ActionKind.Defend, card, pair);
            }

            yield return new(ActionKind.Take);
            yield break;
        }

        // After a pickup declaration, matching cards may still be added up to the original limit.
        if (_pairs.Count < _limit)
        {
            foreach (Card card in hand)
                if (_pairs.Any(p => p.Attack.Rank == card.Rank || p.Defense?.Rank == card.Rank))
                    yield return new(ActionKind.ThrowIn, card);
        }

        yield return new(ActionKind.Pass);
    }

    public void Play(Move move, int nextDefenderCount)
    {
        switch (move.Kind)
        {
            case ActionKind.Transfer:
            case ActionKind.Attack:
            case ActionKind.ThrowIn:
                if (move.Kind == ActionKind.Transfer)
                {
                    _limit = Math.Min(MaxAttacks, nextDefenderCount);
                    Attacker = Defender;
                }
                _pairs.Add(new TablePair(move.Card!.Id, move.Card, null));
                if (Phase != GamePhase.Pickup)
                    Phase = GamePhase.Defense;
                break;
            case ActionKind.Defend:
                int index = _pairs.IndexOf(move.Target!);
                _pairs[index] = move.Target! with { Defense = move.Card };
                if (_pairs.All(pair => pair.Defense != null))
                    Phase = GamePhase.ThrowIn;
                break;
            case ActionKind.Take:
                Phase = GamePhase.Pickup;
                break;
            default:
                throw new InvalidOperationException("The move does not belong to an open bout.");
        }
    }

    private static bool Beats(Card card, Card attack, Suit trump) =>
        card.Suit == attack.Suit
            ? CardOrder.Value(card.Rank) > CardOrder.Value(attack.Rank)
            : card.Suit == trump;
}
