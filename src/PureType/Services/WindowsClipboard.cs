using System.Runtime.InteropServices;
using System.Text;

namespace PureType.Services;

/// <summary>
/// Raw Win32 clipboard access. Copies the bytes of every format, so that content of other programs
/// survives unchanged, which the WPF clipboard with its converted objects does not guarantee.
/// </summary>
internal sealed class WindowsClipboard : IClipboardSession
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll")]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint EnumClipboardFormats(uint format);

    [DllImport("user32.dll")]
    private static extern bool IsClipboardFormatAvailable(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint format);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint format, IntPtr hMem);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint RegisterClipboardFormat(string name);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int GetClipboardFormatName(uint format, StringBuilder name, int maxCount);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint flags, UIntPtr bytes);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll")]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr GlobalSize(IntPtr hMem);

    private const uint GMEM_MOVEABLE = 0x0002;
    private const uint CF_UNICODETEXT = 13;
    private const uint FirstRegisteredFormat = 0xC000;
    private const long MaxSnapshotBytes = 200 * 1024 * 1024;

    private WindowsClipboard() { }

    /// <summary>Opens the clipboard. Returns null if another program keeps it locked.</summary>
    public static IClipboardSession? Open()
    {
        for (int attempt = 0; attempt < 5; attempt++)
        {
            if (attempt > 0) Thread.Sleep(10);
            if (OpenClipboard(IntPtr.Zero)) return new WindowsClipboard();
        }
        return null;
    }

    /// <summary>False while another program has the clipboard open.</summary>
    public static bool IsFree() => OpenClipboard(IntPtr.Zero) && CloseClipboard();

    public void Dispose() => CloseClipboard();

    public bool Contains(string format) => IsClipboardFormatAvailable(IdOf(format));

    public IReadOnlyList<ClipboardItem>? ReadAll()
    {
        // Virtual files (e.g. mail attachments) are streamed by their source program on demand
        if (Contains("FileContents")) return null;

        var items = new List<ClipboardItem>();
        long total = 0;
        bool anyFormat = false;

        for (uint id = EnumClipboardFormats(0); id != 0; id = EnumClipboardFormats(id))
        {
            anyFormat = true;
            var name = NameOf(id);
            if (!IsMemoryFormat(id, name)) continue;

            var handle = GetClipboardData(id);
            if (handle == IntPtr.Zero) continue;
            var source = GlobalLock(handle);
            if (source == IntPtr.Zero) continue;
            try
            {
                var size = (long)GlobalSize(handle);
                total += size;
                if (total > MaxSnapshotBytes) return null;
                var data = new byte[size];
                Marshal.Copy(source, data, 0, data.Length);
                items.Add(new ClipboardItem(name, data));
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }

        return anyFormat && items.Count == 0 ? null : items;
    }

    public bool Write(IReadOnlyList<ClipboardItem> items)
    {
        if (!EmptyClipboard()) return false;

        bool complete = true;
        foreach (var (format, data) in items)
            complete &= WriteItem(IdOf(format), data);
        return complete;
    }

    private static bool WriteItem(uint id, byte[] data)
    {
        // Size 0 would allocate a discarded block that cannot be locked
        var handle = GlobalAlloc(GMEM_MOVEABLE, (UIntPtr)Math.Max(data.Length, 1));
        if (handle == IntPtr.Zero) return false;

        var target = GlobalLock(handle);
        if (target != IntPtr.Zero)
        {
            Marshal.Copy(data, 0, target, data.Length);
            GlobalUnlock(handle);
            // On success the memory belongs to Windows
            if (SetClipboardData(id, handle) != IntPtr.Zero) return true;
        }
        GlobalFree(handle);
        return false;
    }

    /// <summary>
    /// False for formats whose handle is no memory block: GDI objects (Windows derives CF_BITMAP from
    /// the copied CF_DIB again), private formats, and OLE pointers into the source program.
    /// </summary>
    private static bool IsMemoryFormat(uint id, string name) =>
        id is not (2 or 3 or 9 or 14 or (>= 0x80 and <= 0x8E) or (>= 0x200 and <= 0x3FF))
        && name is not ("DataObject" or "Ole Private Data");

    private static string NameOf(uint id)
    {
        if (id == CF_UNICODETEXT) return "UnicodeText";
        if (id < FirstRegisteredFormat) return $"#{id}";
        var name = new StringBuilder(256);
        GetClipboardFormatName(id, name, name.Capacity);
        return name.ToString();
    }

    private static uint IdOf(string name)
    {
        if (name == "UnicodeText") return CF_UNICODETEXT;
        return name.StartsWith('#') && uint.TryParse(name.AsSpan(1), out var id) ? id : RegisterClipboardFormat(name);
    }
}
