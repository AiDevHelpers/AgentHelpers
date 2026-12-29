namespace AiDevHelpers.AgentHelpers.Core.Services;

/// <summary>
///     Fits a context into a token budget by section, so the user's prompt and the formatter's
///     tags survive. Drops the oldest history first, then shortens the summary, then the file
///     list, and only then the prompt itself.
/// </summary>
public static class ContextBudget
{
    private const string Notice = "[...context trimmed to fit token budget...]";

    // Covers the notice TokenEstimator.TrimToBudget appends, plus rounding.
    private const int TrimNoticeTokens = 16;

    /// <summary>
    ///     Renders <paramref name="parts" /> with <paramref name="render" />, trimming sections until
    ///     the result fits <paramref name="tokenBudget" />. A budget smaller than the formatter's own
    ///     wrapper text cannot be met.
    /// </summary>
    public static string Fit(ParsedContextParts parts, int tokenBudget, Func<ParsedContextParts, string> render)
    {
        string result = render(parts);
        IReadOnlyList<string> history = parts.History;
        for (int dropped = 1; dropped <= history.Count && !Fits(result); dropped++)
        {
            parts = parts with { History = [Notice, .. history.Skip(dropped)] };
            result = render(parts);
        }

        parts = Shrink(parts, parts.Summary, static (p, v) => p with { Summary = v });
        parts = Shrink(parts, parts.RequestedFiles, static (p, v) => p with { RequestedFiles = v });
        parts = Shrink(parts, parts.Prompt, static (p, v) => p with { Prompt = v });
        return render(parts);

        bool Fits(string text)
        {
            return TokenEstimator.FitsInBudget(text, tokenBudget);
        }

        ParsedContextParts Shrink(
            ParsedContextParts current, string value, Func<ParsedContextParts, string, ParsedContextParts> with)
        {
            int over = TokenEstimator.Estimate(render(current)) - tokenBudget;
            if (over <= 0 || value.Length <= Notice.Length)
            {
                return current;
            }

            int keep = TokenEstimator.Estimate(value) - over - TrimNoticeTokens;
            return with(current, keep > 0 ? TokenEstimator.TrimToBudget(value, keep) : Notice);
        }
    }

    /// <summary>
    ///     <see cref="Fit(ParsedContextParts,int,Func{ParsedContextParts,string})" /> for adapters that
    ///     pass the raw context through. Context within budget is returned unchanged.
    /// </summary>
    public static string Fit(string rawContext, int tokenBudget)
    {
        return TokenEstimator.FitsInBudget(rawContext, tokenBudget)
            ? rawContext
            : Fit(ContextPartParser.Split(rawContext), tokenBudget, Join);
    }

    private static string Join(ParsedContextParts parts)
    {
        List<string> sections = [];
        if (parts.Summary.Length > 0)
        {
            sections.Add("Summary:\n" + parts.Summary);
        }

        if (parts.RequestedFiles.Length > 0)
        {
            sections.Add("Requested files: " + parts.RequestedFiles);
        }

        sections.AddRange(parts.History);
        sections.Add("Prompt:\n" + parts.Prompt);
        return string.Join("\n\n", sections);
    }
}
