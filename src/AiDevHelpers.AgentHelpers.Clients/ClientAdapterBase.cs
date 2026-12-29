using AiDevHelpers.AgentHelpers.Core.Contracts;
using AiDevHelpers.AgentHelpers.Core.Models;
using AiDevHelpers.AgentHelpers.Core.Services;

namespace AiDevHelpers.AgentHelpers.Clients;

/// <summary>
///     Shared behaviour of the client application adapters: detection by MCP client name, and a
///     short header placed before the context. The header counts against the token budget.
///     <see cref="ContextFormat.PerFileTokenLimit" /> is for the host to apply when it builds the
///     context; these adapters do not split files.
/// </summary>
public abstract class ClientAdapterBase : IAgentAdapter
{
    private readonly HashSet<string> _clientNames;
    private readonly ContextFormat _format;
    private readonly string _header;

    protected ClientAdapterBase(string family, ContextFormat format, string header, params string[] clientNames)
    {
        Family = family;
        _format = format;
        _header = header;
        _clientNames = new HashSet<string>(clientNames, StringComparer.OrdinalIgnoreCase);
    }

    public string Family { get; }
    public int Priority => 90;
    public AdapterKind Kind => AdapterKind.Client;

    public bool CanHandle(CallerInfo caller)
    {
        return !string.IsNullOrEmpty(caller.ClientName) && _clientNames.Contains(caller.ClientName);
    }

    public ContextFormat GetFormat(CallerInfo caller)
    {
        return _format;
    }

    public string AdaptContext(string rawContext, CallerInfo caller, ContextFormat format)
    {
        string full = _header + rawContext;
        if (TokenEstimator.FitsInBudget(full, format.ContextTokenBudget))
        {
            return full;
        }

        // The extra token covers rounding when header and context are estimated separately.
        int budget = format.ContextTokenBudget - TokenEstimator.Estimate(_header) - 1;
        return _header + ContextBudget.Fit(rawContext, Math.Max(0, budget));
    }
}
