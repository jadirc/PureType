using System.Text;
using PureType.Services;

namespace PureType.Tests.Services;

public class ClipboardPasterTests
{
    private readonly FakeClipboard _clipboard = new();

    private ClipboardPaster CreatePaster(TimeSpan? delay = null) =>
        new(_clipboard.Open, delay ?? TimeSpan.FromMinutes(1));

    private static ClipboardItem Item(string format, string text) => new(format, Encoding.UTF8.GetBytes(text));

    [Fact]
    public void Puts_null_terminated_unicode_text_on_the_clipboard()
    {
        Assert.True(CreatePaster().TryPutText("Grüße"));

        var item = Assert.Single(_clipboard.Items, i => i.Format == "UnicodeText");
        Assert.Equal("Grüße\0", Encoding.Unicode.GetString(item.Data));
    }

    [Fact]
    public void Restore_brings_back_every_previous_format()
    {
        _clipboard.Items = [Item("UnicodeText", "old"), Item("HTML Format", "<b>old</b>")];
        var paster = CreatePaster();

        paster.TryPutText("dictated");
        paster.Restore();

        Assert.Equal("old", _clipboard.Text("UnicodeText"));
        Assert.Equal("<b>old</b>", _clipboard.Text("HTML Format"));
    }

    [Fact]
    public void Restore_empties_a_clipboard_that_was_empty()
    {
        var paster = CreatePaster();

        paster.TryPutText("dictated");
        paster.Restore();

        Assert.DoesNotContain(_clipboard.Items, i => i.Format == "UnicodeText");
    }

    [Fact]
    public void Restore_keeps_what_the_user_copied_in_the_meantime()
    {
        _clipboard.Items = [Item("UnicodeText", "old")];
        var paster = CreatePaster();

        paster.TryPutText("dictated");
        _clipboard.Items = [Item("UnicodeText", "copied by user")];
        paster.Restore();

        Assert.Equal("copied by user", _clipboard.Text("UnicodeText"));
    }

    [Fact]
    public void Refuses_a_second_text_until_the_first_is_restored()
    {
        _clipboard.Items = [Item("UnicodeText", "old")];
        var paster = CreatePaster();

        Assert.True(paster.TryPutText("first"));
        Assert.False(paster.TryPutText("second"));
        paster.Restore();

        Assert.Equal("old", _clipboard.Text("UnicodeText"));
        Assert.True(paster.TryPutText("third"));
    }

    [Fact]
    public void Leaves_content_alone_that_could_not_be_restored()
    {
        _clipboard.Items = [Item("UnicodeText", "old")];
        _clipboard.Restorable = false;

        Assert.False(CreatePaster().TryPutText("dictated"));
        Assert.Equal("old", _clipboard.Text("UnicodeText"));
    }

    [Fact]
    public void Locked_clipboard_is_reported()
    {
        _clipboard.Locked = true;

        Assert.False(CreatePaster().TryPutText("dictated"));
    }

    [Fact]
    public void Old_content_is_put_back_when_writing_the_text_fails()
    {
        _clipboard.Items = [Item("UnicodeText", "old")];
        _clipboard.FailNextWrite = true;

        Assert.False(CreatePaster().TryPutText("dictated"));
        Assert.Equal("old", _clipboard.Text("UnicodeText"));
    }

    [Fact]
    public void Restores_by_itself_after_the_delay()
    {
        _clipboard.Items = [Item("UnicodeText", "old")];

        Assert.True(CreatePaster(TimeSpan.FromMilliseconds(50)).TryPutText("dictated"));

        Assert.True(SpinWait.SpinUntil(() => _clipboard.Text("UnicodeText") == "old", TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public async Task Waits_until_other_programs_have_let_go_of_the_clipboard()
    {
        int checks = 0;

        // Another program opens it shortly after the change, not at once
        bool free = await ClipboardPaster.WaitUntilFreeAsync(
            () => ++checks is not (2 or 3 or 4), requiredFreeChecks: 3, maxChecks: 50, TimeSpan.FromMilliseconds(1));

        Assert.True(free);
        Assert.Equal(7, checks);
    }

    [Fact]
    public async Task Gives_up_on_a_clipboard_that_stays_locked()
    {
        int checks = 0;

        bool free = await ClipboardPaster.WaitUntilFreeAsync(
            () => { checks++; return false; }, requiredFreeChecks: 3, maxChecks: 10, TimeSpan.FromMilliseconds(1));

        Assert.False(free);
        Assert.Equal(10, checks);
    }

    [Theory]
    [InlineData(49, "claude", false, false)]
    [InlineData(50, "claude", false, true)]
    [InlineData(500, null, false, true)]
    [InlineData(500, "claude", true, false)]      // Ctrl+V would become another shortcut
    [InlineData(500, "TeamViewer", false, false)] // the remote clipboard lags behind
    [InlineData(500, "mstsc", false, false)]
    public void Only_long_text_for_local_windows_is_pasted(int length, string? process, bool modifierHeld, bool expected)
    {
        Assert.Equal(expected, KeyboardInjector.ShouldPaste(length, process, modifierHeld));
    }

    private sealed class FakeClipboard
    {
        public volatile IReadOnlyList<ClipboardItem> Items = [];
        public bool Locked, FailNextWrite;
        public bool Restorable = true;

        public IClipboardSession? Open() => Locked ? null : new Session(this);

        public string? Text(string format) =>
            Items.Where(i => i.Format == format).Select(i => Encoding.UTF8.GetString(i.Data)).FirstOrDefault();

        private sealed class Session(FakeClipboard owner) : IClipboardSession
        {
            public bool Contains(string format) => owner.Items.Any(i => i.Format == format);
            public IReadOnlyList<ClipboardItem>? ReadAll() => owner.Restorable ? owner.Items : null;

            public bool Write(IReadOnlyList<ClipboardItem> items)
            {
                if (owner.FailNextWrite)
                {
                    owner.FailNextWrite = false;
                    owner.Items = []; // like Windows: emptied first, then the write fails
                    return false;
                }
                owner.Items = items;
                return true;
            }

            public void Dispose() { }
        }
    }
}
