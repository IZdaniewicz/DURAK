# Durak

A .NET 10 MAUI Blazor Hybrid client for a two-player Durak environment. The app opens on a playable mock position and needs no server to run the preview. The Python service owns the game, its private information and the AI.

## Try the client

1. Install the .NET 10 SDK. On Windows, install the .NET MAUI workload in Visual Studio and use the Windows Machine target. On macOS, install the MAUI workload and configure Xcode for iOS. Android builds need a JDK and Android SDK with platform 36 and build tools 36.0.0.
2. Open `Durak.slnx` and set `Durak.Maui` as the startup project. Select a target device or emulator and run. The project includes Android on every build host, Windows on Windows, and iOS on macOS.
3. Select the highlighted **J♦** and press **Defend with J♦**, tap the highlighted table target or drag the jack onto the ten of diamonds. Open **History** while the opponent is thinking. On narrow screens the clock icon opens history and the plus opens game setup.

From the repository root, install the workloads and build for your host.

```sh
dotnet workload restore Durak.slnx
dotnet build Durak.slnx
```

| Target | Launch command |
| --- | --- |
| Windows | `dotnet run --project src/Durak.Maui -f net10.0-windows10.0.19041.0` |
| Android with a running emulator or connected device | `dotnet build src/Durak.Maui -t:Run -f net10.0-android` |
| iOS simulator on Apple silicon | `dotnet build src/Durak.Maui -t:Run -f net10.0-ios -p:RuntimeIdentifier=iossimulator-arm64` |

For an Intel Mac use `iossimulator-x64`. A physical iOS device needs signing. On Linux, install `maui-android` for the Android target. The test project and the Razor library can run or build with just the .NET SDK.

```sh
dotnet test tests/Durak.Tests
dotnet build src/Durak.UI
```

## What the preview does

The mock is a short sequence of canned positions. The first opponent update jumps from a mid-game defense to an endgame, recorded in history. Try both taking the cards and defending. Starting a new game replaces the current mock session, including its in-memory history. All checkpoint names, moves and estimates in the preview are examples.

**New game** lets you select a checkpoint and one of three modes.

| Mode | Behavior |
| --- | --- |
| Play | Requests a game against the chosen frozen checkpoint. The first listed model is used at launch. |
| Learning | Requests server-side trajectory recording. The mock keeps only a visible event history in memory. |
| Research | Adds the Analysis button. Open it for action probabilities, position value and signed feature contributions when provided. |

## Connect FastAPI

Edit [clientsettings.json](src/Durak.Maui/clientsettings.json) and rebuild the host.

```json
{
  "useMock": false,
  "baseAddress": "https://game.example.org/"
}
```

Use a URL reachable from the target with a certificate it trusts. The Android emulator can address the development host through `10.0.2.2`. On a phone, `localhost` points to the phone. The client preserves a reverse proxy path prefix and appends `api/...` to the base address. Keep credentials out of the bundled settings file.

The [API contract](API_CONTRACT.md) defines the JSON expected from FastAPI. The client polls during opponent turns. If the connection drops, **Refresh** fetches a current snapshot. The client never retries a move automatically.

## Project map

| Project | Start here |
| --- | --- |
| [Durak.Maui](src/Durak.Maui) | `MauiProgram.cs` chooses the adapter. `MainPage.xaml` hosts the WebView. |
| [Durak.UI](src/Durak.UI) | `Pages/GamePage.razor` composes the table, setup, history and analysis. |
| [Durak.Application](src/Durak.Application) | `Contracts.cs`, `IDurakApiClient.cs` and `GameSession.cs` define the client boundary. |
| [Durak.Infrastructure](src/Durak.Infrastructure) | HTTP, generated JSON metadata, polling and demo fixtures. |
| [Durak.Tests](tests/Durak.Tests) | xUnit tests with a controlled HTTP handler and the mock adapter. |

See [Architecture](ARCHITECTURE.md) for state transitions, design decisions and web reuse.
