using System.Globalization;
using Durak.Application;
using Microsoft.AspNetCore.Components;

namespace Durak.UI.Components;

public partial class GameDetails
{
    [Inject] private IDurakApiClient Api { get; set; } = default!;
    [Parameter, EditorRequired] public GameState State { get; set; } = default!;
    [Parameter] public bool ShowAnalysis { get; set; }

    private GameState? _displayed;
    private CancellationTokenSource? _request;
    private AiAnalysis? _analysis;
    private GameHistory? _history;
    private string? _error;

    private static string Number(double value) => value.ToString(CultureInfo.InvariantCulture);
    private string ActionLabel(string id) => State.LegalActions.FirstOrDefault(a => a.Id == id)?.Label ?? id;

    protected override Task OnParametersSetAsync() =>
        ReferenceEquals(State, _displayed) ? Task.CompletedTask : LoadAsync();

    private async Task LoadAsync()
    {
        _request?.Cancel();
        _request?.Dispose();
        _request = new CancellationTokenSource();
        CancellationToken token = _request.Token;
        _displayed = State;
        _error = null;
        _analysis = null;
        _history = null;

        try
        {
            if (ShowAnalysis)
            {
                AiAnalysis data = await Api.GetAiAnalysisAsync(State.GameId, token);
                token.ThrowIfCancellationRequested();
                if (data.GameId == State.GameId && data.Version == State.Version)
                    _analysis = data;
            }
            else
            {
                GameHistory data = await Api.GetGameHistoryAsync(State.GameId, token);
                token.ThrowIfCancellationRequested();
                if (data.GameId == State.GameId && data.Version == State.Version)
                    _history = data;
            }

            if (_analysis is null && _history is null)
                _error = "These details belong to a different position.";
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (DurakApiException ex)
        {
            if (!token.IsCancellationRequested)
                _error = ex.Message;
        }
    }

    public void Dispose()
    {
        _request?.Cancel();
        _request?.Dispose();
    }
}
