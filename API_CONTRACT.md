# Durak client API contract

This is the proposed wire contract for the independent FastAPI service. All paths are relative to the configured backend base. Use UTF-8 JSON with camelCase property names and the exact enum strings below. Every field in the examples is required, including a nullable field whose value is `null`. Return empty lists as `[]`. The client ignores extra fields.

## Endpoints

| Client method | HTTP request | Successful body |
| --- | --- | --- |
| `GetAvailableModelsAsync` | `GET /api/models` | Array of `AiModel` |
| `CreateGameAsync` | `POST /api/games` with `CreateGameRequest` | `GameState` |
| `GetGameStateAsync` | `GET /api/games/{gameId}` | `GameState` |
| `GetLegalActionsAsync` | `GET /api/games/{gameId}/actions` | `LegalActions` |
| `ExecuteActionAsync` | `POST /api/games/{gameId}/actions` with `ExecuteActionRequest` | New `GameState` |
| `GetAiAnalysisAsync` | `GET /api/games/{gameId}/analysis` | `AiAnalysis` |
| `GetGameHistoryAsync` | `GET /api/games/{gameId}/history` | `GameHistory` |
| `SubscribeToGameEventsAsync` | Repeated `GET /api/games/{gameId}` | Async sequence of newer `GameState` snapshots |

Successful requests require a JSON body. Use HTTP 200 or 201 for creation and 200 for other calls. All methods accept a cancellation token.

## Choose a model and create a game

`GET /api/models` returns the frozen checkpoints in server-preferred order. The first is selected at launch. Each ID must identify a fixed checkpoint for the life of the game.

```json
[
  { "id": "atlas-42", "name": "Atlas", "checkpoint": "Checkpoint 042" },
  { "id": "nova-18", "name": "Nova", "checkpoint": "Checkpoint 018" }
]
```

`POST /api/games` accepts a `CreateGameRequest`.

```json
{ "mode": "Research", "modelId": "atlas-42", "deckSize": 52, "allowTransfers": true }
```

The server echoes `deckSize` (52 or 26) and `allowTransfers` (boolean) in every snapshot. The 26-card house deck uses 9 through ace of every suit and two randomly selected eights of distinct suits. New games default to 52 cards with transfers. Replaying a game preserves both settings.

| Mode | Server responsibility |
| --- | --- |
| `Play` | Pin the selected checkpoint for this game. |
| `Learning` | Pin the checkpoint and collect the trajectory server-side, including decisions and outcomes. |
| `Research` | Make versioned AI analysis available. Empty estimates are supported. |

## Read a position

Creation, state reads and successful action submissions all return a complete `GameState`. The example represents the visible position at version 12.

```json
{
  "gameId": "game-73",
  "version": 12,
  "mode": "Research",
  "modelId": "atlas-42",
  "hand": [
    { "id": "c1", "rank": "J", "suit": "Diamonds" },
    { "id": "c2", "rank": "7", "suit": "Spades" }
  ],
  "opponentCardCount": 3,
  "table": [
    {
      "id": "pair-a",
      "attack": { "id": "c3", "rank": "10", "suit": "Diamonds" },
      "defense": null
    }
  ],
  "trumpSuit": "Hearts",
  "visibleTrump": { "id": "c4", "rank": "6", "suit": "Hearts" },
  "deckCount": 5,
  "currentPlayer": "You",
  "phase": "Defense",
  "legalActions": [
    { "id": "def-91", "kind": "Defend", "label": "Defend with J♦", "cardId": "c1", "targetPairId": "pair-a" },
    { "id": "take-92", "kind": "Take", "label": "Take cards", "cardId": null, "targetPairId": null }
  ],
  "result": null,
  "deckSize": 52,
  "allowTransfers": true
}
```

| DTO or field | Type and meaning |
| --- | --- |
| `gameId` | Nonempty opaque URL segment, unique per game. |
| `version` | Nonnegative signed 64-bit integer. Increment on every observable state or action-list change, including opponent moves. Versions can skip. |
| `Card` | Stable public string `id`, display string `rank` such as `"10"` or `"A"`, and `suit` from `Clubs`, `Diamonds`, `Hearts`, `Spades`. |
| `hand` | The local player's visible cards. The UI sorts a copy by suit and numeric rank, with trumps last. |
| `opponentCardCount` | Nonnegative integer. Opponent cards stay private. |
| `TablePair` | Stable string `id`, an `attack` card and a nullable `defense` card. Preserve the pair ID when covering. |
| `trumpSuit`, `visibleTrump` | The exposed bottom card determines the suit. Send that same card until the last draw, then send null and keep the suit. |
| `deckCount` | Nonnegative integer including the visible trump while in the deck. Never send deck order. |
| `currentPlayer` | `You` or `Opponent` while active. Set to `null` at completion. |
| `phase` | `Attack`, `Defense`, `ThrowIn`, `Pickup` or `Finished`. During `Pickup` the defender has committed to taking, and the attacker may add cards before a pass. |
| `result` | `null` while active. Otherwise `Win`, `Loss` or `Draw` from the local player's perspective. |
| `legalActions` | Only the local player's available actions. Empty during opponent turns and at completion. |

