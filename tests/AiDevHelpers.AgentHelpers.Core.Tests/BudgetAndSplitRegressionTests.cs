using AiDevHelpers.AgentHelpers.Anthropic;
using AiDevHelpers.AgentHelpers.Clients;
using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;
using AiDevHelpers.AgentHelpers.DeepSeek;
using AiDevHelpers.AgentHelpers.OpenSource;
using AiDevHelpers.AgentHelpers.Qwen;

namespace AiDevHelpers.AgentHelpers.Core.Tests;

public class BudgetAndSplitRegressionTests
{
    [Theory]
    [InlineData("claude-sonnet")]
    [InlineData("claude-opus")]
    [InlineData("claude-haiku")]
    [InlineData("deepseek-r1")]
    [InlineData("deepseek-chat")]
    [InlineData("deepseek-coder")]
    [InlineData("qwen3")]
    [InlineData("llama3")]
    [InlineData("mistral")]
    [InlineData("gemma")]
    [InlineData("unknown")]
    public void OverBudget_KeepsPrompt_AndNewestHistory(string model)
    {
        var caller = new CallerInfo { ModelHint = model };
        IAgentAdapter adapter = Registry().Resolve(caller);

        string result = adapter.AdaptContext(LongRaw(), caller, adapter.GetFormat(caller) with { ContextTokenBudget = 300 });

        Assert.Contains("PROMPT-MARK", result);
        Assert.Contains("NEWEST-TURN", result);
        Assert.DoesNotContain("OLDEST-TURN", result);
        Assert.Contains("context trimmed", result);
        Assert.True(TokenEstimator.FitsInBudget(result, 300), $"{TokenEstimator.Estimate(result)} tokens");
    }

    [Theory]
    [InlineData("copilot")]
    [InlineData("continue")]
    [InlineData("cursor")]
    public void OverBudget_ClientAdapter_KeepsPrompt(string client)
    {
        var caller = new CallerInfo { ClientName = client };
        IAgentAdapter adapter = Registry().Resolve(caller);

        string result = adapter.AdaptContext(LongRaw(), caller, adapter.GetFormat(caller) with { ContextTokenBudget = 300 });

        Assert.Contains("PROMPT-MARK", result);
        Assert.True(TokenEstimator.FitsInBudget(result, 300), $"{TokenEstimator.Estimate(result)} tokens");
    }

    [Fact]
    public void OverBudget_HugeSummary_KeepsPromptAndClosesTags()
    {
        var caller = new CallerInfo { ModelHint = "claude-sonnet" };
        string raw = "Summary:\n" + Lines(500) + "\n\nPrompt:\nPROMPT-MARK";

        string result = new AnthropicAgentAdapter().AdaptContext(
            raw, caller, ContextFormat.AnthropicSonnet with { ContextTokenBudget = 300 });

        Assert.Contains("</workspace_summary>", result);
        Assert.Contains("PROMPT-MARK", result);
        Assert.True(TokenEstimator.FitsInBudget(result, 300));
    }

    [Fact]
    public void OverBudget_HugePrompt_IsCutInsideItsTags()
    {
        var caller = new CallerInfo { ModelHint = "claude-sonnet" };

        string result = new AnthropicAgentAdapter().AdaptContext(
            "Prompt:\nPROMPT-MARK\n" + Lines(500), caller, ContextFormat.AnthropicSonnet with { ContextTokenBudget = 300 });

        Assert.Contains("PROMPT-MARK", result);
        Assert.EndsWith("</current_request>", result);
        Assert.True(TokenEstimator.FitsInBudget(result, 300));
    }

    [Fact]
    public void Split_KeepsFencedBlockWithBlankLinesWhole()
    {
        const string code = "```csharp\nvar a = 1;\n\nvar b = 2;\n```";

        ParsedContextParts parts = ContextPartParser.Split($"Summary:\ns\n\nsee\n{code}\n\nPrompt:\nask");

        Assert.Equal(["see\n" + code], parts.History);
    }

    [Fact]
    public void Split_UnclosedFence_DoesNotSwallowThePrompt()
    {
        ParsedContextParts parts = ContextPartParser.Split("```\nopen\n\nthe prompt");

        Assert.Equal("the prompt", parts.Prompt);
    }

    [Fact]
    public void Haiku_DoesNotEditThePrompt()
    {
        const string prompt = "why this?\n```csharp\n// keep me\n\n\n\nx\n```";

        string result = new AnthropicAgentAdapter().AdaptContext(
            "Prompt:\n" + prompt, new CallerInfo { ModelHint = "claude-haiku" }, ContextFormat.AnthropicHaiku);

        Assert.Contains(prompt, result.ReplaceLineEndings("\n"));
    }

    private static AgentAdapterRegistry Registry()
    {
        return new AgentAdapterRegistry(
            [
                new AnthropicAgentAdapter(), new DeepSeekAgentAdapter(), new QwenAgentAdapter(),
                new OpenSourceAgentAdapter(), new CopilotClientAdapter(), new ContinueClientAdapter(),
                new CursorClientAdapter()
            ],
            Microsoft.Extensions.Logging.Abstractions.NullLogger<AgentAdapterRegistry>.Instance);
    }

    private static string Lines(int count)
    {
        return string.Join('\n', Enumerable.Repeat("a line of context", count));
    }

    private static string LongRaw()
    {
        return "Summary:\nshort\n\nOLDEST-TURN\n" + Lines(100) + "\n\nNEWEST-TURN\n\nPrompt:\nPROMPT-MARK";
    }
}
