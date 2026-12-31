using System.Diagnostics;

namespace PureType.Helpers;

internal static class ProcessPriority
{
    /// <summary>
    /// Undoes a lowered priority class. Windows passes Idle and BelowNormal on to child processes,
    /// so PureType starts throttled when a throttled shell or script launches it.
    /// </summary>
    public static void EnsureAtLeastNormal(Process process)
    {
        if (process.PriorityClass is ProcessPriorityClass.Idle or ProcessPriorityClass.BelowNormal)
            process.PriorityClass = ProcessPriorityClass.Normal;
    }
}
