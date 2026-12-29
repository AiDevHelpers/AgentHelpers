using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;

using System.Text;
using System.Text.RegularExpressions;

namespace AiDevHelpers.AgentHelpers.Qwen;

/// <summary>
///     Formats raw concise context for Qwen models using Markdown section headers.
///     Output structure:
///     {role-priming line}
///     ## Workspace Summary          — if present
///     {summary}
///     ## Requested Files            — if present
///     {file list}
///     ## Conversation History       — if present
///     {history entries, separated by ---}
///     ## Current Request
///     {prompt}
///     ## Expected Output            — always (AddOutputSchema)
///     {output type hint}
///     ## Verification               — always (AddSelfCheck)
///     {self-check instruction}
///     Chain-of-thought instructions are omitted for Qwen3 and Qwen3Thinking variants.
/// </summary>
internal static partial class QwenContextFormatter
{
    private const RegexOptions WordOptions = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    [GeneratedRegex(@"\b(fix(es|ed|ing)?|bugs?|errors?|implement(s|ed|ing|ation)?|writ(e|es|ing)|add(s|ed|ing)?)\b", WordOptions)]
    private static partial Regex CodeWords();

    [GeneratedRegex(@"\b(explain(s|ed|ing)?|explanation|what|how|why|describe(s|d)?)\b", WordOptions)]
    private static partial Regex ExplainWords();

    [GeneratedRegex(@"\b(plan(s|ned|ning)?|design(s|ed|ing)?|architect(ure)?|structure(s|d)?)\b", WordOptions)]
    private static partial Regex PlanWords();

    [GeneratedRegex(@"\b(review(s|ed|ing)?|analy[sz](e|es|ed|ing|is)|check(s|ed|ing)?|audit(s|ed|ing)?)\b", WordOptions)]
    private static partial Regex ReviewWords();

    public static string Format(string rawContext, QwenVariant variant, ContextFormat format)
    {
        return ContextBudget.Fit(
            ContextPartParser.Split(rawContext), format.ContextTokenBudget, p => Render(p, variant, format));
    }

    private static string Render(ParsedContextParts parts, QwenVariant variant, ContextFormat format)
    {
        StringBuilder sb = new();

        // ── Role-priming ──────────────────────────────────────────────────────

        _ = sb.AppendLine(RolePrimingLine(variant));
        _ = sb.AppendLine();

        // ── Workspace summary ─────────────────────────────────────────────────

        if (!string.IsNullOrWhiteSpace(parts.Summary))
        {
            _ = sb.AppendLine("## Workspace Summary");
            _ = sb.AppendLine(parts.Summary.Trim());
            _ = sb.AppendLine();
        }

        // ── Requested files ───────────────────────────────────────────────────

        if (!string.IsNullOrWhiteSpace(parts.RequestedFiles))
        {
            _ = sb.AppendLine("## Requested Files");
            _ = sb.AppendLine(parts.RequestedFiles.Trim());
            _ = sb.AppendLine();
        }

        // ── Conversation history ──────────────────────────────────────────────

        if (parts.History.Count > 0)
        {
            _ = sb.AppendLine("## Conversation History");
            sb.AppendHistory(parts.History, "\n---");

            _ = sb.AppendLine();
        }

        // ── Current request ───────────────────────────────────────────────────

        _ = sb.AppendLine("## Current Request");
        _ = sb.AppendLine(parts.Prompt.Trim());
        _ = sb.AppendLine();

        // ── Output schema (AddOutputSchema = true for all Qwen) ───────────────

        if (format.AddOutputSchema)
        {
            _ = sb.AppendLine("## Expected Output");
            _ = sb.AppendLine(OutputSchemaHint(parts.Prompt));
            _ = sb.AppendLine();
        }

        // ── Chain-of-thought (Qwen2 only) ─────────────────────────────────────

        if (variant == QwenVariant.Qwen2 && !format.AvoidChainOfThought)
        {
            _ = sb.AppendLine("Work through the problem step by step before writing your final answer.");
            _ = sb.AppendLine();
        }

        // ── Self-check (AddSelfCheck = true for all Qwen) ────────────────────

        if (format.AddSelfCheck)
        {
            _ = sb.AppendLine("## Verification");
            _ = sb.AppendLine("Before finalising your response, verify each specific claim against " +
                          "the context above. Correct any inaccuracies silently.");
        }

        return sb.ToString().TrimEnd();
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static string RolePrimingLine(QwenVariant variant)
    {
        return variant switch
        {
            QwenVariant.Qwen3Thinking =>
                "You are an expert software engineering assistant with deep reasoning capabilities. " +
                "Apply your full analytical process to the task below.",

            QwenVariant.Qwen3 =>
                "You are an expert software engineering assistant. " +
                "Be precise, thorough, and grounded in the provided context.",

            _ => // Qwen2
                "You are Qwen, an expert software engineering assistant created by Alibaba Cloud. " +
                "Be precise, thorough, and grounded in the provided context."
        };
    }

    /// <summary>
    ///     Infers the most likely output type from the prompt text to seed the output schema hint.
    ///     Falls back to a general "code | explanation | plan | analysis" menu.
    /// </summary>
    private static string OutputSchemaHint(string prompt)
    {
        if (CodeWords().IsMatch(prompt))
        {
            return "Provide working code with a brief explanation of the changes made.";
        }

        if (ExplainWords().IsMatch(prompt))
        {
            return "Provide a clear explanation grounded in the context above.";
        }

        if (PlanWords().IsMatch(prompt))
        {
            return "Provide a structured plan with numbered steps and rationale.";
        }

        if (ReviewWords().IsMatch(prompt))
        {
            return "Provide a structured analysis listing findings and recommendations.";
        }

        // General fallback
        return "Respond with one of: code with explanation | clear explanation | numbered plan | structured analysis.";
    }
}
