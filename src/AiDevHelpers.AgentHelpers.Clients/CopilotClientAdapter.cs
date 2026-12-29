using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;

namespace AiDevHelpers.AgentHelpers.Clients;

/// <summary>
///     Adapts context for GitHub Copilot (VS Code / Copilot Chat / Copilot CLI).
///     Detection: <c>ClientName</c> matches "copilot", "github-copilot", "vscode-copilot",
///     or "github.copilot" from the MCP initialize handshake.
///     Key behaviour differences from generic agents:
///     - Copilot silently drops content above ~8 K tokens per tool response by relevance
///     priority — it does NOT ask for missing content.
///     - Reserves ~30–35 % of its context window as output buffer; effective context is
///     ~130 K on a 192 K window but only ~25 K reaches us via an MCP response cap.
///     - Always label summaries explicitly; never send a partial file without a
///     [SUMMARY — N lines] header.
/// </summary>
public sealed class CopilotClientAdapter : ClientAdapterBase
{
    private const string Header =
        "## AiDevHelpers Context\n" +
        "> ⚠ Content below was built by the AiDevHelpers MCP server.\n" +
        "> It may have been trimmed to fit a token budget. Copilot will NOT auto-fetch\n" +
        "> missing detail — request specific files explicitly if you need more.\n\n";

    public CopilotClientAdapter()
        : base("Copilot", ContextFormat.Copilot, Header,
            "copilot", "github-copilot", "vscode-copilot", "github.copilot", "github copilot", "copilot-chat")
    {
    }
}