Cards, table pairs and actions must each have unique IDs within their own list. IDs cannot encode private information. Apply the same visible-information boundary to analysis, labels, history and errors.

## Inspect and execute actions

`GET /api/games/game-73/actions` returns a `LegalActions` envelope. It is an independent query for the same action list embedded in the snapshot. The table uses the embedded list to avoid a second request or mixing versions.

```json
{
  "gameId": "game-73",
  "version": 12,
  "actions": [
    { "id": "def-91", "kind": "Defend", "label": "Defend with J♦", "cardId": "c1", "targetPairId": "pair-a" },
    { "id": "take-92", "kind": "Take", "label": "Take cards", "cardId": null, "targetPairId": null }
  ]
}
```

A `LegalAction` has an opaque ID stable across reads of this version. Supported kinds are `Attack`, `Defend`, `ThrowIn`, `Take`, `Pass` and `Transfer`. Supply a short, distinctive button label, including the target when more than one choice is possible. `cardId` references the hand or is null for a standalone action. `targetPairId` references a table pair or is null for an untargeted action.

Use a non-null `targetPairId` for each `Defend`. Set it to null for `Attack`, `ThrowIn` and `Transfer`. If one card can cover and transfer, offer two distinct action IDs. Dropping directly onto the target prefers the cover. Dropping onto the felt chooses the untargeted move. The UI never transmits speculative moves. Keep each card and target combination unique.

`POST /api/games/game-73/actions` accepts exactly two fields.

```json
{ "actionId": "def-91", "expectedVersion": 12 }
```

The server atomically verifies the game version and action ID, applies the move once and returns the resulting snapshot. It can return an opponent turn immediately while the model calculates.

```json
{
  "gameId": "game-73",
  "version": 13,
  "mode": "Research",
  "modelId": "atlas-42",
  "hand": [{ "id": "c2", "rank": "7", "suit": "Spades" }],
  "opponentCardCount": 3,
  "table": [
    {
      "id": "pair-a",
      "attack": { "id": "c3", "rank": "10", "suit": "Diamonds" },
      "defense": { "id": "c1", "rank": "J", "suit": "Diamonds" }
    }
  ],
  "trumpSuit": "Hearts",
  "visibleTrump": { "id": "c4", "rank": "6", "suit": "Hearts" },
  "deckCount": 5,
  "currentPlayer": "Opponent",
  "phase": "ThrowIn",
  "legalActions": [],
  "result": null,
  "deckSize": 52,
  "allowTransfers": true
}
```

## Analysis and history

`GET /api/games/game-73/analysis` at version 12 returns an `AiAnalysis` for the displayed choices. The UI shows the server's estimates in response order. `stateValue` is a nullable number in the range −1 to +1 from the local player's perspective. Each `ActionEstimate` refers to a supplied action and has probability in [0, 1]. Each `Attribution` names a public feature and gives a signed contribution on a −1 to +1 scale. Use empty arrays for unavailable data.

```json
{
  "gameId": "game-73",
  "version": 12,
  "stateValue": 0.34,
  "alternatives": [
    { "actionId": "def-91", "probability": 0.88 },
    { "actionId": "take-92", "probability": 0.12 }
  ],
  "attributions": [
    { "feature": "Trump control", "contribution": 0.42 },
    { "feature": "Hand size", "contribution": -0.21 }
  ]
}
```

`GET /api/games/game-73/history` at version 13 returns a `GameHistory` with chronological `HistoryEntry` records. The entry version marks the resulting snapshot. A null actor represents a table event. History is a public log, separate from the server's private training data.

```json
{
  "gameId": "game-73",
  "version": 13,
  "entries": [
    { "version": 11, "actor": null, "description": "New round" },
    { "version": 12, "actor": "Opponent", "description": "Attacked with 10♦" },
    { "version": 13, "actor": "You", "description": "Defended with J♦" }
  ]
}
```

## Updates and failures

- `SubscribeToGameEventsAsync(gameId, afterVersion, token)` polls the state endpoint every 850 ms during opponent turns. It skips unchanged or older versions and rejects a different game ID. One request runs at a time. The session stops watching on the player's turn, completion, cancellation or failure.
- A future WebSocket adapter can use `/api/games/{gameId}/events` with full snapshots. The current client only uses REST.
- Respond with HTTP 409 for a stale version or a move that is no longer available. Reject bad requests with 400 or 422 and unknown games with 404. The client handles status codes without displaying raw server error bodies.
- A failed or cancelled action may have reached the server. The client locks further submissions until a fresh GET confirms the position. It never automatically resends a POST. An equal version can confirm a refresh, while an action response must advance the version.
- History and analysis must match the displayed game ID and version. Late responses are discarded. A client disconnected during an opponent turn can use **Odśwież** to restart the subscription.
