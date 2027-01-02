using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Brushes = System.Windows.Media.Brushes;
using Button = System.Windows.Controls.Button;
using FontFamily = System.Windows.Media.FontFamily;
using RichTextBox = System.Windows.Controls.RichTextBox;

namespace PureType.Helpers;

/// <summary>One dictation in the transcript panel.</summary>
internal sealed class TranscriptEntry
{
    public string Text { get; set; } = "";

    /// <summary>The AI-processed text that was actually output, if there is one.</summary>
    public string? OutputText { get; set; }

    public string CopyText => (OutputText ?? Text).Trim();
}

/// <summary>Read-only transcript panel with a copy button at the end of each dictation.</summary>
public sealed class TranscriptView : RichTextBox
{
    internal const string Placeholder = "Transcript will appear here \u2026";

    /// <summary>Oldest dictations are dropped as long as at least this much text stays visible.</summary>
    private const int MinVisibleChars = 500;

    private static readonly string Separator = new('\u2500', 20);

    private readonly List<TranscriptEntry> _entries = [];
    private bool _startNewEntry = true;

    public TranscriptView()
    {
        IsReadOnly = true;
        IsDocumentEnabled = true; // otherwise the embedded buttons cannot be clicked
        Render();
    }

    /// <summary>Raised with the full text of a dictation when its copy button is clicked.</summary>
    public event Action<string>? CopyRequested;

    internal IReadOnlyList<TranscriptEntry> Entries => _entries;

    internal TranscriptEntry? CurrentEntry => _entries.LastOrDefault();

    /// <summary>The next text starts a new dictation. Recordings without text leave no trace.</summary>
    internal void StartNewEntry() => _startNewEntry = true;

    internal void Append(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        if (_startNewEntry)
        {
            _entries.Add(new TranscriptEntry());
            _startNewEntry = false;
        }
        _entries[^1].Text += text;

        while (_entries.Skip(1).Sum(entry => entry.Text.Length) >= MinVisibleChars)
            _entries.RemoveAt(0);

        Render();
    }

    private void Render()
    {
        Document.PagePadding = new Thickness(0);
        Document.Blocks.Clear();

        if (_entries.Count == 0)
            Document.Blocks.Add(CreateParagraph(Placeholder));

        foreach (var entry in _entries)
        {
            if (Document.Blocks.Count > 0)
                Document.Blocks.Add(CreateParagraph(Separator));

            var paragraph = CreateParagraph(entry.Text.Trim());
            paragraph.Inlines.Add(new InlineUIContainer(CreateCopyButton(entry))
            {
                BaselineAlignment = BaselineAlignment.Center
            });
            Document.Blocks.Add(paragraph);
        }
    }

    private static Paragraph CreateParagraph(string text) => new(new Run(text)) { Margin = new Thickness(0) };

    private Button CreateCopyButton(TranscriptEntry entry)
    {
        var button = new Button
        {
            Content = "\uE8C8", // Copy
            FontFamily = new FontFamily("Segoe MDL2 Assets"),
            FontSize = 13,
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(6, 2, 6, 2),
            Margin = new Thickness(4, 0, 0, 0),
            ToolTip = "Copy this dictation",
        };
        button.SetResourceReference(ForegroundProperty, "LabelBrush");
        AutomationProperties.SetName(button, "Copy this dictation");
        button.Click += (_, _) => CopyRequested?.Invoke(entry.CopyText);
        return button;
    }
}
