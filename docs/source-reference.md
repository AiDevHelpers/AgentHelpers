# Source reference

Reference for the public types in `src/`. The package bundles six projects:

| Project | Role |
| --- | --- |
| `AiDevHelpers.AgentHelpers.Core` | Contracts, caller detection, adapter registry, context budgeting |
| `AiDevHelpers.AgentHelpers.Anthropic` | Claude Sonnet, Opus, Haiku |
| `AiDevHelpers.AgentHelpers.DeepSeek` | DeepSeek R1, V3, Coder |
| `AiDevHelpers.AgentHelpers.Qwen` | Qwen 2.5, Qwen 3.x, QwQ |
| `AiDevHelpers.AgentHelpers.OpenSource` | Llama, Mistral/Mixtral, Gemma |
| `AiDevHelpers.AgentHelpers.Clients` | Client adapters for Continue, Copilot, and Cursor |

## Flow

1. `ICallerDetectionService.Detect` builds a `CallerInfo` from the request.
2. `AgentAdapterRegistry.ResolveBoth` picks one model adapter and one client adapter.
3. `IAgentAdapter.GetFormat` returns a `ContextFormat`. For client adapters, `ContextFormat.WithClientOverrides` merges it with the model format.
4. `IAgentAdapter.AdaptContext` formats the raw context. Model adapters delegate to a `*ContextFormatter`, and client adapters add a header and trim to the token budget.

## Core

### Contracts

- **`AdapterKind`** (enum): `Model` detects the AI model family. `Client` detects the calling app.
- **`IAgentAdapter`**: `Family`, `Priority`, `Kind`, `CanHandle(CallerInfo)`, `GetFormat(CallerInfo)`, `AdaptContext(rawContext, caller, format)`.
- **`ICallerDetectionService`**: `Detect(HttpContext, mcpClientName?, mcpClientVersion?)`. Returns the default `CallerInfo` on invalid-operation, format or argument errors; other exceptions propagate.

### Models

- **`AgentSessionInfo`** (record): the calling chat's `SessionId` and `Title`.
- **`CallerInfo`** (record): `ClientName`, `ClientVersion`, `ModelHint`, `UserAgent`, `Source`.
- **`DetectionSource`** (enum): `McpClientInfo`, `ModelHintHeader`, `UserAgent`, `OllamaConfig`, `Default`.
- **`ContextFormat`** (record): formatting flags, `ContextTokenBudget`, and client flags `WillAskForMissingContext` and `PerFileTokenLimit`. Predefined instances:

| Instance | Budget | Notes |
| --- | --- | --- |
| `AnthropicSonnet` | 80,000 | XML tags, prompt-cache ordering |
| `AnthropicOpus` | 120,000 | As Sonnet, larger budget |
| `AnthropicHaiku` | 40,000 | Short focused prompts |
| `Qwen` | 100,000 | Output schema and self-check |
| `DeepSeekR1` | 60,000 | No system prompt, no CoT |
| `DeepSeekV3` | 60,000 | XML and Markdown |
| `Llama` | 32,000 | Markdown headers |
| `Mistral` | 32,000 | Short focused prompts |
| `Gemma` | 32,000 | No system prompt |
| `Copilot` | 25,000 | 8,000 per-file limit, does not ask for missing context |
| `Continue` | 40,000 | 10,000 per-file limit, does not ask for missing context |
| `Cursor` | 60,000 | Asks for missing context |
| `Default` | 60,000 | Used when nothing matches |

`WithClientOverrides` takes `WillAskForMissingContext` and `PerFileTokenLimit` from the client format, and the lower of the two budgets (the model budget when the client format is `Default`). For `PerFileTokenLimit`, 0 means no limit, and when both sides set a limit the lower one wins.

### Services

- **`AgentAdapterRegistry`**: adapters are sorted by `Priority`, highest first.
  - `Resolve(caller)` returns the first adapter whose `CanHandle` is true, trying model adapters before client adapters, or `DefaultAdapter`.
  - `ResolveBoth(caller)` returns a `(model, client)` tuple. Either side falls back to `DefaultAdapter`.
- **`CallerDetectionService`**: detection waterfall, first match wins.
  1. MCP `clientName` (with `X-Model-Hint` or `X-LLM-Model` as the model hint)
  2. `X-Model-Hint` or `X-LLM-Model` header
  3. `User-Agent` header, matched against known model tokens. With no match, the whole value becomes the model hint.
  4. The configured Ollama model name, reached only when there is no `User-Agent`
  5. Empty default
