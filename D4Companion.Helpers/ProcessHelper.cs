using System.Diagnostics;

namespace D4Companion.Helpers
{
    public static class ProcessHelper
    {
        private static readonly TimeSpan BoostDuration = TimeSpan.FromSeconds(30);

        private static readonly object _lock = new();
        private static readonly Timer _timer = new(_ => HandleTimerElapsed());
        private static long _boostEndTime;
        // Priority to restore after the boost, null when not boosted.
        private static ProcessPriorityClass? _priorityBeforeBoost;

        /// <summary>
        /// Runs the process at high priority. Every call restarts the boost duration.
        /// </summary>
        public static void BoostPriority()
        {
            lock (_lock)
            {
                if (_priorityBeforeBoost == null)
                {
                    using var process = Process.GetCurrentProcess();
                    var priority = process.PriorityClass;

                    // Leave a manually chosen higher priority alone.
                    if (priority == ProcessPriorityClass.High || priority == ProcessPriorityClass.RealTime) return;

                    process.PriorityClass = ProcessPriorityClass.High;
                    _priorityBeforeBoost = priority;
                }

                _boostEndTime = Environment.TickCount64 + (long)BoostDuration.TotalMilliseconds;
                _timer.Change(BoostDuration, Timeout.InfiniteTimeSpan);
            }
        }

        /// <summary>
        /// Ends the boost and restores the previous priority.
        /// </summary>
        public static void RestorePriority()
        {
            lock (_lock)
            {
                if (_priorityBeforeBoost is not { } priority) return;

                using var process = Process.GetCurrentProcess();
                // Keep the priority if it was changed by someone else during the boost.
                if (process.PriorityClass == ProcessPriorityClass.High) process.PriorityClass = priority;

                _priorityBeforeBoost = null;
                _timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
        }

        private static void HandleTimerElapsed()
        {
            lock (_lock)
            {
                // The boost may have been restarted while this callback was waiting.
                if (Environment.TickCount64 >= _boostEndTime) RestorePriority();
            }
        }
    }
}
