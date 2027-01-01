using PureType.Services;

namespace PureType.Tests.Services;

public class LlmPostProcessorTests
{
    private sealed class FakeClient(Func<CancellationToken, Task<string>> respond) : ILlmClient
    {
        public Task<string> ProcessAsync(string systemPrompt, string text, CancellationToken ct = default) => respond(ct);
    }

    private static readonly TimeSpan LongTimeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task TryProcessAsync_returns_client_result()
    {
        var client = new FakeClient(_ => Task.FromResult("clean"));
        Assert.Equal("clean", await LlmPostProcessor.TryProcessAsync(client, "prompt", "raw", LongTimeout));
    }

    [Fact]
    public async Task TryProcessAsync_returns_null_when_client_fails()
    {
        var client = new FakeClient(_ => throw new HttpRequestException("401"));
        Assert.Null(await LlmPostProcessor.TryProcessAsync(client, "prompt", "raw", LongTimeout));
    }

    [Fact]
    public async Task TryProcessAsync_returns_null_when_response_is_blank()
    {
        var client = new FakeClient(_ => Task.FromResult(" \n"));
        Assert.Null(await LlmPostProcessor.TryProcessAsync(client, "prompt", "raw", LongTimeout));
    }

    [Fact]
    public async Task TryProcessAsync_gives_up_after_timeout()
    {
        var client = new FakeClient(async ct =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return "never";
        });

        var result = LlmPostProcessor.TryProcessAsync(client, "prompt", "raw", TimeSpan.FromMilliseconds(50));

        Assert.Null(await result.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    [Fact]
    public void BuildAutoCorrectionPrompt_lists_keywords_as_spellings()
    {
        var prompt = LlmPostProcessor.BuildAutoCorrectionPrompt("PureType, Isel", "");
        Assert.Contains("PureType, Isel", prompt);
    }

    [Fact]
    public void BuildAutoCorrectionPrompt_without_keywords_has_no_spelling_section()
    {
        var withKeywords = LlmPostProcessor.BuildAutoCorrectionPrompt("PureType", "");
        var without = LlmPostProcessor.BuildAutoCorrectionPrompt(" ", "");
        Assert.Contains("Known names and terms", withKeywords);
        Assert.DoesNotContain("Known names and terms", without);
    }

    [Fact]
    public void BuildAutoCorrectionPrompt_ends_with_style_instructions()
    {
        var prompt = LlmPostProcessor.BuildAutoCorrectionPrompt("PureType", "  Use formal tone ");
        Assert.EndsWith("\n\nUse formal tone", prompt);
    }
}
