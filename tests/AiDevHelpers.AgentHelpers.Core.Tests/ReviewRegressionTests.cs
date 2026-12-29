using AiDevHelpers.AgentHelpers.Anthropic;
using AiDevHelpers.AgentHelpers.Clients;
using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;
using AiDevHelpers.AgentHelpers.DeepSeek;
using AiDevHelpers.AgentHelpers.OpenSource;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;

namespace AiDevHelpers.AgentHelpers.Core.Tests;

public class ReviewRegressionTests
{
    [Fact]
    public void Split_PromptMarker_KeepsWholeMultiParagraphPrompt()
    {
        ParsedContextParts parts = ContextPartParser.Split(
            "Summary:\ns\n\nearlier turn\n\nPrompt:\nfirst paragraph\n\nsecond paragraph");

        Assert.Equal("first paragraph\n\nsecond paragraph", parts.Prompt);
        Assert.Equal(["earlier turn"], parts.History);
        Assert.Equal("s", parts.Summary);
    }

    [Fact]
    public void Split_WithoutMarker_TakesLastPartAsPrompt()
    {
        ParsedContextParts parts = ContextPartParser.Split("earlier turn\n\nthe prompt");

        Assert.Equal("the prompt", parts.Prompt);
        Assert.Equal(["earlier turn"], parts.History);
    }

    [Fact]
    public void DeepSeekCoder_LeavesClosingFencesAlone()
    {
        const string prompt = "```csharp\nvar a = 1;\n```\nsee data.json\n```text\nx\n```";

        string result = Coder("Prompt:\n" + prompt);

        Assert.Contains(prompt, result);
    }

    [Theory]
    [InlineData("data.json", "json")]
    [InlineData("site.css", "")]
    [InlineData("app.js", "javascript")]
    [InlineData("a.cs", "csharp")]
    public void DeepSeekCoder_InfersLanguageFromWholeExtension(string file, string language)
    {
        string result = Coder($"Prompt:\n```\n// {file}\nx\n```");

        Assert.Contains($"```{language}\n// {file}", result);
    }

    [Theory]
    [InlineData(25_000)]
    [InlineData(40_000)]
    public void WithClientOverrides_AppliesStricterClientBudget(int clientBudget)
    {
        ContextFormat client = ContextFormat.Cursor with { ContextTokenBudget = clientBudget };

        Assert.Equal(clientBudget, ContextFormat.AnthropicOpus.WithClientOverrides(client).ContextTokenBudget);
    }

    [Fact]
    public void WithClientOverrides_DefaultClient_KeepsModelBudget()
    {
        ContextFormat merged = ContextFormat.AnthropicOpus.WithClientOverrides(ContextFormat.Default);

        Assert.Equal(120_000, merged.ContextTokenBudget);
    }

    [Fact]
    public void Resolve_PrefersModelAdapterOverHigherPriorityClientAdapter()
    {
        var registry = new AgentAdapterRegistry(
            [new ContinueClientAdapter(), new OpenSourceAgentAdapter()],
            NullLogger<AgentAdapterRegistry>.Instance);

        IAgentAdapter adapter = registry.Resolve(new CallerInfo { ClientName = "continue", ModelHint = "llama3.2" });

        Assert.Equal("OpenSource", adapter.Family);
    }

    [Theory]
    [InlineData("tool/1.0 deepseek-r1", "DEEPSEEK-R1")]
    [InlineData("claude-haiku-4-5 (cli)", "CLAUDE-HAIKU-4-5")]
    public void Detect_UserAgent_KeepsModelVariant(string userAgent, string expected)
    {
        var service = new CallerDetectionService("", NullLogger<CallerDetectionService>.Instance);
        var http = new DefaultHttpContext();
        http.Request.Headers.UserAgent = userAgent;

        Assert.Equal(expected, service.Detect(http).ModelHint);
    }

    [Fact]
    public void Haiku_KeepsPreprocessorLinesAndShebangs()
    {
        const string raw = "```csharp\n#region A\n// gone\n#endregion\n```\n```bash\n#!/bin/sh\n# gone too\nls\n```\n\nPrompt:\nask";

        string result = new AnthropicAgentAdapter().AdaptContext(
            raw, new CallerInfo { ModelHint = "claude-haiku" }, ContextFormat.AnthropicHaiku);

        Assert.Contains("#region A", result);
        Assert.Contains("#endregion", result);
        Assert.Contains("#!/bin/sh", result);
        Assert.DoesNotContain("gone", result);
    }

    private static string Coder(string raw)
    {
        return new DeepSeekAgentAdapter()
            .AdaptContext(raw, new CallerInfo { ModelHint = "deepseek-coder" }, ContextFormat.DeepSeekV3)
            .ReplaceLineEndings("\n");
    }
}
