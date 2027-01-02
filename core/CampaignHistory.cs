using System.Collections.Generic;
using System.Linq;

namespace Nightwatch.Core;

/// <summary>One thing that happened, on the day it did.</summary>
public sealed record LogEntry(int Day, string Key, string Id = "", int Number = 0);

/// <summary>The campaign's log, for the player to look back through.</summary>
public sealed partial class Campaign
{
    /// <summary>The oldest entries are dropped past this, so a save does not grow for ever.</summary>
    public const int HistoryLimit = 2000;

    private void Record(Notice notice)
    {
        // A stalled workshop says so every day; once a week is enough for the log.
        if (notice.Key == "news.stalled" && State.History.Any(e => e.Key == notice.Key && e.Id == notice.Id && State.Day - e.Day < 7))
            return;

        State.History.Add(new LogEntry(State.Day, notice.Key, notice.Id, notice.Number));
        if (State.History.Count > HistoryLimit) State.History.RemoveAt(0);
    }

    private void Record(IEnumerable<Notice> news)
    {
        foreach (var notice in news) Record(notice);
    }
}
