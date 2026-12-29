using AiDevHelpers.AgentHelpers.Anthropic;
using AiDevHelpers.AgentHelpers.Clients;
using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;
using AiDevHelpers.AgentHelpers.DeepSeek;
using AiDevHelpers.AgentHelpers.OpenSource;
using AiDevHelpers.AgentHelpers.Qwen;

namespace AiDevHelpers.AgentHelpers.Core.Tests;

public class SmellRegressionTests
{
    public static TheoryData<IAgentAdapter> Clients =>
        new(new CopilotClientAdapter(), new ContinueClientAdapter(), new CursorClientAdapter());

    [Theory]
    [MemberData(nameof(Clients))]
    public void ClientHeader_DoesNotClaimFilesWereSplit(IAgentAdapter adapter)
    {
        string result = adapter.AdaptContext("body", new CallerInfo(), adapter.GetFormat(new CallerInfo()));

        Assert.DoesNotContain("split", result);
        Assert.DoesNotContain("per-file limit allowed", result);
        Assert.DoesNotContain("[SUMMARY", result);
        Assert.EndsWith("body", result);
    }

    [Theory]
    [MemberData(nameof(Clients))]
    public void ClientOutput_IncludingHeader_StaysWithinBudget(IAgentAdapter adapter)
    {
        ContextFormat format = adapter.GetFormat(new CallerInfo()) with { ContextTokenBudget = 200 };
        string raw = string.Join('\n', Enumerable.Repeat("a line of context", 200));

        string result = adapter.AdaptContext(raw, new CallerInfo(), format);

        Assert.True(TokenEstimator.FitsInBudget(result, 200), $"{TokenEstimator.Estimate(result)} tokens");
    }

    [Theory]
    [InlineData("the address", "Respond with one of")]
    [InlineData("show me", "Respond with one of")]
    [InlineData("a prefix", "Respond with one of")]
    [InlineData("add a field", "Provide working code")]
    [InlineData("it has errors", "Provide working code")]
    [InlineData("how does it work", "Provide a clear explanation")]
    public void Qwen_OutputHint_MatchesWholeWords(string prompt, string expected)
    {
        string result = new QwenAgentAdapter().AdaptContext(
            "Prompt:\n" + prompt, new CallerInfo { ModelHint = "qwen3" }, ContextFormat.Qwen);

        Assert.Contains(expected, result);
    }

    [Theory]
    [InlineData("claude-sonnet", "one\n---\ntwo")]
    [InlineData("deepseek-r1", "one\n\ntwo")]
    [InlineData("deepseek-chat", "one\n\n---\ntwo")]
    [InlineData("qwen3", "one\n\n---\ntwo")]
    [InlineData("llama3", "one\n\n---\ntwo")]
    public void Formatters_SeparateHistoryEntries(string model, string expected)
    {
        IAgentAdapter[] adapters =
            [new AnthropicAgentAdapter(), new DeepSeekAgentAdapter(), new QwenAgentAdapter(), new OpenSourceAgentAdapter()];
        var caller = new CallerInfo { ModelHint = model };
        IAgentAdapter adapter = adapters.First(a => a.CanHandle(caller));

        string result = adapter.AdaptContext("one\n\ntwo\n\nPrompt:\nask", caller, adapter.GetFormat(caller));

        Assert.Contains(expected, result.ReplaceLineEndings("\n"));
    }
}
