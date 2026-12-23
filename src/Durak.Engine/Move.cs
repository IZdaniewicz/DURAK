using Durak.Application;

namespace Durak.Engine;

internal sealed record Move(ActionKind Kind, Card? Card = null, TablePair? Target = null)
{
    public string Label => Kind switch
    {
        ActionKind.Attack => $"Atak {Card!.ShortName()}",
        ActionKind.ThrowIn => $"Dołożenie {Card!.ShortName()}",
        ActionKind.Defend => $"{Card!.ShortName()} na {Target!.Attack.ShortName()}",
        ActionKind.Transfer => $"Przesunięcie {Card!.ShortName()}",
        ActionKind.Take => "Biorę",
        ActionKind.Pass => "Pas",
        _ => throw new ArgumentOutOfRangeException()
    };

    public LegalAction ToAction(string id) => new(id, Kind, Label, Card?.Id, Target?.Id);
}
