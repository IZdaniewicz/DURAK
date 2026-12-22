using Durak.Application;

namespace Durak.UI.State;

public sealed class HandSelection
{
    public string? CardId { get; private set; }

    public void Toggle(string cardId)
    {
        CardId = CardId == cardId ? null : cardId;
    }

    public void Select(string cardId) => CardId = cardId;

    // A drop is enough to confirm a move only when the server offers exactly one match.
    public LegalAction? SingleActionFor(GameState state, string? pairId)
    {
        if (CardId is null)
            return null;

        LegalAction? match = null;
        foreach (LegalAction action in state.LegalActions)
        {
            if (action.CardId != CardId || action.TargetPairId != pairId)
                continue;
            if (match is not null)
                return null;

            match = action;
        }

        return match;
    }

    public void Clear() => CardId = null;

    public IEnumerable<LegalAction> ActionsFor(GameState state) =>
        state.LegalActions.Where(action => action.CardId == null || action.CardId == CardId);
}
