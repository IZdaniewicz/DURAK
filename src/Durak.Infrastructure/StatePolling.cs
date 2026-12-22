using System.Runtime.CompilerServices;
using Durak.Application;

namespace Durak.Infrastructure;

internal static class StatePolling
{
    // One outstanding GET at most. Subscribers stop polling when control returns to the player.
    internal static async IAsyncEnumerable<GameState> Subscribe(
        IDurakApiClient api, string gameId, long afterVersion,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(850));
        while (await timer.WaitForNextTickAsync(cancellationToken))
        {
            GameState snapshot = await api.GetGameStateAsync(gameId, cancellationToken);
            if (snapshot.GameId != gameId)
                throw new DurakApiException("Received an update for a different game.");

            if (snapshot.Version <= afterVersion)
                continue;

            afterVersion = snapshot.Version;
            yield return snapshot;
            if (snapshot.Result is not null)
                yield break;
        }
    }
}
