# Client architecture

## Dependency direction

```mermaid
flowchart TD
    Host["Durak.Maui"] --> UI["Durak.UI"]
    Host --> Infra["Durak.Infrastructure"]
    UI --> App["Durak.Application"]
    Infra --> App
    Infra --> Engine["Durak.Engine"]
    Engine --> App
    Tests["Durak.Tests"] --> UI
    Tests --> Infra
```

The host is the composition root. Each Blazor scope gets one session and one adapter. HTTP mode reuses a single `HttpClient` with a 15-second timeout. The application project has no MAUI, Razor, transport or third-party dependencies. It contains visible-state records and client coordination. There is no game simulation in the application or UI.

## Responsibilities

| Pattern | Owner | Reason |
| --- | --- | --- |
| Adapter | `HttpDurakApiClient` | Maps typed requests and responses to REST, handles status codes and translates transport failures into user-facing errors. |
| Strategy | `IDurakApiClient` registration | Host settings select HTTP or the in-memory local game. Views follow the same flow with either. |
| Facade | `GameSession` | Coordinates starting, submitting, refreshing and watching a single game. Components have one source for the displayed position and command lock. |
| Observer | `GameSession.Changed` | The page asks the Blazor dispatcher to rerender on busy-state changes and new opponent snapshots. It unsubscribes on disposal. |

Setup and detail queries use the same API port. They do not mutate the active game. `HandSelection` owns the temporary selection and filters server-provided action records by card and target. Dropping on an attack targets that pair, while dropping beside it selects an untargeted action. An ambiguous target is rejected. No legal moves are highlighted.

## Local authority

The default `useMock` setting keeps the original offline API entry point. `MockDurakApiClient` runs an independent game in `Durak.Engine`. Switching to HTTP bypasses the local engine completely. The Razor components share the same visible contracts for both adapters.

- `Deck` builds and shuffles the selected pack. The two extra eights in a 26-card game are sampled without replacement. The last card sets the trump suit and is the last draw.
- `LocalGame` deals six cards per player in alternating order. The lowest dealt trump leads, with a random starting player if neither holds one. Only the acting player's choices are computed. Snapshots expose only the local hand, public table, remaining counts and bottom card.
- `Bout` tracks attacks, targeted covers, transfers, pickup declarations and throw-ins. The limit is the smaller of six and the defender's starting hand size. A transfer changes defenders, reassesses capacity, and leaves every outstanding attack on the table. The first successful cover closes the transfer window.
- On a pass the engine discards covered cards or gives the whole table to the player taking it. The original leader draws first even after transfers. The successful defender leads the next bout. After a pickup the attacker leads again. Results are evaluated after settlement and replenishment.
- `TableOpponent` selects from its own moves using a fixed preference for low non-trumps. Opponent delays are cancellable and each decision publishes a new snapshot. The local adapter keeps per-game public history. Research and trajectory collection stay on the optional remote service.

## State transitions

1. The page loads the checkpoint list, requests a Play game and renders the returned snapshot. A new game can replace a higher-version previous game because the ID changes.
2. Every action handler captures the displayed snapshot. The session acquires a single in-flight command slot. It verifies snapshot identity and membership of the action ID in the supplied list. A delayed click from an older render is ignored.
3. Before sending a move the session marks the position as requiring refresh. Only a strictly newer response for the active ID can complete the write. Failure or cancellation leaves the guard in place because a server may already have applied the move. A successful read of the same or a newer version clears it.
4. During an opponent turn the page starts a cancellable subscription. The local adapter plays the next opponent move after a short delay. The REST implementation uses a periodic timer, one GET at a time. Unchanged and older snapshots produce no UI updates. A player turn or result ends the watch. Starting another command or disposing the page cancels the subscription.
5. The details dialog cancels old requests when the snapshot changes. Only data matching both its game ID and version is displayed. The session state is never changed by a delayed history or analysis response.

The page owns the lifetime of the watcher. All session mutations run on the Blazor dispatcher. The atomic busy flag protects overlapping asynchronous commands. A host that dispatches background messages should marshal them to this same UI context.

## Rendering and assets

The table uses stable card, pair and action IDs as Blazor keys. Hidden opponent cards are decorative backs identified by slot, capped at nine with the exact count shown in text. Large hands scroll horizontally. The table sorts its display copy once per snapshot, with trumps last. Card faces take scalar parameters so unchanged faces can skip rendering.

Static SVGs and the felt texture are local Razor library assets. The drag module keeps pointer movement inside the WebView, uses pointer capture and passes only the completed drop to .NET. It records the initial game ID and version so stale gestures cannot affect a new position. Cards use transforms and opacity. When the board clears, a transient copy of the previous public pairs animates out and is removed on animation end. The reduced-motion preference shortens effects. No JavaScript game loop or frontend framework runs alongside Blazor.

## Adapting the client

- For a web host, reference the Razor library, register the API port and scoped session, load `_content/Durak.UI/table.css` and the host's bundled `.styles.css`, and mount `GamePage` with interactivity enabled. Disable prerendering for this component or persist initial state to avoid creating two games.
- To replace polling with WebSocket delivery, adapt `SubscribeToGameEventsAsync` behind the same port. Keep cancellation, snapshot identity and monotonic version checks.
- Add a backend action by agreeing on its enum value, stable ID, display label and optional card and target IDs. The active adapter supplies actions. Cover and transfer rules remain outside the Razor library.
- To profile a target, run a release build on the actual device. Inspect frame timing while selecting cards, animating the trick, opening history during a delayed opponent turn and rotating the screen. Check that network requests stop after control returns to the player. Browser timing alone cannot establish native WebView performance.
