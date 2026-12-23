namespace Durak.Application;

public enum GameMode { Play, Learning, Research }
public enum Player { You, Opponent }
public enum GamePhase { Attack, Defense, ThrowIn, Pickup, Finished }
public enum GameResult { Win, Loss, Draw }
public enum Suit { Clubs, Diamonds, Hearts, Spades }
public enum ActionKind { Attack, Defend, ThrowIn, Take, Pass, Transfer }

public sealed record Card(string Id, string Rank, Suit Suit);
public sealed record TablePair(string Id, Card Attack, Card? Defense);
public sealed record LegalAction(string Id, ActionKind Kind, string Label, string? CardId, string? TargetPairId);
public sealed record LegalActions(string GameId, long Version, IReadOnlyList<LegalAction> Actions);

public sealed record GameState(
    string GameId,
    long Version,
    GameMode Mode,
    string ModelId,
    IReadOnlyList<Card> Hand,
    int OpponentCardCount,
    IReadOnlyList<TablePair> Table,
    Suit TrumpSuit,
    Card? VisibleTrump,
    int DeckCount,
    Player? CurrentPlayer,
    GamePhase Phase,
    IReadOnlyList<LegalAction> LegalActions,
    GameResult? Result,
    int DeckSize = 52,
    bool AllowTransfers = true);

public sealed record AiModel(string Id, string Name, string Checkpoint);
public sealed record CreateGameRequest(GameMode Mode, string ModelId, int DeckSize = 52, bool AllowTransfers = true);
public sealed record ExecuteActionRequest(string ActionId, long ExpectedVersion);

public sealed record ActionEstimate(string ActionId, double Probability);
public sealed record Attribution(string Feature, double Contribution);
public sealed record AiAnalysis(
    string GameId,
    long Version,
    double? StateValue,
    IReadOnlyList<ActionEstimate> Alternatives,
    IReadOnlyList<Attribution> Attributions);

public sealed record HistoryEntry(long Version, Player? Actor, string Description);
public sealed record GameHistory(string GameId, long Version, IReadOnlyList<HistoryEntry> Entries);
