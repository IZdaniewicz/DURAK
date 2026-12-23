using Durak.Application;
using Durak.UI.State;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

namespace Durak.UI.Components;

public partial class GameTable
{
    [Inject] private IJSRuntime JS { get; set; } = default!;
    [Parameter, EditorRequired] public GameState State { get; set; } = default!;
    [Parameter, EditorRequired] public string ModelName { get; set; } = "";
    [Parameter] public bool Locked { get; set; }
    [Parameter] public EventCallback<string> OnPlay { get; set; }
    [Parameter] public EventCallback OnRematch { get; set; }

    private readonly HandSelection _selection = new();
    private Card[] _hand = [];
    private GameState? _displayed;
    private ElementReference _table;
    private DotNetObjectReference<GameTable>? _reference;
    private IJSObjectReference? _drag;
    private bool _disposed;
    private bool _transferArmed;
    private Suit Trump => State.VisibleTrump?.Suit ?? State.TrumpSuit;

    private bool CanMove => !Locked && State.CurrentPlayer == Player.You && State.Result is null;
    private int VisibleBacks => Math.Min(State.OpponentCardCount, 9);
    private string Turn => State.Result != null ? "Koniec gry" :
        State.CurrentPlayer == Player.You ? "Twój ruch" : $"Ruch · {ModelName}";
    private string Phase => State.Result switch
    {
        GameResult.Win => "Wygrana",
        GameResult.Loss => "Przegrana",
        GameResult.Draw => "Remis",
        _ => State.Phase switch
        {
            GamePhase.Attack => "Atak",
            GamePhase.Defense => "Obrona",
            GamePhase.Pickup => State.CurrentPlayer == Player.You ? "Rywal bierze" : "Bierzesz",
            _ => "Dokładanie"
        }
    };

    private string ActionLabel(LegalAction action) => action.Kind switch
    {
        ActionKind.Take => "Biorę",
        ActionKind.Pass => State.Phase == GamePhase.Pickup ? "Koniec" : "Bito",
        _ => action.Label
    };

    protected override void OnParametersSet()
    {
        if (ReferenceEquals(State, _displayed))
            return;

        _displayed = State;
        _selection.Clear();
        _transferArmed = false;
        _hand = CardOrder.BySuit(State.Hand, Trump).ToArray();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        await using var module = await JS.InvokeAsync<IJSObjectReference>("import", "./_content/Durak.UI/drag.js");
        if (_disposed)
            return;

        _reference = DotNetObjectReference.Create(this);
        _drag = await module.InvokeAsync<IJSObjectReference>("attach", _table, _reference);
        if (_disposed)
            await DisconnectAsync();
    }

    private async Task SelectAsync(string cardId)
    {
        _selection.Toggle(cardId);
        if (_transferArmed)
            await TransferAsync();
    }

    private async Task TransferAsync()
    {
        if (_selection.CardId is null)
        {
            _transferArmed = !_transferArmed;
            return;
        }

        _transferArmed = false;
        await PlaySelectionAsync(null);
    }

    private async Task PlaySelectionAsync(string? pairId)
    {
        if (_selection.CardId is { } id && !await PlayCardAsync(id, pairId))
            _selection.Clear();
    }

    [JSInvokable]
    public Task<bool> DropAsync(string gameId, string version, string cardId, string? pairId)
    {
        if (_disposed || gameId != State.GameId || !long.TryParse(version, out long number) || number != State.Version)
            return Task.FromResult(false);

        return PlayCardAsync(cardId, pairId);
    }

    private async Task<bool> PlayCardAsync(string cardId, string? pairId)
    {
        if (!CanMove)
            return false;

        LegalAction? action = HandSelection.Resolve(State, cardId, pairId);
        if (action is null)
            return false;

        await OnPlay.InvokeAsync(action.Id);
        return true;
    }

    private async ValueTask DisconnectAsync()
    {
        if (_drag is null)
            return;
        try
        {
            await _drag.InvokeVoidAsync("dispose");
            await _drag.DisposeAsync();
        }
        catch (JSDisconnectedException) { }
    }

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        _reference?.Dispose();
        await DisconnectAsync();
    }

    private static string CountLabel(int n) => n switch
    {
        1 => "1 karta",
        _ when n % 10 is 2 or 3 or 4 && n % 100 is not (12 or 13 or 14) => $"{n} karty",
        _ => $"{n} kart"
    };

    private static string FanStyle(int index, int count)
    {
        double offset = (index - (count - 1) / 2.0) / Math.Max(1, count - 1);
        return FormattableString.Invariant($"--angle:{offset * 18:0.##}deg;--arc:{offset * offset * 0.62:0.###}");
    }
}
