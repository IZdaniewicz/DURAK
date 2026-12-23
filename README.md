# Durak

A two-player Durak game for Windows, Android and iOS, built with .NET 10 MAUI Blazor Hybrid. The default configuration plays offline against a local opponent from the first shuffled deal through the final result. An optional REST adapter connects the same table to an independent Python service.

## Try the client

1. Install the .NET 10 SDK. On Windows, install the .NET MAUI workload in Visual Studio and use the Windows Machine target. On macOS, install the MAUI workload and configure Xcode for iOS. Android builds need a JDK and Android SDK with platform 36 and build tools 36.0.0.
2. Open `Durak.slnx` and set `Durak.Maui` as the startup project. Select a target device or emulator and run. The project includes Android on every build host, Windows on Windows, and iOS on macOS.
3. The app opens directly on a shuffled 52-card table with transfers enabled. **Nowa gra** changes the deck and variant. **Rewanż** deals again with the same settings. The interface is in Polish.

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

## Game settings

| Setting | Choices |
| --- | --- |
| Deck | 52 cards, or a 26-card house deck with 9 through ace in each suit plus two eights of different randomly chosen suits |
| Variant | **Klasyczny** for throw-in Durak, **Przesuwany** for transfers before the first cover |
| Local opponent | Atlas, a fixed policy using its own legal moves. No network, checkpoint or training required. |
| Remote modes | Play, Learning and Research with the models supplied by the backend |

The game keeps the bottom trump visible until it is drawn. Hands are grouped by suit with ascending ranks and trumps last. Legal moves have no visual hints. Mouse, touch, stylus and tap selection use the same server or engine action IDs.

## Connect FastAPI

Edit [clientsettings.json](src/Durak.Maui/clientsettings.json) and rebuild the host.

```json
{
  "useMock": false,
  "baseAddress": "https://game.example.org/"
}
```

Use a URL reachable from the target with a certificate it trusts. The Android emulator can address the development host through `10.0.2.2`. On a phone, `localhost` points to the phone. The client preserves a reverse proxy path prefix and appends `api/...` to the base address. Keep credentials out of the bundled settings file.

The [API contract](API_CONTRACT.md) defines the JSON expected from FastAPI. The HTTP client polls during opponent turns. If the connection drops, **Odśwież** fetches a current snapshot. The client never retries a move automatically.

## Project map

| Project | Start here |
| --- | --- |
| [Durak.Maui](src/Durak.Maui) | `MauiProgram.cs` chooses the adapter. `MainPage.xaml` hosts the WebView. |
| [Durak.UI](src/Durak.UI) | `Pages/GamePage.razor` composes the table, setup, history and analysis. |
| [Durak.Application](src/Durak.Application) | `Contracts.cs`, `IDurakApiClient.cs` and `GameSession.cs` define the client boundary. |
| [Durak.Engine](src/Durak.Engine) | Shuffled decks, exchanges, settlement, draw order and the local opponent. |
| [Durak.Infrastructure](src/Durak.Infrastructure) | REST transport, generated JSON metadata, polling and the offline API adapter. |
| [Durak.Tests](tests/Durak.Tests) | xUnit tests for local games, gesture mapping, sessions and REST calls. |

See [Architecture](ARCHITECTURE.md) for state transitions, design decisions and web reuse.
