using KnowledgeSystem.Ai.Providers.Abstractions;
using Subordinate.Core.Monitoring;
using Subordinate.Core.Output;
using Subordinate.Core.Sessions;
using Subordinate.Tui.Data;
using Subordinate.Tui.Interface;
using Subordinate.Tui.Live;
using Terminal.Gui.App;
using Terminal.Gui.Drawing;
using Terminal.Gui.Drivers;
using Terminal.Gui.Input;
using Terminal.Gui.Testing;
using Terminal.Gui.Time;

namespace Subordinate.Tests;

[Collection("monitor")]
public class MonitorWindowTests
{
    static MonitorWindowTests()
    {
        Environment.SetEnvironmentVariable("DisableRealDriverIO", "1");
    }

    [Fact]
    public void TheListShowsTheHeaderAndRunningSessionFirst()
    {
        using var harness = new WindowHarness();
        var now = DateTimeOffset.UtcNow;
        harness.Data.CreateRunningSession("running-one", now.AddSeconds(-30));
        harness.Data.CreateSession("approval-one", SessionStates.AwaitingApproval, now.AddMinutes(-5));
        harness.Data.CreateSession("finished-one", SessionStates.Finished, now.AddMinutes(-10));
        harness.Refresh();

        var screen = harness.Screen;

        Assert.Contains("state", screen);
        Assert.Contains("running-one", screen);
        Assert.Contains("approval-one", screen);
        Assert.Contains("finished-one", screen);
        Assert.True(
            screen.IndexOf("running-one", StringComparison.Ordinal) < screen.IndexOf("approval-one", StringComparison.Ordinal),
            "The running session should be listed before the approval session.");
        Assert.True(
            screen.IndexOf("approval-one", StringComparison.Ordinal) < screen.IndexOf("finished-one", StringComparison.Ordinal),
            "The approval session should be listed before the finished session.");
    }

    [Fact]
    public void AnEmptyHomeShowsAHint()
    {
        using var harness = new WindowHarness();

        harness.Refresh();

        Assert.Contains("No sessions in", harness.Screen);
    }

    [Fact]
    public void EnterOpensTheSecondSession()
    {
        using var harness = new WindowHarness();
        var now = DateTimeOffset.UtcNow;
        harness.Data.CreateRunningSession("alpha", now.AddSeconds(-30));
        harness.Data.CreateSession("beta", SessionStates.Finished, now.AddMinutes(-2), "Do the beta task.");
        harness.Data.CreateSession("gamma", SessionStates.Finished, now.AddMinutes(-4), "Do the gamma task.");
        harness.Refresh();

        harness.Key(Key.CursorDown);
        harness.Key(Key.Enter);
        harness.WaitForScreen(screen => screen.Contains("Do the beta task.", StringComparison.Ordinal), "The beta task should appear in the detail view");

        var screen = harness.Screen;
        Assert.True(harness.Controller.DetailOpen);
        Assert.Contains("beta  finished", screen);
        Assert.Contains("turns", screen);
    }

    [Fact]
    public void TheSelectionSurvivesARefresh()
    {
        using var harness = new WindowHarness();
        var now = DateTimeOffset.UtcNow;
        harness.Data.CreateRunningSession("alpha", now.AddSeconds(-30));
        harness.Data.CreateSession("beta", SessionStates.Finished, now.AddMinutes(-2), "Do the beta task.");
        harness.Data.CreateSession("gamma", SessionStates.Finished, now.AddMinutes(-4), "Do the gamma task.");
        harness.Refresh();

        harness.Key(Key.CursorDown);
        harness.Key(Key.CursorDown);
        harness.Refresh();
        harness.Refresh();

        Assert.Equal(2, harness.View.List.SelectedItem);

        harness.Key(Key.Enter);
        harness.WaitForScreen(screen => screen.Contains("Do the gamma task.", StringComparison.Ordinal), "The gamma task should appear in the detail view");
    }

