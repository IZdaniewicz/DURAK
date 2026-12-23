using System.Net;
using System.Text.Json;
using Durak.Application;
using Durak.Infrastructure;
using static Durak.Tests.TestTransport;

namespace Durak.Tests;

public sealed class HttpDurakApiClientTests
{
    [Fact]
    public async Task EveryEndpointUsesTheDocumentedVerbAndShape()
    {
        var handler = new TestTransport();
        using HttpClient http = handler.CreateClient();
        var api = new HttpDurakApiClient(http);
        handler.Respond(Snapshot);
        handler.Respond(Snapshot);
        handler.Respond(Json("""{"gameId":"demo","version":8,"actions":[]}"""));
        handler.Respond(Snapshot with { Version = 9 });
        handler.Respond(Json("""{"gameId":"demo","version":9,"stateValue":0.1,"alternatives":[],"attributions":[]}"""));
        handler.Respond(Json("""[{"id":"v1","name":"Atlas","checkpoint":"042"}]"""));
        handler.Respond(Json("""{"gameId":"demo","version":9,"entries":[]}"""));

        await api.CreateGameAsync(new(GameMode.Learning, "v1"), default);
        GameState state = await api.GetGameStateAsync("demo", default);
        Assert.Equal(Suit.Clubs, state.Hand.Single().Suit);
        await api.GetLegalActionsAsync("demo", default);
        await api.ExecuteActionAsync("demo", new("pick", 8), default);
        await api.GetAiAnalysisAsync("demo", default);
        await api.GetAvailableModelsAsync(default);
        await api.GetGameHistoryAsync("demo", default);

        Assert.Equal([
            "POST /api/games", "GET /api/games/demo", "GET /api/games/demo/actions",
            "POST /api/games/demo/actions", "GET /api/games/demo/analysis",
            "GET /api/models", "GET /api/games/demo/history"
        ], handler.Requests.Select(r => $"{r.Method} {r.Path}"));
        Assert.Equal("""{"mode":"Learning","modelId":"v1","deckSize":52,"allowTransfers":true}""", handler.Requests[0].Body);
        Assert.Equal("""{"actionId":"pick","expectedVersion":8}""", handler.Requests[3].Body);
        Assert.All(handler.Requests.Where(r => r.Method == HttpMethod.Get), r => Assert.Null(r.Body));
    }

    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("not json")]
    public async Task InvalidResponseHasAnActionableError(string json)
    {
        var handler = new TestTransport();
        using HttpClient http = handler.CreateClient();
        handler.Respond(Json(json));
        await Assert.ThrowsAsync<DurakApiException>(() => new HttpDurakApiClient(http).GetGameStateAsync("demo", default));
    }

    [Fact]
    public async Task DuplicateActionKeysAreRejectedBeforeRendering()
    {
        var handler = new TestTransport();
        using HttpClient http = handler.CreateClient();
        var action = Snapshot.LegalActions[0];
        handler.Respond(Snapshot with { LegalActions = [action, action] });
        await Assert.ThrowsAsync<DurakApiException>(() => new HttpDurakApiClient(http).GetGameStateAsync("demo", default));
    }

    [Fact]
    public async Task ConnectionFailureIsReportedWithoutRetryingThePost()
    {
        var handler = new TestTransport();
        using HttpClient http = handler.CreateClient();
        handler.Respond(_ => throw new HttpRequestException("offline"));
        await Assert.ThrowsAsync<DurakApiException>(() =>
            new HttpDurakApiClient(http).ExecuteActionAsync("demo", new("pick", 8), default));
        Assert.Single(handler.Requests);
    }

    [Fact]
    public async Task TimeoutIsDistinguishedFromUserCancellation()
    {
        var handler = new TestTransport();
        using HttpClient http = handler.CreateClient();
        handler.Respond(_ => throw new TaskCanceledException());
        var error = await Assert.ThrowsAsync<DurakApiException>(() =>
            new HttpDurakApiClient(http).GetAvailableModelsAsync(default));
        Assert.IsType<TaskCanceledException>(error.InnerException);
    }

    [Fact]
    public async Task BaseUrlPreservesPrefixAndEscapesIds()
    {
        var handler = new TestTransport();
        using HttpClient http = handler.CreateClient();
        http.BaseAddress = new ClientSettings(false, "https://example.test/service").GetBaseUri();
        handler.Respond(Snapshot);
        await new HttpDurakApiClient(http).GetGameStateAsync("match 2", default);
        Assert.Equal("/service/api/games/match%202", handler.Requests.Single().Path);
    }

    [Fact]
    public void StateContractContainsVisibleInformationOnly()
    {
        string json = JsonSerializer.Serialize(Snapshot, ApiJson.Default.GameState);
        Assert.DoesNotContain("opponentHand", json);
        Assert.DoesNotContain("deckOrder", json);
        Assert.Contains("opponentCardCount", json);
        Assert.Contains("deckCount", json);
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };
}
