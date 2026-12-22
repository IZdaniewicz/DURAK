using System.Net;
using System.Net.Http.Json;
using Durak.Application;
using Durak.Infrastructure;

namespace Durak.Tests;

internal sealed class TestTransport : HttpMessageHandler
{
    private readonly Queue<Func<CancellationToken, Task<HttpResponseMessage>>> _responses = new();
    public List<(HttpMethod Method, string Path, string? Body)> Requests { get; } = [];

    public HttpClient CreateClient() => new(this) { BaseAddress = new Uri("https://durak.test/") };

    public void Respond(GameState state) => Respond(new HttpResponseMessage
    {
        Content = JsonContent.Create(state, ApiJson.Default.GameState)
    });

    public void Respond(HttpResponseMessage response) => Respond(_ => Task.FromResult(response));
    public void Respond(Func<CancellationToken, Task<HttpResponseMessage>> handler) => _responses.Enqueue(handler);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        string? body = request.Content is null ? null : await request.Content.ReadAsStringAsync(token);
        Requests.Add((request.Method, request.RequestUri!.AbsolutePath, body));
        return await _responses.Dequeue()(token);
    }

    public static GameState Snapshot => new("demo", 8, GameMode.Play, "v1",
        [new("c", "Q", Suit.Clubs)], 3, [], Suit.Hearts, null, 0,
        Player.You, GamePhase.Attack, [new("pick", ActionKind.Attack, "Play", "c", null)], null);
}