    [Fact]
    public void EscapeReturnsToTheListAndThenQuits()
    {
        using var harness = new WindowHarness();
        harness.Data.CreateSession("escape", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Refresh();
        harness.OpenFirst();
        Assert.True(harness.Controller.DetailOpen);

        harness.Key(Key.Esc);

        Assert.False(harness.Controller.DetailOpen);
        Assert.False(harness.View.Window.StopRequested);

        harness.Key(Key.Esc);

        Assert.True(harness.View.Window.StopRequested);
    }

    [Fact]
    public void QReturnsToTheList()
    {
        using var harness = new WindowHarness();
        harness.Data.CreateSession("q-session", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Refresh();
        harness.OpenFirst();
        Assert.True(harness.View.DetailList.HasFocus);

        harness.Key(Key.Q);

        Assert.False(harness.Controller.DetailOpen);
        Assert.False(harness.View.Window.StopRequested);
    }

    [Fact]
    public void TheDefaultListHidesFinishedAndStoppedSessionsUntilA()
    {
        using var harness = new WindowHarness(false);
        var now = DateTimeOffset.UtcNow;
        harness.Data.CreateRunningSession("running-one", now.AddSeconds(-30));
        harness.Data.CreateSession("approval-one", SessionStates.AwaitingApproval, now.AddMinutes(-1));
        harness.Data.CreateSession("limit-one", SessionStates.LimitReached, now.AddDays(-2));
        harness.Data.CreateSession("interrupted-one", SessionStates.Interrupted, now.AddDays(-2));
        harness.Data.CreateSession("failed-one", SessionStates.Failed, now.AddDays(-2));
        harness.Data.CreateSession("finished-one", SessionStates.Finished, now.AddMinutes(-1));
        harness.Data.CreateSession("stopped-one", SessionStates.Stopped, now.AddMinutes(-1));
        harness.Refresh();

        var screen = harness.Screen;
        Assert.Contains("running-one", screen);
        Assert.Contains("approval-one", screen);
        Assert.Contains("limit-one", screen);
        Assert.Contains("interrupted-one", screen);
        Assert.Contains("failed-one", screen);
        Assert.DoesNotContain("finished-one", screen);
        Assert.DoesNotContain("stopped-one", screen);

        harness.Key(Key.A);

        Assert.Contains("finished-one", harness.Screen);
        Assert.Contains("stopped-one", harness.Screen);
    }

    [Fact]
    public void TheAllOptionShowsFinishedAndStoppedSessions()
    {
        using var harness = new WindowHarness(true);
        harness.Data.CreateSession("finished-one", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Data.CreateSession("stopped-one", SessionStates.Stopped, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Refresh();

        Assert.Contains("finished-one", harness.Screen);
        Assert.Contains("stopped-one", harness.Screen);
    }

    [Fact]
    public void LiveReasoningAppearsInTheRowAndTheDetail()
    {
        using var harness = new WindowHarness();
        var now = DateTimeOffset.UtcNow;
        var paths = harness.Data.CreateRunningSession("live-one", now.AddSeconds(-30));
        harness.Refresh();
        harness.Registry.Apply(paths.Directory, new MonitorHello(paths.Directory, "live-one", harness.Data.Workdir, "run-1", "start", 1234, "test", "scripted", now.AddSeconds(-30)), true);
        harness.Registry.Apply(paths.Directory, new MonitorTurnStarted(1, now), true);
        harness.Registry.Apply(paths.Directory, new MonitorReasoningDelta("Checking the build output carefully."), true);
        harness.Refresh();

        Assert.Contains("thinking", harness.Screen);

        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("Checking the build output", StringComparison.Ordinal), "The live reasoning tail should appear in the detail view");
    }

    [Fact]
    public void FollowModeTracksTheLastLineUntilTheUserMovesUp()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateSession("follow", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), "Follow this task.");
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("Follow this task.", StringComparison.Ordinal), "The task should load");
        Assert.Equal(harness.View.DetailLines.Count - 1, harness.View.DetailList.SelectedItem);

        harness.Data.AppendMessages(paths, Assistant("First answer."));
        harness.WaitForScreen(screen => screen.Contains("First answer.", StringComparison.Ordinal), "The first answer should load");
        Assert.Equal(harness.View.DetailLines.Count - 1, harness.View.DetailList.SelectedItem);

        harness.Key(Key.CursorUp);
        harness.Refresh();
        var selected = harness.View.DetailList.SelectedItem;
        Assert.True(selected < harness.View.DetailLines.Count - 1, "Moving up should leave follow mode.");

        harness.Data.AppendMessages(paths, Assistant("Second answer."));
        harness.WaitForScreen(screen => screen.Contains("Second answer.", StringComparison.Ordinal), "The second answer should load");
        Assert.Equal(selected, harness.View.DetailList.SelectedItem);

        harness.Key(Key.End);
        harness.Refresh();
        Assert.Equal(harness.View.DetailLines.Count - 1, harness.View.DetailList.SelectedItem);

        harness.Data.AppendMessages(paths, Assistant("Third answer."));
        harness.WaitForScreen(screen => screen.Contains("Third answer.", StringComparison.Ordinal), "The third answer should load");
        Assert.Equal(harness.View.DetailLines.Count - 1, harness.View.DetailList.SelectedItem);
    }

