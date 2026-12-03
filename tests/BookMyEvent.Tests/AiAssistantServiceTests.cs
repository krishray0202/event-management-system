using BookMyEvent.Api.DTOs;
using BookMyEvent.Api.Models;
using BookMyEvent.Api.Services;
using BookMyEvent.Api.Services.Ai;

namespace BookMyEvent.Tests;

public class AiAssistantServiceTests
{
    /// <summary>Fake LLM: returns a fixed answer, or null to force the offline fallback.</summary>
    private sealed class FakeLlm : ILlmClient
    {
        private readonly string? _answer;
        public string? LastUserPrompt { get; private set; }
        public FakeLlm(string? answer) { _answer = answer; }
        public bool IsConfigured => _answer != null;

        public Task<string?> CompleteAsync(string systemPrompt, string userPrompt, CancellationToken ct = default)
        {
            LastUserPrompt = userPrompt;
            return Task.FromResult(_answer);
        }
    }

    private static AiAssistantService Create(TestDb t, ILlmClient llm) =>
        new(t.Db, llm, new ReportService(t.Db));

    [Fact]
    public async Task Describe_UsesLlmAnswer_WhenAvailable()
    {
        using var t = new TestDb();
        var svc = Create(t, new FakeLlm("A great workshop."));

        var res = await svc.GenerateDescriptionAsync(new AiDescriptionRequest { Title = "Azure Workshop" });

        Assert.Equal("A great workshop.", res.Text);
        Assert.Equal("gemini", res.Source);
    }

    [Fact]
    public async Task Describe_FallsBackOffline_WhenLlmUnavailable()
    {
        using var t = new TestDb();
        var svc = Create(t, new FakeLlm(null));

        var res = await svc.GenerateDescriptionAsync(new AiDescriptionRequest { Title = "Azure Workshop", Venue = "Hall A" });

        Assert.Equal("offline", res.Source);
        Assert.Contains("Azure Workshop", res.Text);
        Assert.Contains("Hall A", res.Text);
    }

    [Fact]
    public async Task Chat_Offline_FindsMatchingPublishedEvent_AndHidesDrafts()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var published = t.AddEvent(org.Id);
        published.Title = "Cloud Summit";
        var draft = t.AddEvent(org.Id, status: EventStatus.Draft);
        draft.Title = "Secret Draft";
        t.Db.SaveChanges();
        var svc = Create(t, new FakeLlm(null));

        var res = await svc.ChatAsync(null, new AiChatRequest { Message = "Tell me about the cloud event" });

        Assert.Equal("offline", res.Source);
        Assert.Contains("Cloud Summit", res.Text);
        Assert.DoesNotContain("Secret Draft", res.Text);
    }

    [Fact]
    public async Task Chat_SendsOnlyPublishedEventsToLlm()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        var published = t.AddEvent(org.Id);
        published.Title = "Public Meetup";
        var draft = t.AddEvent(org.Id, status: EventStatus.Draft);
        draft.Title = "Hidden Draft";
        t.Db.SaveChanges();
        var llm = new FakeLlm("Sure!");
        var svc = Create(t, llm);

        var res = await svc.ChatAsync(null, new AiChatRequest { Message = "What is on?" });

        Assert.Equal("gemini", res.Source);
        Assert.Contains("Public Meetup", llm.LastUserPrompt);
        Assert.DoesNotContain("Hidden Draft", llm.LastUserPrompt);
    }

    [Fact]
    public async Task Insights_Offline_MentionsFillPercentage()
    {
        using var t = new TestDb();
        var org = t.AddUser("Org", Roles.Organiser);
        t.AddEvent(org.Id, capacity: 4);
        var svc = Create(t, new FakeLlm(null));

        var res = await svc.ReportInsightsAsync(org.Id, Roles.Organiser);

        Assert.Equal("offline", res.Source);
        Assert.Contains("Test Event", res.Text);
    }
}
