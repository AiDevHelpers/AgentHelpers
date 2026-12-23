using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using System.Text.Json;

namespace AiDevHelpers.AgentHelpers.Anthropic;
/// <summary>
///     Reads the calling Claude Code chat's session id and title from its project folder.
///     The host writes <c>&lt;session id&gt;/custom-title.json</c> (field <c>customTitle</c>) and
///     <c>custom-title</c> lines in <c>&lt;session id&gt;.jsonl</c>; the JSON file wins when present.
/// </summary>
public static class ClaudeSessionInfo
{
    /// <summary>
    ///     Returns the session in <paramref name="projectDir" />: the one named by <paramref name="sessionId" />,
    ///     or the newest transcript when it is null. Returns null when no transcript is found.
    /// </summary>
    public static AgentSessionInfo? Get(string projectDir, string? sessionId = null)
    {
        if (!Directory.Exists(projectDir))
        {
            return null;
        }

        string? transcript = sessionId is null
            ? new DirectoryInfo(projectDir).EnumerateFiles("*.jsonl").OrderByDescending(f => f.LastWriteTimeUtc).FirstOrDefault()?.FullName
            : Path.Combine(projectDir, sessionId + ".jsonl");

        if (transcript is null || !File.Exists(transcript))
        {
            return null;
        }

        string id = Path.GetFileNameWithoutExtension(transcript);
        return new AgentSessionInfo(id, ReadTitle(projectDir, id, transcript));
    }

    private static string? ReadTitle(string projectDir, string sessionId, string transcript)
    {
        string titleFile = Path.Combine(projectDir, sessionId, "custom-title.json");
        if (File.Exists(titleFile))
        {
            string? fromFile = TryReadCustomTitle(File.ReadAllText(titleFile));
            if (fromFile is not null)
            {
                return fromFile;
            }
        }

        string? title = null;
        foreach (string line in File.ReadLines(transcript))
        {
            if (line.Contains("custom-title", StringComparison.Ordinal))
            {
                title = TryReadCustomTitle(line) ?? title;
            }
        }

        return title;
    }

    private static string? TryReadCustomTitle(string json)
    {
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("customTitle", out JsonElement value)
                && value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }
        }
        catch (JsonException)
        {
            // Not valid JSON: treat as no title.
        }

        return null;
    }
}


/// <summary>
///     Adapts concise context for Claude Sonnet, Opus, and Haiku.
///     Detection: matches when ClientInfo.Name is "claude-code" or "claude-ai",
///     or when the model hint contains "claude", "sonnet", "opus", or "haiku".
///     Formatting strategy:
///     - Wraps sections in XML tags for structured context parsing
///     - Orders stable content first (summary → files) for prompt-cache eligibility
///     - Haiku: aggressive trimming, no decoration
///     - Opus: larger token budget, adds a &lt;guidance&gt; block
/// </summary>
public sealed class AnthropicAgentAdapter : IAgentAdapter
{
    // Client names sent by Claude products in the MCP initialize handshake
    private static readonly HashSet<string> KnownClientNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "claude-code", "claude-ai", "claude", "claude-desktop", "cowork"
    };

    // Model name substrings that identify any Claude model
    private static readonly string[] ModelTokens = ["claude", "sonnet", "opus", "haiku"];
    public string Family => "Anthropic";
    public int Priority => 100;
    public AdapterKind Kind => AdapterKind.Model;

    public bool CanHandle(CallerInfo caller)
    {
        if (!string.IsNullOrEmpty(caller.ClientName) && KnownClientNames.Contains(caller.ClientName))
        {
            return true;
        }

        string hint = caller.ModelHint ?? "";
        return ModelTokens.Any(t => hint.Contains(t, StringComparison.OrdinalIgnoreCase));
    }

    public ContextFormat GetFormat(CallerInfo caller)
    {
        AnthropicVariant variant = DetectVariant(caller);
        return variant switch
        {
            AnthropicVariant.Haiku => ContextFormat.AnthropicHaiku,
            AnthropicVariant.Opus => ContextFormat.AnthropicOpus,
            _ => ContextFormat.AnthropicSonnet
        };
    }

    public string AdaptContext(string rawContext, CallerInfo caller, ContextFormat format)
    {
        AnthropicVariant variant = DetectVariant(caller);
        return AnthropicContextFormatter.Format(rawContext, variant, format);
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    internal static AnthropicVariant DetectVariant(CallerInfo caller)
    {
        string hint = caller.ModelHint ?? "";
        string client = caller.ClientName ?? "";
        string ua = caller.UserAgent ?? "";

        string combined = $"{hint} {client} {ua}";

        if (combined.Contains("haiku", StringComparison.OrdinalIgnoreCase))
        {
            return AnthropicVariant.Haiku;
        }

        if (combined.Contains("opus", StringComparison.OrdinalIgnoreCase))
        {
            return AnthropicVariant.Opus;
        }

        // claude-code defaults to Sonnet in most configurations
        return AnthropicVariant.Sonnet;
    }
}
