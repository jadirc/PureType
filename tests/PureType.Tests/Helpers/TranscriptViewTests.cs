using System.Runtime.ExceptionServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Controls.Primitives;
using PureType.Helpers;

namespace PureType.Tests.Helpers;

public class TranscriptViewTests
{
    [Fact]
    public void Empty_view_shows_placeholder_without_button() => RunSta(() =>
    {
        var view = new TranscriptView();

        Assert.Contains(TranscriptView.Placeholder, TextOf(view));
        Assert.Empty(CopyButtons(view));
    });

    [Fact]
    public void Chunks_of_one_dictation_share_one_button() => RunSta(() =>
    {
        var view = new TranscriptView();
        view.Append("Hello ");
        view.Append("world. ");

        Assert.Equal("Hello world.", Assert.Single(ClickAll(view)));
        Assert.DoesNotContain(TranscriptView.Placeholder, TextOf(view));
    });

    [Fact]
    public void Each_button_copies_its_own_dictation() => RunSta(() =>
    {
        var view = new TranscriptView();
        view.Append("First.");
        view.StartNewEntry();
        view.Append("Second.");

        Assert.Equal(["First.", "Second."], ClickAll(view));
    });

    [Fact]
    public void Button_copies_ai_output_when_available() => RunSta(() =>
    {
        var view = new TranscriptView();
        view.Append("raw");
        var entry = view.CurrentEntry!;
        view.StartNewEntry();
        view.Append("next");
        entry.OutputText = "Corrected. ";

        Assert.Equal(["Corrected.", "next"], ClickAll(view));
    });

    [Fact]
    public void Recording_without_text_adds_no_entry() => RunSta(() =>
    {
        var view = new TranscriptView();
        view.Append("First.");
        view.StartNewEntry();
        view.Append(" ");
        view.StartNewEntry();
        view.Append("Second.");

        Assert.Equal(2, view.Entries.Count);
    });

    [Fact]
    public void Old_dictations_are_dropped_but_long_ones_stay_complete() => RunSta(() =>
    {
        var longText = new string('x', 2000);
        var view = new TranscriptView();
        view.Append("Old.");
        view.StartNewEntry();
        view.Append(longText);

        Assert.Equal(longText, Assert.Single(ClickAll(view)));
    });

    private static string TextOf(TranscriptView view) =>
        new TextRange(view.Document.ContentStart, view.Document.ContentEnd).Text;

    private static List<Button> CopyButtons(TranscriptView view) =>
        view.Document.Blocks.OfType<Paragraph>()
            .SelectMany(p => p.Inlines.OfType<InlineUIContainer>())
            .Select(c => (Button)c.Child)
            .ToList();

    private static List<string> ClickAll(TranscriptView view)
    {
        var copied = new List<string>();
        view.CopyRequested += copied.Add;
        foreach (var button in CopyButtons(view))
            button.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        return copied;
    }

    /// <summary>WPF controls need an STA thread; xUnit runs tests on MTA threads.</summary>
    private static void RunSta(Action action)
    {
        Exception? error = null;
        var thread = new Thread(() =>
        {
            try { action(); }
            catch (Exception ex) { error = ex; }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (error is not null) ExceptionDispatchInfo.Capture(error).Throw();
    }
}
