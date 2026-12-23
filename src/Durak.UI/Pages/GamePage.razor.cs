using Durak.Application;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Durak.UI.Pages;

public partial class GamePage
{
    private enum Panel { None, Setup, History, Analysis }

    [Inject] private GameSession Session { get; set; } = default!;
    [Inject] private IDurakApiClient Api { get; set; } = default!;

    private readonly CancellationTokenSource _lifetime = new();
    private CancellationTokenSource? _watch;
    private IReadOnlyList<AiModel> _models = [];
    private string? _error;
    private Panel _panel;
    private ElementReference _close;
    private bool _focusPanel;

    private string PanelTitle => _panel switch
    {
        Panel.Setup => "Nowa gra",
        Panel.Analysis => "Analiza AI",
        _ => "Historia gry"
    };

    protected override async Task OnInitializedAsync()
    {
        Session.Changed += OnSessionChanged;
        await RetryAsync();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_panel == Panel.None)
            _focusPanel = true;
        else if (_focusPanel)
        {
            _focusPanel = false;
            await _close.FocusAsync();
        }
    }

    private string ModelName(GameState state) =>
        _models.FirstOrDefault(m => m.Id == state.ModelId)?.Name ?? state.ModelId;

    private void OnSessionChanged() => _ = InvokeAsync(StateHasChanged);
    private void OpenSetup() => _panel = Panel.Setup;
    private void ClosePanel() => _panel = Panel.None;

    private void HandleKey(KeyboardEventArgs args)
    {
        if (args.Key == "Escape")
            ClosePanel();
    }

    private Task RetryAsync() => RunAsync(async token =>
    {
        if (Session.State is not null)
        {
            await Session.RefreshAsync(token);
            return;
        }

        _models = await Api.GetAvailableModelsAsync(token);
        if (_models.Count == 0)
            throw new DurakApiException("Brak dostępnych modeli na serwerze.");

        await Session.StartAsync(new(GameMode.Play, _models[0].Id), token);
    });

    private Task StartAsync(CreateGameRequest request)
    {
        ClosePanel();
        return RunAsync(token => Session.StartAsync(request, token));
    }

    private Task RematchAsync(GameState state) =>
        StartAsync(new(state.Mode, state.ModelId, state.DeckSize, state.AllowTransfers));

    private Task SubmitAsync(GameState displayed, string id) =>
        RunAsync(token => Session.SubmitAsync(displayed, id, token));

    private async Task RunAsync(Func<CancellationToken, Task> operation)
    {
        if (Session.IsBusy)
            return;

        StopWatching();
        _error = null;
        try
        {
            await operation(_lifetime.Token);
        }
        catch (DurakApiException ex)
        {
            _error = ex.Message;
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
            return;
        }

        if (!_lifetime.IsCancellationRequested && _error is null &&
            Session.State is { CurrentPlayer: Player.Opponent, Result: null })
        {
            _watch = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
            _ = WatchAsync(_watch.Token);
        }
    }

    private async Task WatchAsync(CancellationToken token)
    {
        try
        {
            await Session.WatchOpponentAsync(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (DurakApiException ex)
        {
            if (token.IsCancellationRequested)
                return;

            _error = ex.Message;
            await InvokeAsync(StateHasChanged);
        }
    }

    private void StopWatching()
    {
        _watch?.Cancel();
        _watch?.Dispose();
        _watch = null;
    }

    public void Dispose()
    {
        Session.Changed -= OnSessionChanged;
        StopWatching();
        _lifetime.Cancel();
        _lifetime.Dispose();
    }
}
