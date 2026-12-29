using AiDevHelpers.AgentHelpers.Anthropic;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.DeepSeek;
using AiDevHelpers.AgentHelpers.OpenSource;

namespace AiDevHelpers.AgentHelpers.Core.Tests;

public sealed class ClaudeSessionInfoTests : IDisposable
{
    private readonly string _projectDir = Path.Combine(AppContext.BaseDirectory, "claude-session-tests", Guid.NewGuid().ToString("N"));

    public ClaudeSessionInfoTests()
    {
        Directory.CreateDirectory(_projectDir);
    }

    public void Dispose()
    {
        Directory.Delete(_projectDir, recursive: true);
    }

    [Fact]
    public void Get_SeesTitleAppendedAfterAnEarlierRead_WhileTheHostHoldsTheFile()
    {
        string path = Path.Combine(_projectDir, "live.jsonl");
        using var host = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
        Write("{\"type\":\"custom-title\",\"customTitle\":\"one\"}\n");
        Assert.Equal("one", ClaudeSessionInfo.Get(_projectDir, "live")?.Title);

        Write("{\"type\":\"custom-title\",\"customTitle\":");
        Assert.Equal("one", ClaudeSessionInfo.Get(_projectDir, "live")?.Title);

        Write("\"two\"}\n");
        Assert.Equal("two", ClaudeSessionInfo.Get(_projectDir, "live")?.Title);

        void Write(string text)
        {
            host.Write(System.Text.Encoding.UTF8.GetBytes(text));
            host.Flush();
        }
    }

    [Fact]
    public void Get_NewestSession_ReturnsIdAndCustomTitle()
    {
        WriteTranscript("older", "{\"type\":\"user\"}");
        Thread.Sleep(20);
        WriteTranscript("newest", "{\"type\":\"user\"}");
        WriteTitleFile("newest", "Bridge caller id");

        var info = ClaudeSessionInfo.Get(_projectDir);

        Assert.NotNull(info);
        Assert.Equal("newest", info.SessionId);
        Assert.Equal("Bridge caller id", info.Title);
    }

    [Fact]
    public void Get_ExplicitSessionId_ReturnsThatSession()
    {
        WriteTranscript("older", "{\"type\":\"user\"}");
        Thread.Sleep(20);
        WriteTranscript("newest", "{\"type\":\"user\"}");
        WriteTitleFile("older", "Old chat");

        var info = ClaudeSessionInfo.Get(_projectDir, "older");

        Assert.NotNull(info);
        Assert.Equal("older", info.SessionId);
        Assert.Equal("Old chat", info.Title);
    }

    [Fact]
    public void Get_NoTitleFile_FallsBackToLastCustomTitleLineInTranscript()
    {
        WriteTranscript("abc", "{\"type\":\"custom-title\",\"customTitle\":\"First\",\"sessionId\":\"abc\"}\n{\"type\":\"custom-title\",\"customTitle\":\"Renamed\",\"sessionId\":\"abc\"}");

        var info = ClaudeSessionInfo.Get(_projectDir, "abc");

        Assert.NotNull(info);
        Assert.Equal("Renamed", info.Title);
    }

    [Fact]
    public void Get_NoTitleAnywhere_ReturnsNullTitle()
    {
        WriteTranscript("abc", "{\"type\":\"user\"}");

        var info = ClaudeSessionInfo.Get(_projectDir, "abc");

        Assert.NotNull(info);
        Assert.Null(info.Title);
    }

    [Fact]
    public void Get_NoTranscripts_ReturnsNull()
    {
        Assert.Null(ClaudeSessionInfo.Get(_projectDir));
    }

    private void WriteTranscript(string sessionId, string content)
    {
        File.WriteAllText(Path.Combine(_projectDir, sessionId + ".jsonl"), content + "\n");
    }

    private void WriteTitleFile(string sessionId, string title)
    {
        var folder = Path.Combine(_projectDir, sessionId);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "custom-title.json"), "{\"customTitle\":\"" + title + "\"}");
    }
}


public class VariantDetectionTests
{
    [Theory]
    [InlineData("claude-haiku-4-5")]
    [InlineData("CLAUDE-HAIKU-4-5")]
    public void Anthropic_HaikuHint_UsesHaikuFormat(string hint)
    {
        var adapter = new AnthropicAgentAdapter();
        var caller = new CallerInfo { ModelHint = hint };

        Assert.Equal(ContextFormat.AnthropicHaiku, adapter.GetFormat(caller));
    }

    [Fact]
    public void Anthropic_OpusHint_UsesOpusFormat()
    {
        var adapter = new AnthropicAgentAdapter();
        var caller = new CallerInfo { ModelHint = "claude-opus-4-1" };

        Assert.Equal(ContextFormat.AnthropicOpus, adapter.GetFormat(caller));
    }

    [Fact]
    public void Anthropic_SonnetHint_UsesSonnetFormat()
    {
        var adapter = new AnthropicAgentAdapter();
        var caller = new CallerInfo { ModelHint = "claude-sonnet-4-6" };

        Assert.Equal(ContextFormat.AnthropicSonnet, adapter.GetFormat(caller));
    }

    [Theory]
    [InlineData("deepseek-r1")]
    [InlineData("deepseek-reasoner")]
    public void DeepSeek_R1Hint_UsesR1Format(string hint)
    {
        var adapter = new DeepSeekAgentAdapter();
        var caller = new CallerInfo { ModelHint = hint };

        Assert.Equal(ContextFormat.DeepSeekR1, adapter.GetFormat(caller));
    }

    [Fact]
    public void DeepSeek_CoderHint_UsesV3Format()
    {
        // Coder shares the V3 ContextFormat; the variant changes the adapted output
        // (per-file language and path annotations), so compare the rendered context.
        var adapter = new DeepSeekAgentAdapter();
        var coder = new CallerInfo { ModelHint = "deepseek-coder-v2" };
        var v3 = new CallerInfo { ModelHint = "deepseek-chat" };
        const string raw = "Summary:\nhello\n\n```\n// a.cs\npublic class A {}\n```\n\nwhat is a.cs?";

        Assert.Equal(ContextFormat.DeepSeekV3, adapter.GetFormat(coder));
        Assert.NotEqual(
            adapter.AdaptContext(raw, v3, ContextFormat.DeepSeekV3),
            adapter.AdaptContext(raw, coder, ContextFormat.DeepSeekV3));
    }

    [Fact]
    public void OpenSource_GemmaHint_UsesGemmaFormat()
    {
        var adapter = new OpenSourceAgentAdapter();
        var caller = new CallerInfo { ModelHint = "gemma2" };

        Assert.Equal(ContextFormat.Gemma, adapter.GetFormat(caller));
    }

    [Theory]
    [InlineData("mistral-nemo")]
    [InlineData("mixtral-8x7b")]
    public void OpenSource_MistralHint_UsesMistralFormat(string hint)
    {
        var adapter = new OpenSourceAgentAdapter();
        var caller = new CallerInfo { ModelHint = hint };

        Assert.Equal(ContextFormat.Mistral, adapter.GetFormat(caller));
    }

    [Fact]
    public void OpenSource_LlamaHint_UsesLlamaFormat()
    {
        var adapter = new OpenSourceAgentAdapter();
        var caller = new CallerInfo { ModelHint = "llama3.2" };

        Assert.Equal(ContextFormat.Llama, adapter.GetFormat(caller));
    }
}
