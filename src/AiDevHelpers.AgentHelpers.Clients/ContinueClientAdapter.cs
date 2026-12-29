using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;

namespace AiDevHelpers.AgentHelpers.Clients;

/// <summary>
///     Adapts context for Continue.dev (VS Code / JetBrains extension).
///     Detection: <c>ClientName</c> matches "continue" from the MCP initialize handshake.
///     Key behaviour differences:
///     - Continue errors when a file context provider returns content above ~12 K tokens
///     (~400 lines).  <see cref="ContextFormat.PerFileTokenLimit" /> is set to 10 K to
///     stay safely below this threshold.
///     - Continue will NOT ask for missing content if a file was truncated; it treats the
///     received content as complete.
///     - Underlying model varies (user-configured); we use a safe, generic Markdown format.
/// </summary>
public sealed class ContinueClientAdapter : ClientAdapterBase
{
    private const string Header =
        "## AiDevHelpers Context\n" +
        "> ⚠ Context may have been trimmed to fit a token budget. Continue will NOT\n" +
        "> auto-fetch missing content — request specific files explicitly if you need more.\n\n";

    public ContinueClientAdapter()
        : base("Continue", ContextFormat.Continue, Header, "continue", "continue.dev", "continuedev")
    {
    }
}
