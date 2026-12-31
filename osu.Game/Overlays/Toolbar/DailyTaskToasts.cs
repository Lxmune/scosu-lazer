// Copyright (c) ppy Pty Ltd <contact@ppy.sh>. Licensed under the MIT Licence.
// See the LICENCE file in the repository root for full licence text.

using System;
using System.Collections.Generic;
using System.Linq;
using osu.Framework.Localisation;
using osu.Game.Localisation;
using osu.Game.Online.API.Requests.Responses;
using osu.Game.Screens.Menu;

namespace osu.Game.Overlays.Toolbar
{
    /// <summary>
    /// scosu: what the toasts about the daily tasks say, from the board before a play and after it (see <see cref="ToolbarSupporterHearts"/>).
    /// Only what changed between the two, on the same day: the first board of a session, or a new day's, says nothing.
    /// </summary>
    public static class DailyTaskToasts
    {
        /// <summary>
        /// The tasks done since <paramref name="before"/> (the same task in the same slot, not done then).
        /// </summary>
        public static IReadOnlyList<APIDailyTasks.DailyTask> NewlyCompleted(APIDailyTasks? before, APIDailyTasks after)
        {
            if (before == null || before.Day != after.Day)
                return Array.Empty<APIDailyTasks.DailyTask>();

            return after.Tasks.Where(task => task.Completed
                                             && before.Tasks.FirstOrDefault(b => b.Slot == task.Slot) is { Completed: false } was
                                             && was.Kind == task.Kind)
                        .ToArray();
        }

        /// <summary>
        /// Whether today just became a full day (every task done). <see cref="APIDailyTasks.DayComplete"/> doesn't say that:
        /// it is set once the day counts for the streaks, one task earlier.
        /// </summary>
        public static bool BecameFull(APIDailyTasks? before, APIDailyTasks after)
            => before != null && before.Day == after.Day && !isFull(before) && isFull(after);

        private static bool isFull(APIDailyTasks board) => board.Tasks.Count > 0 && board.Tasks.All(task => task.Completed);

        /// <summary>
        /// "Daily task done: Pass a map you've never played (2/4)"
        /// </summary>
        public static LocalisableString TaskDone(APIDailyTasks.DailyTask task, APIDailyTasks after)
            => ScosuDailyStrings.TaskDoneToast(DailyTaskFormatting.Describe(task), after.Tasks.Count(t => t.Completed), after.Tasks.Count);

        /// <summary>
        /// "Full day: every task done today. 2/4 full days this week.", with the week's count from the hearts' last <paramref name="status"/>
        /// (which may not count today yet).
        /// </summary>
        public static LocalisableString FullDay(APIDailyTasks after, APISupporterStatus? status)
        {
            if (status == null || status.Week.Today != after.Day || status.NeededDays <= 0)
                return ScosuDailyStrings.FullDayToast;

            int fullDays = status.Week.FullDays + (status.TodayFull ? 0 : 1);

            return fullDays >= status.NeededDays
                ? ScosuDailyStrings.FullDayWeekKeptToast(fullDays, status.NeededDays)
                : ScosuDailyStrings.FullDayWeekToast(fullDays, status.NeededDays);
        }
    }
}
