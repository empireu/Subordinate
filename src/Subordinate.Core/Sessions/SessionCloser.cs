using Subordinate.Core.Gate;
using Subordinate.Core.Output;

namespace Subordinate.Core.Sessions;

public static class SessionCloser
{
    public static SessionRecord Close(SessionStore store, SessionPaths paths, string requestedBy, DateTimeOffset? expectedUpdatedAt = null)
    {
        using var sessionLock = SessionLock.TryAcquire(paths) ?? throw new SubordinateException(ErrorCode.SessionBusy, "The session is running. Stop it before closing it.");
        var record = store.Load(paths);

        if (expectedUpdatedAt != null && record.UpdatedAt != expectedUpdatedAt)
        {
            throw new SubordinateException(ErrorCode.StateConflict, "The session changed in the meantime. Check it and try again.");
        }

        var notice = $"The session was closed by the {requestedBy}. Pending items were dropped.";
        var ledger = new PendingLedger(record);
        ledger.Close(requestedBy);
        record.State = SessionStates.Finished;
        record.Error = null;
        record.QueuedMessage ??= notice;

        if (record.CurrentRun is { } run)
        {
            run.State = SessionStates.Finished;
            run.EndedAt ??= DateTimeOffset.UtcNow;
        }

        store.Save(paths, record);

        if (record.CurrentRun is { } currentRun)
        {
            var runDirectory = paths.RunDirectory(currentRun.RunId);
            RunArtifacts.WritePending(runDirectory, record);
            RunArtifacts.WriteResult(runDirectory, record, currentRun, record.FinalText ?? notice);
            WriteClosedStatus(runDirectory, record, currentRun, requestedBy);
        }

        return record;
    }

    private static void WriteClosedStatus(string runDirectory, SessionRecord record, RunRecord run, string requestedBy)
    {
        var endedAt = run.EndedAt ?? DateTimeOffset.UtcNow;

        RunArtifacts.WriteStatus(runDirectory, new StatusSnapshot
        {
            Session = record.Name,
            Workdir = record.Workdir,
            RunId = run.RunId,
            State = SessionStates.Finished,
            ProcessId = Environment.ProcessId,
            StartedAt = run.StartedAt,
            ElapsedSeconds = (endedAt - run.StartedAt).TotalSeconds,
            PendingCount = record.PendingCount,
            RunCounters = run.Counters,
            SessionCounters = record.Counters,
            TurnsRemaining = record.Limits.MaxTurns > 0 ? Math.Max(0, record.Limits.MaxTurns - run.Counters.ModelCalls) : 0,
            LastActivity = $"closed by the {requestedBy}",
            ContextTokens = record.ContextTokens
        });
    }
}
