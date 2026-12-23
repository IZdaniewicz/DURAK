using System.Text.Json;
using Durak.Application;

namespace Durak.Infrastructure;

// JSON nullability checks do not cover list elements. Duplicate Blazor keys also break rendering.
internal static class ResponseValidation
{
    internal static void Validate(object response)
    {
        switch (response)
        {
            case GameState state:
                if (string.IsNullOrWhiteSpace(state.GameId) || state.Version < 0 ||
                    state.OpponentCardCount < 0 || state.DeckCount < 0)
                    throw new JsonException("Invalid snapshot metadata.");

                CheckKeys(state.Hand, card => card.Id);
                CheckKeys(state.Table, pair => pair.Id);
                CheckKeys(state.LegalActions, action => action.Id);
                break;
            case AiModel[] models:
                CheckKeys(models, model => model.Id);
                break;
            case LegalActions actions:
                CheckKeys(actions.Actions, action => action.Id);
                break;
            case AiAnalysis analysis:
                if (analysis.Alternatives.Any(item => item is null) || analysis.Attributions.Any(item => item is null))
                    throw new JsonException("Missing analysis item.");
                break;
            case GameHistory history:
                if (history.Entries.Any(item => item is null))
                    throw new JsonException("Missing history entry.");
                break;
        }
    }

    private static void CheckKeys<T>(IEnumerable<T> items, Func<T, string> key) where T : class
    {
        HashSet<string> ids = [];
        foreach (T item in items)
        {
            if (item is null || string.IsNullOrWhiteSpace(key(item)) || !ids.Add(key(item)))
                throw new JsonException("Missing or repeated identifier.");
        }
    }
}
