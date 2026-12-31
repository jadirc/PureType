using System.Runtime.InteropServices;
using System.Windows.Input;
using PureType.Helpers;

namespace PureType.Tests.Helpers;

public class KeyboardHookServiceTests
{
    private const int VkF9 = 0x78;
    private const int VkF10 = 0x79;
    private const int VkUnassigned = 0xE8; // no keyboard layout maps this key

    private readonly Queue<Action> _posted = new();
    private readonly List<string> _events = new();

    private KeyboardHookService CreateService()
    {
        var hook = new KeyboardHookService(_posted.Enqueue);
        hook.TogglePressed += () => _events.Add("toggle");
        hook.PttKeyDown += () => _events.Add("ptt-down");
        hook.PttKeyUp += () => _events.Add("ptt-up");
        hook.PromptKeyPressed += vk => _events.Add($"prompt-{vk}");
        return hook;
    }

    private void RunPosted()
    {
        while (_posted.TryDequeue(out var action)) action();
    }

    [Fact]
    public void Subscribers_run_through_post_not_inside_the_hook_callback()
    {
        using var hook = CreateService();
        hook.SetToggleShortcut(ModifierKeys.None, Key.F9);

        hook.ProcessKey(VkF9, isDown: true, isUp: false);

        Assert.Empty(_events);
        RunPosted();
        Assert.Equal(["toggle"], _events);
    }

    [Fact]
    public void Ptt_down_and_up_are_delivered_in_order()
    {
        using var hook = CreateService();
        hook.SetPttShortcut(ModifierKeys.None, Key.F10);

        hook.ProcessKey(VkF10, isDown: true, isUp: false);
        hook.ProcessKey(VkF10, isDown: true, isUp: false); // auto-repeat
        hook.ProcessKey(VkF10, isDown: false, isUp: true);
        RunPosted();

        Assert.Equal(["ptt-down", "ptt-up"], _events);
    }

    [Fact]
    public void Changing_the_ptt_shortcut_while_held_releases_it()
    {
        using var hook = CreateService();
        hook.SetPttShortcut(ModifierKeys.None, Key.F10);
        hook.ProcessKey(VkF10, isDown: true, isUp: false);

        hook.SetPttShortcut(ModifierKeys.None, Key.F9);
        RunPosted();

        Assert.Equal(["ptt-down", "ptt-up"], _events);
    }

    [Fact]
    public void Prompt_key_is_suppressed_only_while_detection_is_enabled()
    {
        using var hook = CreateService();
        hook.SetPromptKeys([VkF9]);

        Assert.False(hook.ProcessKey(VkF9, isDown: true, isUp: false));
        hook.SetPromptKeyDetection(true);
        Assert.True(hook.ProcessKey(VkF9, isDown: true, isUp: false));
        RunPosted();

        Assert.Equal([$"prompt-{VkF9}"], _events);
    }

    [Fact]
    public void Installed_hook_answers_at_highest_priority_while_the_installing_thread_is_blocked()
    {
        using var called = new ManualResetEventSlim();
        var priority = ThreadPriority.Lowest;
        using var hook = new KeyboardHookService(_ =>
        {
            priority = Thread.CurrentThread.Priority;
            called.Set();
        });
        hook.PromptKeyPressed += _ => { };
        hook.SetPromptKeys([VkUnassigned]);
        hook.SetPromptKeyDetection(true);
        hook.Install();

        uint sent = 0;
        var sender = new Thread(() => sent = SendKeyDown(VkUnassigned)) { IsBackground = true };
        sender.Start();

        // This thread never pumps messages, like a UI thread busy with other work.
        Assert.True(called.Wait(TimeSpan.FromSeconds(10)), "Hook was not called");
        Assert.Equal(ThreadPriority.Highest, priority);
        Assert.True(sender.Join(TimeSpan.FromSeconds(10)));
        Assert.Equal(1u, sent);
    }

    [Fact]
    public void Hook_can_be_reinstalled_and_disposed_twice()
    {
        var hook = CreateService();
        hook.Install();
        hook.Uninstall();
        hook.Install();
        hook.Dispose();
        hook.Dispose();
    }

    private static uint SendKeyDown(int vk)
    {
        var input = new INPUT { Type = 1, Vk = (ushort)vk };
        return SendInput(1, [input], Marshal.SizeOf<INPUT>());
    }

    // Keyboard variant of the Win32 INPUT struct on x64 (40 bytes)
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct INPUT
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort Vk;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);
}
