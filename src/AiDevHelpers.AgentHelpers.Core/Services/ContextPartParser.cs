using System.Text.RegularExpressions;

namespace AiDevHelpers.AgentHelpers.Core.Services;

/// <summary>
///     Splits raw concise context (as joined by LocalContextService) into its named sections.
///     Raw context structure — parts joined with "\n\n":
///     [optional] "Summary:\n{text}"
///     [optional] "Requested files: {csv}"
///     [0-5]      recent history strings
///     [1]        the user prompt: "Prompt:" then the text, blank lines allowed.
///     Without the marker, the last paragraph is taken as the prompt.
///     Shared by every AiDevHelpers.AgentHelpers.* context formatter (Anthropic, Qwen, DeepSeek,
///     OpenSource) — this parsing logic was previously duplicated verbatim across all four.
/// </summary>
public static partial class ContextPartParser
{
    private const string PromptMarker = "Prompt:";

    /// <summary>
    ///     Matches one fenced code block. Both fences must start a line, so a closing fence is never
    ///     read as the next block's opening. Groups: <c>lang</c> (info string) and <c>body</c>.
    ///     Expects LF line endings.
    /// </summary>
    [GeneratedRegex(@"^```(?<lang>[^\n`]*)\n(?<body>.*?)^```[ \t]*$", RegexOptions.Multiline | RegexOptions.Singleline)]
    public static partial Regex CodeFence();

    public static ParsedContextParts Split(string raw)
    {
        raw = raw.ReplaceLineEndings("\n");

        // Everything after a paragraph starting "Prompt:" is the prompt, blank lines included.
        string? markedPrompt = null;
        int marker = raw.StartsWith(PromptMarker, StringComparison.Ordinal)
            ? 0
            : raw.IndexOf("\n\n" + PromptMarker, StringComparison.Ordinal);
        if (marker >= 0)
        {
            markedPrompt = raw[(raw.IndexOf(PromptMarker, marker, StringComparison.Ordinal) + PromptMarker.Length)..].Trim();
            raw = raw[..marker];
        }

        List<string> parts = Paragraphs(raw);

        string summary = "";
        string requestedFiles = "";
        List<string> history = [];

        foreach (string part in parts)
        {
            if (part.StartsWith("Summary:", StringComparison.OrdinalIgnoreCase))
            {
                summary = part["Summary:".Length..].Trim();
            }
            else if (part.StartsWith("Requested files:", StringComparison.OrdinalIgnoreCase))
            {
                requestedFiles = part["Requested files:".Length..].Trim();
            }
            else
            {
                // All remaining parts are history entries or the final prompt.
                history.Add(part);
            }
        }

        // Without a marker, the last element is the user's prompt; everything before it is history.
        string prompt = markedPrompt ?? "";
        if (markedPrompt is null && history.Count > 0)
        {
            prompt = history[^1];
            history.RemoveAt(history.Count - 1);
        }

        return new ParsedContextParts(summary, requestedFiles, history, prompt);
    }

    /// <summary>Splits on blank lines, except those inside a closed code fence.</summary>
    private static List<string> Paragraphs(string text)
    {
        MatchCollection fences = CodeFence().Matches(text);
        List<string> paragraphs = [];
        int start = 0;
        int fence = 0;

        for (int i = text.IndexOf("\n\n", StringComparison.Ordinal);
             i >= 0;
             i = text.IndexOf("\n\n", i + 2, StringComparison.Ordinal))
        {
            while (fence < fences.Count && fences[fence].Index + fences[fence].Length <= i)
            {
                fence++;
            }

            if (fence < fences.Count && fences[fence].Index < i)
            {
                continue;
            }

            Add(text[start..i]);
            start = i + 2;
        }

        Add(text[start..]);
        return paragraphs;

        void Add(string paragraph)
        {
            string trimmed = paragraph.Trim();
            if (trimmed.Length > 0)
            {
                paragraphs.Add(trimmed);
            }
        }
    }
}

/// <summary>Result of <see cref="ContextPartParser.Split" /> — see that method for field semantics.</summary>
public sealed record ParsedContextParts(
    string Summary,
    string RequestedFiles,
    IReadOnlyList<string> History,
    string Prompt);
