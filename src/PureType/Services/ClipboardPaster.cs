using System.Text;
using Serilog;

namespace PureType.Services;

internal readonly record struct ClipboardItem(string Format, byte[] Data);

/// <summary>The system clipboard while it is open. Other programs cannot change it until disposal.</summary>
internal interface IClipboardSession : IDisposable
{
    bool Contains(string format);

    /// <summary>Copies the content. Returns null if it could not be put back later.</summary>
    IReadOnlyList<ClipboardItem>? ReadAll();

    /// <summary>Replaces the whole content.</summary>
    bool Write(IReadOnlyList<ClipboardItem> items);
}

/// <summary>
/// Lends the clipboard to a dictated text and puts the previous content back after a delay.
/// The delay gives a busy target window time to read the text: Windows does not report when a paste is done.
/// </summary>
internal sealed class ClipboardPaster(Func<IClipboardSession?> open, TimeSpan restoreDelay)
{
    /// <summary>Marks our text, so that Restore never overwrites something copied in the meantime.</summary>
    private const string MarkerFormat = "PureType.DictatedText";

    /// <summary>Keep clipboard managers, Win+V history and cloud sync from recording the swap.</summary>
    private static readonly ClipboardItem[] HistoryOptOut =
    [
        new("ExcludeClipboardContentFromMonitorProcessing", new byte[4]),
        new("CanIncludeInClipboardHistory", new byte[4]),
        new("CanUploadToCloudClipboard", new byte[4]),
        new("Clipboard Viewer Ignore", new byte[4]),
    ];

    private sealed record Pending(IReadOnlyList<ClipboardItem> Previous);

    private readonly object _gate = new();
    private Pending? _pending;

    /// <summary>
    /// Puts the text on the clipboard. Returns false, with the clipboard unchanged, if it is locked,
    /// holds something that could not be restored, or still holds an earlier text that may not be pasted yet.
    /// </summary>
    public bool TryPutText(string text)
    {
        lock (_gate)
        {
            if (_pending != null) return false;

            using var clipboard = open();
            if (clipboard?.ReadAll() is not { } previous) return false;

            ClipboardItem[] items =
            [
                new("UnicodeText", Encoding.Unicode.GetBytes(text + '\0')),
                new(MarkerFormat, new byte[4]),
                .. HistoryOptOut,
            ];
            if (!clipboard.Write(items))
            {
                clipboard.Write(previous);
                return false;
            }

            var pending = _pending = new Pending(previous);
            _ = RestoreLaterAsync(pending);
            return true;
        }
    }

    /// <summary>
    /// Waits until the clipboard was free several checks in a row. Every change makes other programs open it
    /// (mouse software, phone link, remote desktop). A target window that finds it locked pastes nothing.
    /// </summary>
    /// <returns>False if it did not become free in time.</returns>
    public static async Task<bool> WaitUntilFreeAsync(
        Func<bool> isFree, int requiredFreeChecks, int maxChecks, TimeSpan interval)
    {
        int freeInARow = 0;
        for (int check = 0; check < maxChecks; check++)
        {
            if (check > 0) await Task.Delay(interval);
            freeInARow = isFree() ? freeInARow + 1 : 0;
            if (freeInARow == requiredFreeChecks) return true;
        }
        return false;
    }

    /// <summary>Puts the previous content back now.</summary>
    public void Restore()
    {
        lock (_gate)
        {
            if (_pending != null) TryRestore(_pending);
        }
    }

    private async Task RestoreLaterAsync(Pending pending)
    {
        try
        {
            bool done;
            do
            {
                await Task.Delay(restoreDelay).ConfigureAwait(false);
                lock (_gate)
                    done = _pending != pending || TryRestore(pending);
            } while (!done);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Restoring the clipboard failed");
        }
    }

    /// <returns>False if the clipboard is locked and a later attempt makes sense.</returns>
    private bool TryRestore(Pending pending)
    {
        using var clipboard = open();
        if (clipboard == null) return false;

        _pending = null;
        if (!clipboard.Contains(MarkerFormat)) return true;

        var items = pending.Previous.Count == 0
            ? pending.Previous
            : [.. pending.Previous, .. HistoryOptOut.ExceptBy(pending.Previous.Select(i => i.Format), i => i.Format)];
        if (!clipboard.Write(items))
            Log.Warning("Previous clipboard content could not be restored completely");
        return true;
    }
}
