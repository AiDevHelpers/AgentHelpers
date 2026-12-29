using System.Text;

namespace AiDevHelpers.AgentHelpers.Core.Services;

/// <summary>History rendering shared by the context formatters.</summary>
public static class HistoryAppendExtensions
{
    /// <summary>Appends each trimmed entry on its own line, with <paramref name="separator" /> lines between.</summary>
    public static void AppendHistory(this StringBuilder sb, IReadOnlyList<string> history, string separator)
    {
        for (int i = 0; i < history.Count; i++)
        {
            _ = sb.AppendLine(history[i].Trim());
            if (i < history.Count - 1)
            {
                _ = sb.AppendLine(separator);
            }
        }
    }
}
