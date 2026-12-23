using System.Text.Json;
using KnowledgeSystem.Ai.Providers.Abstractions;
using Subordinate.Core;
using Subordinate.Core.Configuration;
using Subordinate.Core.Json;
using Subordinate.Core.Running;
using Subordinate.Core.Sessions;

namespace Subordinate.Tests;

[Collection("cli")]
public class NoToolsTests
{
    [Fact]
    public async Task SendsNoToolsAndNeverRunsAHallucinatedCall()
    {
        using var harness = CreateHarness();
        var provider = new ScriptedProvider(
            SessionHarness.ShellCalls(("call_1", "ls")),
            SessionHarness.Text(ChatRole.Assistant, "Four."));

        var (outcome, record) = await harness.RunAsync(provider);

        Assert.Equal(SessionStates.Finished, outcome.State);
        Assert.Equal("Four.", record.FinalText);
        Assert.Equal(0, record.PendingCount);
        Assert.Empty(harness.Executor.Commands);
        Assert.Equal(2, provider.FullRequests.Count);
        Assert.All(provider.FullRequests, request => Assert.True(request.Tools == null || request.Tools.Count == 0));
    }

    [Fact]
    public async Task ForcedFinalTurnSendsNoToolChoice()
    {
        using var harness = CreateHarness();
        var provider = new ScriptedProvider(
            SessionHarness.ShellCalls(("call_1", "ls")),
            SessionHarness.Text(ChatRole.Assistant, "Four."));

        var (outcome, record) = await harness.RunAsync(provider, new RunLimits { MaxModelCalls = 1, MaxDuration = TimeSpan.FromMinutes(1) });

        Assert.Equal(SessionStates.Finished, outcome.State);
        Assert.True(record.CurrentRun!.FinalTurnForced);
        Assert.Null(provider.FullRequests[^1].ToolChoice);
    }

    [Fact]
    public async Task ResumeKeepsTheSessionWithoutTools()
    {
        using var harness = CreateHarness();
        await harness.RunAsync(new ScriptedProvider(SessionHarness.Text(ChatRole.Assistant, "Four.")));
        harness.Update(record => record.QueuedMessage = "And plus one?");
        var provider = new ScriptedProvider(SessionHarness.Text(ChatRole.Assistant, "Five."));

        var (outcome, record) = await harness.RunAsync(provider);

        Assert.Equal(SessionStates.Finished, outcome.State);
        Assert.Equal("Five.", record.FinalText);
        Assert.True(provider.FullRequests[0].Tools == null || provider.FullRequests[0].Tools!.Count == 0);
    }

    [Theory]
    [InlineData("--policy", "readonly")]
    [InlineData("--shell", "bash")]
    [InlineData("--shell-timeout", "30")]
    public async Task RejectsToolOptions(string option, string value)
    {
        using var harness = new CliHarness();

        var exitCode = await Program.Main(["start", "--name", "plain", "--workdir", harness.CreateWorkdir(), "--no-tools", option, value, "--prompt", "Hi."]);

        Assert.Equal(ErrorCode.InvalidArguments.ToExitCode(), exitCode);
    }

    [Fact]
    public async Task StartDoesNotLocateAShell()
    {
        using var harness = new CliHarness();
        WriteConfigWithoutAUsableShell(harness);
        var workdir = harness.CreateWorkdir();

        var exitCode = await Program.Main(["start", "--name", "plain", "--workdir", workdir, "--no-tools", "--system-prompt", "Be brief.", "--prompt", "Hi.", "--wait"]);

        Assert.Equal(ErrorCode.RunFailed.ToExitCode(), exitCode);
        var store = new SessionStore(harness.Home);
        var paths = store.PathsFor(workdir, "plain");
        var record = store.Load(paths);
        Assert.True(record.NoTools);
        Assert.Empty(record.Policy);
        Assert.Equal("none", record.Shell.Kind);
        var systemPrompt = store.LoadTranscript(paths, record.Transcript)[0].GetText();
        Assert.StartsWith(SubordinateAgent.NoToolsBasePrompt, systemPrompt);
        Assert.EndsWith("Be brief.", systemPrompt);
    }

    [Fact]
    public async Task StartWithToolsStillRequiresAUsableShell()
    {
        using var harness = new CliHarness();
        WriteConfigWithoutAUsableShell(harness);

        var exitCode = await Program.Main(["start", "--name", "tools", "--workdir", harness.CreateWorkdir(), "--policy", "readonly", "--prompt", "Hi.", "--wait"]);

        Assert.Equal(ErrorCode.ShellUnavailable.ToExitCode(), exitCode);
    }

    [Fact]
    public void GeneratedSessionJsonMatchesReflectionJson()
    {
        using var harness = new SessionHarness();
        harness.Update(record =>
        {
            record.QueuedMessage = "Quotes \" and umlauts \u00e4 <tag>";
            record.Runs.Add(new RunRecord { RunId = "0001", Kind = "start", State = SessionStates.Finished });
            record.Pending.Add(new PendingRecord { Id = "0123456789", CallId = "call_1", Decision = new DecisionRecord(), Execution = new ExecutionRecord { Images = ["a.png"] } });
            record.Inflight = new InflightRecord { Frames = [new InflightFrameRecord { CallId = "call_1" }] };
            record.Compaction = new CompactionRecord();
        });
        var record = harness.Load();

        Assert.Equal(JsonSerializer.Serialize(record, SessionStore.RecordJsonOptions), File.ReadAllText(harness.Paths.RecordFile));
    }

    [Fact]
    public void GeneratedConfigJsonMatchesReflectionJson()
    {
        var template = SubordinateConfig.CreateTemplate();
        var config = JsonSerializer.Deserialize<SubordinateConfig>(template, SubordinateConfig.JsonOptions);

        Assert.Equal(JsonSerializer.Serialize(config, SubordinateConfig.JsonOptions).ReplaceLineEndings("\n"), template);
    }

    private static SessionHarness CreateHarness()
    {
        var harness = new SessionHarness();
        harness.Update(record =>
        {
            record.NoTools = true;
            record.Policy = [];
            record.Shell = new ShellRecord { Kind = "none", Dialect = "none" };
        });
        return harness;
    }

    private static void WriteConfigWithoutAUsableShell(CliHarness harness)
    {
        harness.WriteConfig("""
            {
              "providers": { "dead": { "endpoint": "http://127.0.0.1:9/v1", "api_key": "test" } },
              "models": { "dead": { "provider": "dead", "model": "test-model" } },
              "default_model": "dead",
              "shells": { "bash": "/missing/bash.exe" },
              "monitor": { "enabled": false }
            }
            """);
    }
}
