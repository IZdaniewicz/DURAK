using Durak.Application;

namespace Durak.UI.State;

public sealed class HandSelection
{
    public string? CardId { get; private set; }

    public void Toggle(string cardId) => CardId = CardId == cardId ? null : cardId;
    public void Clear() => CardId = null;

    // A trump of equal rank can both cover and transfer. On a card prefer cover,
    // on the felt prefer transfer. Never substitute a different defense target.
    public static LegalAction? Resolve(GameState state, string cardId, string? pairId)
    {
        LegalAction? direct = null;
        LegalAction? untargeted = null;
        foreach (LegalAction action in state.LegalActions)
        {
            if (action.CardId != cardId)
                continue;

            if (action.TargetPairId is null)
            {
                if (untargeted != null)
                    return null;
                untargeted = action;
            }
            else if (action.TargetPairId == pairId)
            {
                if (direct != null)
                    return null;
                direct = action;
            }
        }

        return direct ?? untargeted;
    }
}