    [Fact]
    public void ScrollingTheViewAwayFromTheEndIsNotUndone()
    {
        using var harness = new WindowHarness();
        var task = string.Join("\n", Enumerable.Range(1, 80).Select(index => "task line " + index));
        var paths = harness.Data.CreateSession("wheel", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), task);
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("task line 80", StringComparison.Ordinal), "The end of the task should be visible");
        var list = harness.View.DetailList;

        list.Viewport = list.Viewport with { Y = 0 };
        harness.Refresh();
        harness.Refresh();

        Assert.Equal(0, list.Viewport.Y);
        Assert.Contains("task line 1", harness.Screen);

        harness.Data.AppendMessages(paths, Assistant("Arrived while scrolled up."));
        harness.Refresh();
        Thread.Sleep(200);
        harness.Refresh();
        Assert.Equal(0, list.Viewport.Y);

        list.Viewport = list.Viewport with { Y = harness.View.DetailLines.Count - list.Viewport.Height };
        harness.Data.AppendMessages(paths, Assistant("Arrived at the bottom."));
        harness.WaitForScreen(screen => screen.Contains("Arrived at the bottom.", StringComparison.Ordinal), "Following should resume at the end");
    }

    [Fact]
    public void FJumpsBackToTheEndAndKeepsFollowing()
    {
        using var harness = new WindowHarness();
        var task = string.Join("\n", Enumerable.Range(1, 80).Select(index => "task line " + index));
        var paths = harness.Data.CreateSession("follow-key", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), task);
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("task line 80", StringComparison.Ordinal), "The end of the task should be visible");

        harness.Key(Key.Home);
        harness.Refresh();
        Assert.Contains("task line 1", harness.Screen);

        harness.Key(Key.F);
        harness.Data.AppendMessages(paths, Assistant("After f."));
        harness.WaitForScreen(screen => screen.Contains("After f.", StringComparison.Ordinal), "Following should resume after f");
        Assert.Equal(harness.View.DetailLines.Count - 1, harness.View.DetailList.SelectedItem);
    }

    [Fact]
    public void ResizingToATinyTerminalDoesNotThrow()
    {
        using var harness = new WindowHarness();
        harness.Data.CreateSession("resize", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Refresh();

        harness.Draw(60, 20);
        harness.Controller.Refresh();
        harness.Draw(60, 20);
        harness.Draw(30, 10);
        harness.Controller.Refresh();
        harness.Draw(30, 10);

        Assert.Contains("state", harness.Screen);
    }

    [Fact]
    public void DeletingTheOpenSessionReturnsToTheListWithANotice()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateSession("doomed", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Refresh();
        harness.OpenFirst();
        Assert.True(harness.Controller.DetailOpen);

        Directory.Delete(paths.Directory, true);
        harness.Catalog.PollOnce();
        harness.Controller.Refresh();
        harness.Draw();

        Assert.False(harness.Controller.DetailOpen);
        Assert.Contains("session doomed was deleted", harness.Screen);
    }

    [Fact]
    public void DeletingTheOpenSessionAmongOthersReturnsToTheList()
    {
        using var harness = new WindowHarness();
        var now = DateTimeOffset.UtcNow;
        harness.Data.CreateSession("keeper", SessionStates.Finished, now.AddMinutes(-5), "Keep this task.");
        var paths = harness.Data.CreateSession("doomed", SessionStates.Finished, now.AddMinutes(-1), "Doomed task.");
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("Doomed task.", StringComparison.Ordinal), "The doomed task should load");

        Directory.Delete(paths.Directory, true);
        harness.Catalog.PollOnce();
        harness.Controller.Refresh();
        harness.Draw();

        Assert.False(harness.Controller.DetailOpen);
        Assert.Contains("session doomed was deleted", harness.Screen);
        Assert.Contains("keeper", harness.Screen);
    }

    [Fact]
    public void EscapeSequencesInTheTranscriptAreShownAsCaretNotation()
    {
        using var harness = new WindowHarness();
        harness.Data.CreateSession("escape-text", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), "Color \u001b[31mred\u001b[0m text.");
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("^[", StringComparison.Ordinal), "The escape should be shown as ^[");

        Assert.DoesNotContain('\u001b', harness.Screen);
    }

    [Fact]
    public void AppendedMessagesLayOutLikeAFullRebuild()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateSession("incremental", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), "Start the incremental task.");
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("Start the incremental task.", StringComparison.Ordinal), "The task should load");

        for (var index = 1; index <= 5; index++)
        {
            harness.Data.AppendMessages(paths, Assistant($"Answer {index} " + string.Join(" ", Enumerable.Repeat("words", 40))));
            harness.WaitForScreen(screen => screen.Contains("Answer " + index, StringComparison.Ordinal), $"Answer {index} should load");
        }

        var incremental = harness.View.DetailLines.ToList();
        harness.Key(Key.O);
        harness.Key(Key.O);
        harness.Refresh();

        Assert.Equal(incremental, harness.View.DetailLines.ToList());
    }

    [Fact]
    public void ResizingTheDetailViewRewrapsTheHistory()
    {
        using var harness = new WindowHarness();
        harness.Data.CreateSession("rewrap", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), string.Join(" ", Enumerable.Repeat("long", 60)));
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("long long", StringComparison.Ordinal), "The task should load");

        harness.Draw(60, 30);
        harness.Controller.Refresh();
        harness.Draw(60, 30);

        var width = harness.View.DetailList.Viewport.Width;
        Assert.True(width < 60, $"The detail list should be narrower than the terminal, got {width}.");
        Assert.All(harness.View.DetailLines, line => Assert.True(line.Length <= width, $"\"{line}\" is wider than {width}."));
    }

    [Fact]
    public void AnUnreadableTranscriptLineIsSkippedAndReported()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateSession("broken-line", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), "Task before the bad line.");
        harness.Data.AppendUnreadableLine(paths);
        harness.Data.AppendMessages(paths, Assistant("Answer after the bad line."));
        harness.Refresh();
        harness.OpenFirst();

        harness.WaitForScreen(screen => screen.Contains("Answer after the bad line.", StringComparison.Ordinal), "Messages after the bad line should load");
        Assert.Contains("1 transcript line could not be read", harness.Screen);
    }

    [Fact]
    public void MarkdownInTheHistoryIsDrawnWithStyles()
    {
        using var harness = new WindowHarness();
        harness.Data.CreateSession("markdown", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1), "Make **this** bold.");
        harness.Refresh();
        harness.OpenFirst();
        harness.WaitForScreen(screen => screen.Contains("Make this bold.", StringComparison.Ordinal), "The task should load without its markers");

        var (row, column) = harness.Find("Make this bold.");

        Assert.False(harness.StyleAt(row, column).HasFlag(TextStyle.Bold));
        Assert.True(harness.StyleAt(row, column + 5).HasFlag(TextStyle.Bold));
        Assert.False(harness.StyleAt(row, column + 10).HasFlag(TextStyle.Bold));
    }

    [Fact]
    public void ThreePressesCloseASessionThatIsNotRunning()
    {
        using var harness = new WindowHarness(false);
        var now = DateTimeOffset.UtcNow;
        var paths = harness.Data.CreateSession("stale", SessionStates.AwaitingApproval, now.AddMinutes(-5));
        var record = harness.Data.Store.Load(paths);
        var runId = harness.Data.Store.CreateRunDirectory(paths, 1, 10);
        record.Runs.Add(new RunRecord { RunId = runId, Kind = "start", StartedAt = now.AddMinutes(-6), EndedAt = now.AddMinutes(-5), State = SessionStates.AwaitingApproval });
        record.Pending.Add(new PendingRecord { Id = "0123456789", CallId = "call_1", Tool = "shell", Summary = "rm build.log", DeferralMessage = "PENDING APPROVAL 0123456789: rm build.log" });
        harness.Data.Store.Save(paths, record);
        harness.Refresh();
        Assert.Contains("^x^x^x close", harness.View.Footer.Text);

        harness.Key(Key.X.WithCtrl);
        Assert.Contains("Press ctrl+x 2 more times to close session stale", harness.Screen);
        harness.Key(Key.X.WithCtrl);
        Assert.Contains("Press ctrl+x again to close session stale", harness.Screen);
        Assert.Equal(SessionStates.AwaitingApproval, harness.Data.Store.Load(paths).State);

        harness.Key(Key.X.WithCtrl);
        Assert.Contains("closed session stale", harness.Screen);

        var after = harness.Data.Store.Load(paths);
        Assert.Equal(SessionStates.Finished, after.State);
        Assert.Equal(0, after.PendingCount);
        Assert.Contains("closed by the user", after.QueuedMessage, StringComparison.Ordinal);
        Assert.Contains("closed by the user", Assert.Single(after.Pending).Decision?.Reason, StringComparison.Ordinal);
        Assert.Contains("closed by the user", File.ReadAllText(RunArtifacts.TextFile(paths.RunDirectory(runId))), StringComparison.Ordinal);
        Assert.Contains("closed by the user", File.ReadAllText(RunArtifacts.StatusFile(paths.RunDirectory(runId))), StringComparison.Ordinal);
        harness.Refresh();
        Assert.Empty(harness.View.Rows);
    }

    [Fact]
    public void TwoPressesStopARunningSessionAndAThirdDoesNotCloseIt()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateRunningSession("busy", DateTimeOffset.UtcNow.AddSeconds(-30));
        harness.Refresh();
        Assert.Contains("^x^x stop", harness.View.Footer.Text);

        harness.Key(Key.X.WithCtrl);
        Assert.Contains("Press ctrl+x again to stop session busy", harness.Screen);
        Assert.False(File.Exists(paths.StopFile));
        harness.Key(Key.X.WithCtrl);
        Assert.Equal(StopRequesters.User, StopRequest.ReadRequester(paths));
        harness.Key(Key.X.WithCtrl);

        Assert.Equal(SessionStates.Running, harness.Data.Store.Load(paths).State);
    }

    [Fact]
    public void PressesStartOverWhenTheRunEndsBetweenThem()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateRunningSession("ending", DateTimeOffset.UtcNow.AddSeconds(-30));
        harness.Refresh();
        harness.Key(Key.X.WithCtrl);

        var record = harness.Data.Store.Load(paths);
        record.State = SessionStates.AwaitingApproval;
        harness.Data.Store.Save(paths, record);
        harness.Refresh();
        harness.Key(Key.X.WithCtrl);

        Assert.Contains("Press ctrl+x 2 more times to close session ending", harness.Screen);
        Assert.False(File.Exists(paths.StopFile));
        Assert.Equal(SessionStates.AwaitingApproval, harness.Data.Store.Load(paths).State);
    }

    [Fact]
    public void ClosingIsRefusedWhenTheSessionChangedOrIsLocked()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateSession("contested", SessionStates.AwaitingApproval, DateTimeOffset.UtcNow.AddMinutes(-5));
        harness.Refresh();

        using (var sessionLock = SessionLock.TryAcquire(paths))
        {
            Assert.NotNull(sessionLock);
            harness.PressClose();
            Assert.Contains("could not close session contested: The session is running.", harness.Screen);
        }

        harness.Data.Store.Save(paths, harness.Data.Store.Load(paths));
        harness.PressClose();

        Assert.Contains("could not close session contested: The session changed", harness.Screen);
        Assert.Equal(SessionStates.AwaitingApproval, harness.Data.Store.Load(paths).State);
    }

    [Fact]
    public void ClosingKeepsTheCursorPosition()
    {
        using var harness = new WindowHarness(false);
        var now = DateTimeOffset.UtcNow;

        for (var index = 0; index < 4; index++)
        {
            harness.Data.CreateSession("stale-" + index, SessionStates.AwaitingApproval, now.AddMinutes(-index - 1));
        }

        harness.Refresh();
        harness.Key(Key.CursorDown);
        harness.Key(Key.CursorDown);
        harness.PressClose();
        harness.Refresh();

        Assert.Equal(3, harness.View.Rows.Count);
        Assert.Equal(2, harness.View.List.SelectedItem);

        harness.PressClose();
        harness.Refresh();

        Assert.Equal(2, harness.View.Rows.Count);
        Assert.Equal(1, harness.View.List.SelectedItem);
    }

    [Fact]
    public void AFinishedSessionIsNotClosedAgain()
    {
        using var harness = new WindowHarness();
        var paths = harness.Data.CreateSession("done", SessionStates.Finished, DateTimeOffset.UtcNow.AddMinutes(-1));
        harness.Refresh();
        var updatedAt = harness.Data.Store.Load(paths).UpdatedAt;

        harness.PressClose();

        Assert.Contains("session done is already finished", harness.Screen);
        Assert.DoesNotContain("^x", harness.View.Footer.Text);
        Assert.Equal(updatedAt, harness.Data.Store.Load(paths).UpdatedAt);
    }

    private static ChatMessage Assistant(string text)
    {
        return new ChatMessage { Role = ChatRole.Assistant, Contents = [new TextContent { Text = text }] };
    }

    private sealed class WindowHarness : IDisposable
    {
        private readonly IApplication _app;
        private readonly SessionToken? _token;

        public WindowHarness(bool showAll = true)
        {
            Data = new TuiTestHome();
            Registry = new LiveSessionRegistry();
            Catalog = new SessionCatalog(Data.Home, directory => Registry.IsConnected(directory));
            History = new HistoryLoader();
            Server = new MonitorServer(new MonitorEndpoint(false, null, null), Registry);
            _app = Application.Create(new VirtualTimeProvider());
            _app.Init(DriverRegistry.Names.ANSI);
            View = new MonitorWindow(Data.Home);
            Controller = new MonitorController(View, Catalog, Registry, History, Server, _ => 200_000, showAll);
            View.Window.KeyDown += (_, key) => Controller.HandleKey(key);
            View.List.Accepting += (_, args) =>
            {
                Controller.OpenSelected();
                args.Handled = true;
            };
            _token = _app.Begin(View.Window);
            View.List.SetFocus();
        }

        public TuiTestHome Data { get; }

        public LiveSessionRegistry Registry { get; }

        public SessionCatalog Catalog { get; }

        public HistoryLoader History { get; }

        public MonitorServer Server { get; }

        public MonitorWindow View { get; }

        public MonitorController Controller { get; }

        public string Screen => _app.Driver!.ToString();

        public void Refresh()
        {
            Catalog.PollOnce();
            Controller.Refresh();
            Draw();
        }

        public void Draw(int width = 120, int height = 30)
        {
            _app.Driver!.SetScreenSize(width, height);
            _app.LayoutAndDraw(true);
        }

        public (int Row, int Column) Find(string text)
        {
            var contents = _app.Driver!.Contents!;

            for (var row = 0; row < contents.GetLength(0); row++)
            {
                var line = new System.Text.StringBuilder();

                for (var column = 0; column < contents.GetLength(1); column++)
                {
                    line.Append(contents[row, column].Grapheme is { Length: 1 } grapheme ? grapheme : " ");
                }

                var index = line.ToString().IndexOf(text, StringComparison.Ordinal);

                if (index >= 0)
                {
                    return (row, index);
                }
            }

            throw new InvalidOperationException($"\"{text}\" is not on the screen.");
        }

        public TextStyle StyleAt(int row, int column)
        {
            return _app.Driver!.Contents![row, column].Attribute?.Style ?? TextStyle.None;
        }

        public void Key(Key key)
        {
            _app.InjectKey(key);
            Draw();
        }

        public void PressClose()
        {
            for (var press = 0; press < 3; press++)
            {
                Key(Terminal.Gui.Input.Key.X.WithCtrl);
            }
        }

        public void OpenFirst()
        {
            Controller.OpenSelected();
            Draw();
        }

        public void WaitForScreen(Func<string, bool> predicate, string message)
        {
            var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(10);

            while (DateTime.UtcNow < deadline)
            {
                Catalog.PollOnce();
                Controller.Refresh();
                Draw();

                if (predicate(Screen))
                {
                    return;
                }

                Thread.Sleep(20);
            }

            throw new TimeoutException($"{message}. Screen:{Environment.NewLine}{Screen}");
        }

        public void Dispose()
        {
            if (_token != null)
            {
                try
                {
                    _app.End(_token);
                }
                catch (Exception)
                {
                }
            }

            _app.Dispose();
            View.Dispose();
            History.Dispose();
            Server.Dispose();
            Data.Dispose();
        }
    }
}
