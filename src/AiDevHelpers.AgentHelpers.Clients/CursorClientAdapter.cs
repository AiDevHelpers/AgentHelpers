using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;

namespace AiDevHelpers.AgentHelpers.Clients;

/// <summary>
///     Adapts context for Cursor IDE.
///     Detection: <c>ClientName</c> matches "cursor" from the MCP initialize handshake.
///     Key behaviour differences:
///     - Cursor WILL re-read files independently, writing large tool output to temp files
///     and seeking selectively.  <see cref="ContextFormat.WillAskForMissingContext" /> = true.
///     - After its context window fills, Cursor does a lossy summarisation pass — crucial
///     details can be lost.  Prefer fewer, complete files over many shallow summaries.
///     - Cursor only has access to a file outline + small cursor-region for large files;
///     always include full content for files the user is actively editing.
///     - Underlying model varies; use Markdown headers (works universally).
/// </summary>
public sealed class CursorClientAdapter : ClientAdapterBase
{
    private const string Header =
        "## AiDevHelpers Context\n" +
        "> Context may have been trimmed to fit a token budget.\n" +
        "> Cursor can re-read any file listed below for full content.\n" +
        "> Prefer full reads for files you are actively editing.\n\n";

    public CursorClientAdapter()
        : base("Cursor", ContextFormat.Cursor, Header, "cursor", "cursor-ide")
    {
    }
}
