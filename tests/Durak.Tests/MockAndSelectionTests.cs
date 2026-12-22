using Durak.Application;
using Durak.Infrastructure;
using Durak.UI.State;

namespace Durak.Tests;

public sealed class MockAndSelectionTests
{
    [Fact]
    public async Task SelectionUsesServerIdentifiersAndAlwaysIncludesCardlessActions()
    {
        var api = new MockDurakApiClient();
        GameState state = await api.CreateGameAsync(new(GameMode.Play, "atlas-42"), default);
        var selection = new HandSelection();
        Assert.Equal("take", selection.ActionsFor(state).Single().Id);
        selection.Toggle("jd");
        Assert.Equal(["d2", "take"], selection.ActionsFor(state).Select(a => a.Id));
        Assert.Null(selection.SingleActionFor(state, "left"));
        Assert.Equal("d2", selection.SingleActionFor(state, "right")!.Id);
        selection.Toggle("jd");
        Assert.Null(selection.CardId);
    }

    [Fact]
    public void AmbiguousDropRequiresAnExplicitChoice()
    {
        GameState state = TestTransport.Snapshot;
        var selection = new HandSelection();
        selection.Select("c");
        var second = state.LegalActions[0] with { Id = "alternative" };
        Assert.Null(selection.SingleActionFor(state with { LegalActions = [.. state.LegalActions, second] }, null));
    }

    [Theory]
    [InlineData(GameMode.Research)]
    [InlineData(GameMode.Learning)]
    [InlineData(GameMode.Play)]
    public async Task MockReturnsVersionedResponsesForTheSelectedCheckpoint(GameMode mode)
    {
        var api = new MockDurakApiClient();
        AiModel model = (await api.GetAvailableModelsAsync(default)).Last();
        GameState state = await api.CreateGameAsync(new(mode, model.Id), default);
        Assert.Equal(mode, state.Mode);
        Assert.Equal(model.Id, state.ModelId);
        LegalActions legal = await api.GetLegalActionsAsync(state.GameId, default);
        AiAnalysis analysis = await api.GetAiAnalysisAsync(state.GameId, default);
        Assert.Equal(legal.Version, analysis.Version);
        Assert.All(analysis.Alternatives, m => Assert.Contains(legal.Actions, action => action.Id == m.ActionId));
        GameState next = await api.ExecuteActionAsync(state.GameId, new("d1", 1), default);
        Assert.Equal(Player.Opponent, next.CurrentPlayer);
        Assert.Empty(next.LegalActions);
        Assert.Equal("9h", next.Table[1].Defense!.Id);
        GameHistory history = await api.GetGameHistoryAsync(state.GameId, default);
        Assert.Equal(next.Version, history.Entries.Last().Version);
        await Assert.ThrowsAsync<StateConflictException>(() => api.ExecuteActionAsync(state.GameId, new("d1", 1), default));
    }
}
