using Durak.Application;
using static Durak.Application.Suit;

namespace Durak.Infrastructure;

// Fixed API fixtures. The jump between scenes is intentional and appears in game history.
internal static class DemoPositions
{
    private static readonly Card Seven = new("7s", "7", Spades);
    private static readonly Card Nine = new("9c", "9", Clubs);
    private static readonly Card Ten = new("10d", "10", Diamonds);
    private static readonly Card Queen = new("qs", "Q", Spades);
    private static readonly TablePair Covered = new("left", new("8c", "8", Clubs), new("10c", "10", Clubs));
    private static readonly LegalAction Take = new("take", ActionKind.Take, "Take cards", null, null);

    internal static GameState Opening(CreateGameRequest request) =>
        new(Guid.NewGuid().ToString("N"), 1, request.Mode, request.ModelId,
            [Seven, new("9h", "9", Hearts), Nine, new("jd", "J", Diamonds), Queen, new("ah", "A", Hearts)],
            5, [Covered, new("right", Ten, null)], Hearts, new("6h", "6", Hearts), 14,
            Player.You, GamePhase.Defense,
            [
                new("d1", ActionKind.Defend, "Defend with 9♥", "9h", "right"),
                new("d2", ActionKind.Defend, "Defend with J♦", "jd", "right"),
                new("d3", ActionKind.Defend, "Defend with A♥", "ah", "right"),
                Take
            ], null);

    internal static (GameState Now, GameState? Later) Next(GameState state, LegalAction action)
    {
        GameState next = state with { Version = state.Version + 1, LegalActions = [] };
        switch (state.Version)
        {
            case 1:
                GameState waiting = next with { CurrentPlayer = Player.Opponent, Phase = GamePhase.ThrowIn };
                if (action.Id == "take")
                {
                    waiting = waiting with { Hand = [.. state.Hand, Covered.Attack, Covered.Defense!, Ten], Table = [] };
                    return (waiting, EndgameDefense(state));
                }

                Card defense = state.Hand.Single(c => c.Id == action.CardId);
                waiting = waiting with
                {
                    Hand = state.Hand.Except([defense]).ToArray(),
                    Table = [Covered, new("right", Ten, defense)]
                };
                return (waiting, EndgameAttack(state));
            case 3 when action.Id == "take":
                return (Finish(next, GameResult.Loss), null);
            case 3 when action.Id == "cover":
                return (Finish(next, GameResult.Draw), null);
            case 3:
                Card attack = action.Id == "lead7" ? Seven : Nine;
                Card reply = action.Id == "lead7" ? Queen : new("kc", "K", Clubs);
                GameState lead = next with
                {
                    Hand = state.Hand.Except([attack]).ToArray(),
                    Table = [new("lead", attack, null)],
                    Phase = GamePhase.Defense, CurrentPlayer = Player.Opponent
                };
                return (lead, lead with
                {
                    Version = 5, OpponentCardCount = 2, Table = [new("lead", attack, reply)],
                    Phase = GamePhase.ThrowIn, CurrentPlayer = Player.You,
                    LegalActions = [new("pass", ActionKind.Pass, "Pass", null, null)]
                });
            case 5:
                GameState passed = next with { Table = [], CurrentPlayer = Player.Opponent, Phase = GamePhase.Attack };
                return (passed, LastAttack(state));
            case 7:
                return (Finish(next, action.Id == "finish" ? GameResult.Win : GameResult.Loss), null);
            default:
                throw new StateConflictException();
        }
    }

    private static GameState EndgameAttack(GameState state) => state with
    {
        Version = 3, Hand = [Seven, Nine], Table = [], DeckCount = 0, VisibleTrump = null,
        OpponentCardCount = 3, Phase = GamePhase.Attack,
        LegalActions = [new("lead7", ActionKind.Attack, "Attack with 7♠", "7s", null),
                        new("lead9", ActionKind.Attack, "Attack with 9♣", "9c", null)]
    };

    private static GameState EndgameDefense(GameState state) => state with
    {
        Version = 3, Hand = [Queen], Table = [new("last", Seven, null)], DeckCount = 0,
        VisibleTrump = null, OpponentCardCount = 0,
        LegalActions = [new("cover", ActionKind.Defend, "Defend with Q♠", "qs", "last"), Take]
    };

    private static GameState LastAttack(GameState previous)
    {
        bool nineLeft = previous.Hand[0].Id == Nine.Id;
        Card attack = nineLeft ? new("6c", "6", Clubs) : new("6s", "6", Spades);
        string label = nineLeft ? "Defend with 9♣" : "Defend with 7♠";
        return previous with
        {
            Version = 7, Table = [new("last", attack, null)],
            OpponentCardCount = 1, Phase = GamePhase.Defense,
            LegalActions = [new("finish", ActionKind.Defend, label, previous.Hand[0].Id, "last"), Take]
        };
    }

    private static GameState Finish(GameState state, GameResult result) => state with
    {
        Hand = result == GameResult.Loss ? state.Hand : [], Table = [],
        CurrentPlayer = null, Phase = GamePhase.Finished, Result = result
    };

    internal static AiAnalysis Analysis(GameState state) => state.Version switch
    {
        1 => new(state.GameId, 1, 0.34,
            [new("d2", .64), new("d1", .20), new("d3", .10), new("take", .06)],
            [new("Trump control", .42), new("Hand size", -.21), new("Low cards", -.08)]),
        3 when state.Phase == GamePhase.Attack => new(state.GameId, 3, .61,
            [new("lead7", .72), new("lead9", .28)], [new("Tempo", .23)]),
        _ => new(state.GameId, state.Version, null, [], [])
    };
}
