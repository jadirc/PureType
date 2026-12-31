using System.Diagnostics;
using PureType.Helpers;

namespace PureType.Tests.Helpers;

public class ProcessPriorityTests
{
    [Theory]
    [InlineData(ProcessPriorityClass.Idle, ProcessPriorityClass.Normal)]
    [InlineData(ProcessPriorityClass.BelowNormal, ProcessPriorityClass.Normal)]
    [InlineData(ProcessPriorityClass.Normal, ProcessPriorityClass.Normal)]
    [InlineData(ProcessPriorityClass.AboveNormal, ProcessPriorityClass.AboveNormal)]
    public void Raises_a_lowered_priority_and_keeps_others(ProcessPriorityClass start, ProcessPriorityClass expected)
    {
        using var process = Process.Start(new ProcessStartInfo("ping", "-n 60 127.0.0.1")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
        })!;
        try
        {
            process.PriorityClass = start;

            ProcessPriority.EnsureAtLeastNormal(process);

            process.Refresh();
            Assert.Equal(expected, process.PriorityClass);
        }
        finally
        {
            process.Kill();
        }
    }
}
