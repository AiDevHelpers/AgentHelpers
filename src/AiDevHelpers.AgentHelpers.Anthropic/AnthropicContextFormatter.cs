using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;

using System.Text;
using System.Text.RegularExpressions;

namespace AiDevHelpers.AgentHelpers.Anthropic;

/// <summary>
///     Formats raw concise context into Claude-optimised XML-tagged sections.
///     Raw context structure (parts joined with "\n\n" by LocalContextService):
///     [optional] "Summary:\n{text}"
///     [optional] "Requested files: {csv}"
///     [0-5]      recent history strings
///     [1]        the user prompt (last element)
///     Output structure (stable parts first for prompt-cache eligibility):
///     &lt;workspace_summary&gt;…&lt;/workspace_summary&gt;        — summary if present
///     &lt;requested_files&gt;…&lt;/requested_files&gt;           — file list if present
///     &lt;conversation_history&gt;…&lt;/conversation_history&gt; — recent history if present
///     &lt;current_request&gt;…&lt;/current_request&gt;           — the user prompt
///     [Opus only] &lt;guidance&gt;…&lt;/guidance&gt;
/// </summary>
internal static class AnthropicContextFormatter
{
    private static readonly HashSet<string> HashCommentLanguages = new(StringComparer.OrdinalIgnoreCase)
    {
        "bash", "sh", "shell", "zsh", "python", "py", "ruby", "yaml", "yml", "toml", "powershell", "pwsh", "ps1"
    };

    public static string Format(string rawContext, AnthropicVariant variant, ContextFormat format)
    {
        ParsedContextParts parts = ContextPartParser.Split(rawContext);

        // Haiku trims the background only: the prompt may hold code the user is asking about.
        if (variant == AnthropicVariant.Haiku)
        {
            parts = parts with
            {
                Summary = HaikuPreprocess(parts.Summary),
                History = [.. parts.History.Select(HaikuPreprocess)]
            };
        }

        return ContextBudget.Fit(parts, format.ContextTokenBudget, p => Render(p, variant));
    }

    private static string Render(ParsedContextParts parts, AnthropicVariant variant)
    {
        StringBuilder sb = new();

        // ── Stable prefix (cache-eligible) ────────────────────────────────────

        if (!string.IsNullOrWhiteSpace(parts.Summary))
        {
            _ = sb.AppendLine("<workspace_summary>");
            _ = sb.AppendLine(parts.Summary.Trim());
            _ = sb.AppendLine("</workspace_summary>");
            _ = sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(parts.RequestedFiles))
        {
            _ = sb.AppendLine("<requested_files>");
            _ = sb.AppendLine(parts.RequestedFiles.Trim());
            _ = sb.AppendLine("</requested_files>");
            _ = sb.AppendLine();
        }

        // ── Dynamic suffix (changes per call) ────────────────────────────────

        if (parts.History.Count > 0)
        {
            _ = sb.AppendLine("<conversation_history>");
            sb.AppendHistory(parts.History, "---");

            _ = sb.AppendLine("</conversation_history>");
            _ = sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(parts.Prompt))
        {
            _ = sb.AppendLine("<current_request>");
            _ = sb.AppendLine(parts.Prompt.Trim());
            _ = sb.AppendLine("</current_request>");
        }

        // ── Opus: strategy hint ───────────────────────────────────────────────

        if (variant == AnthropicVariant.Opus)
        {
            _ = sb.AppendLine();
            _ = sb.AppendLine("<guidance>");
            _ = sb.AppendLine("Analyse the workspace context thoroughly before responding.");
            _ = sb.AppendLine("Prioritise correctness and completeness over brevity.");
            _ = sb.AppendLine("</guidance>");
        }

        return sb.ToString().TrimEnd();
    }

    // ── Haiku pre-processing ──────────────────────────────────────────────────

    /// <summary>
    ///     Reduces the token count of the summary and history (never the prompt) for Haiku by:
    ///     - Stripping single-line code comments (// …, # …) from inline code snippets
    ///     - Collapsing runs of 3+ blank lines to a single blank line
    ///     - Removing trailing whitespace per line
    /// </summary>
    private static string HaikuPreprocess(string text)
    {
        // Strip trailing spaces
        text = Regex.Replace(text, @"[ \t]+$", "", RegexOptions.Multiline);

        // Strip single-line comments inside fenced code blocks only
        // (avoids stripping # headers in markdown)
        text = StripCodeComments(text);

        // Collapse 3+ consecutive blank lines → single blank line
        text = Regex.Replace(text, @"(\r?\n){3,}", "\n\n");

        return text;
    }

    private static string StripCodeComments(string text)
    {
        // Only strip comments inside fenced code blocks (``` ... ```)
        return ContextPartParser.CodeFence().Replace(
            text.ReplaceLineEndings("\n"),
            m =>
            {
                // "#" starts a comment only in some languages; in C# it is a directive.
                string marker = HashCommentLanguages.Contains(m.Groups["lang"].Value.Trim()) ? "#(?!!)" : "//";
                string inner = Regex.Replace(m.Value, $@"(?m)^[ \t]*{marker}[^\n]*$", "");
                return Regex.Replace(inner, @"\n{2,}", "\n");
            });
    }
}
