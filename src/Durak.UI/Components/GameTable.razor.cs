using Durak.Application;
using Durak.UI.State;
using Microsoft.AspNetCore.Components;

namespace Durak.UI.Components;

public partial class GameTable
{
    [Parameter, EditorRequired] public GameState State { get; set; } = default!;
    [Parameter, EditorRequired] public string ModelName { get; set; } = "";
    [Parameter] public bool Locked { get; set; }
    [Parameter] public EventCallback<string> OnPlay { get; set; }
    [Parameter] public EventCallback OnNewGame { get; set; }

    private readonly HandSelection _selection = new();
    private readonly HashSet<string> _playable = [];
    private GameState? _displayed;
    private bool _dragging;

    private void BeginDrag(string id)
    {
        if (!_playable.Contains(id) || Locked)
            return;

        _dragging = true;
        _selection.Select(id);
    }

    private Task DropAsync(string? pairId)
    {
        if (!_dragging || Locked)
            return Task.CompletedTask;

        _dragging = false;
        LegalAction? action = _selection.SingleActionFor(State, pairId);
        return action is null ? Task.CompletedTask : OnPlay.InvokeAsync(action.Id);
    }

    private int VisibleBacks => Math.Min(State.OpponentCardCount, 9);
    private string TrumpSymbol => State.TrumpSuit switch
    {
        Suit.Hearts => "♥", Suit.Diamonds => "♦", Suit.Clubs => "♣", _ => "♠"
    };
    private string Turn => State.Result != null ? "Game over" :
        State.CurrentPlayer == Player.You ? "Your turn" : $"{ModelName} is thinking";
    private string Phase => State.Result switch
    {
        GameResult.Win => "You won",
        GameResult.Loss => "You lost",
        GameResult.Draw => "Draw",
        _ => State.Phase == GamePhase.ThrowIn ? "Throw-in" : State.Phase.ToString()
    };

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(State, _displayed))
            return;

        _displayed = State;
        _dragging = false;
        _selection.Clear();
        _playable.Clear();
        foreach (LegalAction action in State.LegalActions)
            if (action.CardId is not null)
                _playable.Add(action.CardId);
    }

    private static string CountLabel(int count) => count == 1 ? "1 card" : $"{count} cards";

    private static string FanStyle(int index, int count)
    {
        double offset = (index - (count - 1) / 2.0) / Math.Max(1, count - 1);
        return FormattableString.Invariant($"--angle:{offset * 18:0.##}deg;--arc:{offset * offset * 0.62:0.###}");
    }
}
