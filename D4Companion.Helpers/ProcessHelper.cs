using System.Diagnostics;

namespace D4Companion.Helpers
{
    public static class ProcessHelper
    {
        public static void SetHighPriority(bool enabled)
        {
            using var process = Process.GetCurrentProcess();
            process.PriorityClass = enabled ? ProcessPriorityClass.High : ProcessPriorityClass.Normal;
        }
    }
}
