using Durak.Application;

namespace Durak.Engine;

/// <summary>A two-seat game. Only Snapshot and History cross the local API boundary.</summary>
public sealed class LocalGame
{
    private const int HandSize = 6;
    private readonly CreateGameRequest _request;
    private readonly List<Card> _you = [];
    private readonly List<Card> _opponent = [];
    private readonly Queue<Card> _stock;
    private readonly Card _bottom;
    private readonly List<HistoryEntry> _history = [];
    private readonly List<Card> _discard = [];
    private Bout _bout;
    private GameResult? _result;
    private Move[] _choices = [];

    public string Id { get; } = Guid.NewGuid().ToString("N");
    public long Version { get; private set; } = 1;
    public Player? CurrentPlayer => _result is null ? _bout.Actor : null;
    public GameHistory History => new(Id, Version, _history.ToArray());

    public LocalGame(CreateGameRequest request, Random random)
    {
        _request = request;
        Card[] deck = Deck.Shuffle(request.DeckSize, random);
        _bottom = deck[^1];
        _stock = new Queue<Card>(deck);
        for (int i = 0; i < HandSize; i++)
        {
            _you.Add(_stock.Dequeue());
            _opponent.Add(_stock.Dequeue());
        }

        int yourTrump = LowestTrump(_you);
        int theirTrump = LowestTrump(_opponent);
        Player leader = yourTrump == theirTrump
            ? (random.Next(2) == 0 ? Player.You : Player.Opponent)
            : (yourTrump < theirTrump ? Player.You : Player.Opponent);
        _bout = new Bout(leader, HandSize);
        _history.Add(new(Version, null, $"Rozdanie · {_request.DeckSize} kart · kozyr {_bottom.ShortName()}"));
        UpdateChoices();
    }

    private int LowestTrump(List<Card> hand) =>
        hand.Where(c => c.Suit == _bottom.Suit)
            .Select(c => CardOrder.Value(c.Rank)).DefaultIfEmpty(int.MaxValue).Min();

    public GameState Snapshot()
    {
        LegalAction[] actions = CurrentPlayer == Player.You
            ? _choices.Select((move, index) => move.ToAction(ActionId(index))).ToArray()
            : [];

        return new GameState(Id, Version, _request.Mode, _request.ModelId, _you.ToArray(),
            _opponent.Count, _bout.Pairs.ToArray(), _bottom.Suit, _stock.Count == 0 ? null : _bottom,
            _stock.Count, CurrentPlayer, _result is null ? _bout.Phase : GamePhase.Finished,
            actions, _result, _request.DeckSize, _request.AllowTransfers);
    }

    private string ActionId(int index) => $"{Version}-{index}";

    public void Play(ExecuteActionRequest request)
    {
        if (request.ExpectedVersion != Version || CurrentPlayer != Player.You)
            throw new StateConflictException();

        for (int i = 0; i < _choices.Length; i++)
        {
            if (request.ActionId != ActionId(i))
                continue;

            Apply(_choices[i]);
            return;
        }

        throw new StateConflictException();
    }

    public void PlayOpponent()
    {
        if (CurrentPlayer != Player.Opponent)
            throw new StateConflictException();

        Apply(TableOpponent.Choose(_choices, _bottom.Suit));
    }

    private List<Card> Hand(Player player) => player == Player.You ? _you : _opponent;

    private void UpdateChoices()
    {
        _choices = CurrentPlayer is { } actor
            ? _bout.Choices(Hand(actor), Hand(Bout.Other(actor)).Count, _bottom.Suit, _request.AllowTransfers).ToArray()
            : [];
    }

    private void Apply(Move move)
    {
        Player actor = _bout.Actor;
        Version++;
        _history.Add(new(Version, actor, move.Label));

        if (move.Kind == ActionKind.Pass)
        {
            ResolveBout();
        }
        else
        {
            if (move.Card is not null)
                Hand(actor).Remove(move.Card);
            _bout.Play(move, Hand(Bout.Other(actor)).Count);
        }

        UpdateChoices();
    }

    private void ResolveBout()
    {
        bool pickup = _bout.Phase == GamePhase.Pickup;
        List<Card> destination = pickup ? Hand(_bout.Defender) : _discard;
        foreach (TablePair pair in _bout.Pairs)
        {
            destination.Add(pair.Attack);
            if (pair.Defense is not null)
                destination.Add(pair.Defense);
        }

        // Transfers can change the final attacker. Draw in original lead order.
        Refill(Hand(_bout.Leader));
        Refill(Hand(Bout.Other(_bout.Leader)));
        Player next = pickup ? _bout.Attacker : _bout.Defender;
        _bout = new Bout(next, Hand(Bout.Other(next)).Count);

        if (_stock.Count == 0 && (_you.Count == 0 || _opponent.Count == 0))
            _result = _you.Count == _opponent.Count ? GameResult.Draw :
                      _you.Count == 0 ? GameResult.Win : GameResult.Loss;
    }

    private void Refill(List<Card> hand)
    {
        while (hand.Count < HandSize && _stock.TryDequeue(out Card? card))
            hand.Add(card);
    }

    internal IEnumerable<Card> CardsOutsideTable => _you.Concat(_opponent).Concat(_stock).Concat(_discard);
}