- **`ContextPartParser.Split(raw)`**: splits raw context on blank lines (not those inside a closed code fence) into `Summary`, `RequestedFiles`, `History`, and `Prompt`. The prompt is everything after `Prompt:`, or else the last part. A summary paragraph after the first is read as history. Returns a `ParsedContextParts` record.
- **`TokenEstimator`**: `Estimate` (chars / 4), `FitsInBudget`, and `TrimToBudget`. `TrimToBudget` cuts at the last newline under the limit and appends `[...context trimmed to fit token budget...]`.
- **`ContextBudget.Fit`**: what the adapters use to trim. Drops the oldest history first, then shortens the summary, the file list, and last the prompt, keeping the formatter's tags closed.
- **`HistoryAppendExtensions.AppendHistory`**: writes history entries with a separator; the formatters share it.
- **`DefaultAgentAdapter`** (internal): priority `int.MinValue`, always matches, returns `ContextFormat.Default` and trims to budget.

### DI

- **`AddAgentHelpers(services, ollamaModelName = "")`** registers `ICallerDetectionService` and `AgentAdapterRegistry`.
- **`AddAdapter<TAdapter>()`** registers one `IAgentAdapter`. Chain it for each adapter.

```csharp
builder.Services
    .AddAgentHelpers(config.OllamaModel)
    .AddAdapter<AnthropicAgentAdapter>()
    .AddAdapter<QwenAgentAdapter>()
    .AddAdapter<DeepSeekAgentAdapter>()
    .AddAdapter<OpenSourceAgentAdapter>();
```

The client adapters in `Clients` (`ContinueClientAdapter`, `CopilotClientAdapter`, `CursorClientAdapter`) are not in the example above, so register them too if you want client-specific limits.

## Model adapters

Each model adapter has a priority, a `CanHandle` test on `ClientName` or `ModelHint`, a variant enum, and a formatter.

| Adapter | Priority | Matches | Variants | Formatter |
| --- | --- | --- | --- | --- |
| `AnthropicAgentAdapter` | 100 | Client `claude-code`, `claude-ai`, `claude`, `claude-desktop`, `cowork`; or hint contains `claude`, `sonnet`, `opus`, `haiku` | `Sonnet`, `Opus`, `Haiku` | `AnthropicContextFormatter` |
| `DeepSeekAgentAdapter` | 80 | Hint contains `deepseek` | `R1`, `V3`, `Coder` | `DeepSeekContextFormatter` |
| `QwenAgentAdapter` | 80 | Hint contains `qwen` or `qwq` | `Qwen2`, `Qwen3`, `Qwen3Thinking` | `QwenContextFormatter` |
| `OpenSourceAgentAdapter` | 60 | Hint contains `llama`, `mistral`, `mixtral`, `gemma` | `Llama`, `Mistral`, `Gemma` | `OpenSourceContextFormatter` |

Variant rules:

- **Anthropic:** `haiku` wins over `opus`, and anything else is `Sonnet`.
- **DeepSeek:** `r1` or `reasoner` is `R1`, `coder` is `Coder`, anything else is `V3`.
- **Qwen:** `qwq`, `thinking`, `plus`, or `qwen3.5` is `Qwen3Thinking`. `qwen3` is `Qwen3`. Anything else is `Qwen2`. `Qwen3Thinking` uses a 500,000-token budget.
- **OpenSource:** `gemma` is `Gemma`, `mistral` or `mixtral` is `Mistral`, anything else is `Llama`.

Each formatter is internal and exposes `Format(string rawContext, <Variant> variant, ContextFormat format)`. The Haiku variant strips code comments and extra blank lines from the summary and history, never from the prompt.

### Claude Code session info

`ClaudeSessionInfo.Get(projectDir, sessionId = null)` (in `Anthropic`) returns the `AgentSessionInfo` for a session, or the newest transcript when `sessionId` is null. The title comes from `<session id>/custom-title.json`, else the last `custom-title` line in the transcript. Transcript lines already read are cached.

## Client adapters (Clients)

Each client adapter derives from `ClientAdapterBase`, is `AdapterKind.Client`, and has priority 90. It matches on `ClientName` (case-insensitive), returns a fixed format, and prepends a short header. The header counts against the token budget. The adapters do not split files; `PerFileTokenLimit` is for the host to apply.

| Adapter | Matches | Format | Header note |
| --- | --- | --- | --- |
| `ContinueClientAdapter` | `continue`, `continue.dev`, `continuedev` | `Continue` (10 K per file) | Says context may have been trimmed and Continue won't fetch more |
| `CopilotClientAdapter` | `copilot`, `github-copilot`, `vscode-copilot`, `github.copilot`, `github copilot`, `copilot-chat` | `Copilot` (8 K per file) | Says context may have been trimmed and Copilot won't fetch more |
| `CursorClientAdapter` | `cursor`, `cursor-ide` | `Cursor` (asks for missing context) | Says context may have been trimmed and Cursor can re-read listed files |
