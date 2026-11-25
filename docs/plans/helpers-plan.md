# Helpers plan (wip branch)

## Decisions (from user answers)
- Each helper has its own project and its own test project.
- Source control uses the Visual Studio and VS Code source control APIs through the IDE bridge. No git CLI wrapper.
- Output helper writes only through the IDE bridge (VS Output window and VS Code Output channel). It fails when no IDE is attached. No file fallback.
- User-facing strings live in .resx resources.
- Each helper embeds its full self-test .md. The bridge reads it by the Core assembly version.
- Package helper covers NuGet, npm, and pip.

## Units

1. **Core and shared config store**
   - Per-repo JSON config (for example `.agenthelpers/config.json`). Reuse it if it exists.
   - Stores output channel locations and preferred IDE, so the user is not asked again.
   - Tests: create, read, reuse, and preferred-IDE persistence.

2. **Localization base**
   - .resx resource setup per helper project. Embedded satellite files.
   - Rule: no user-facing or static return text in code outside resources.
   - Tests: resource lookup and a fallback to the neutral culture.

3. **Self-test docs**
   - Each helper embeds its `SelfTest.md`.
   - Bridge reads the doc by Core assembly version.
   - Tests: doc exists for each helper and matches the Core version.

4. **Source control helper**
   - Methods for common operations: status, diff, stage, commit, branch, checkout, pull, push, stash, log.
   - Calls VS and VS Code source control APIs through the bridge.
   - Tests: each method against a fake bridge; error paths.

5. **Output helper**
   - Create and open a named output channel in VS or VS Code through the bridge.
   - Log helper can target a channel instead of opening a terminal.
   - Channel map persisted in the per-repo config (unit 1).
   - Tests: create, open, write, and missing-IDE failure.

6. **Package helper**
   - Check that NuGet config (`NuGet.config`, `Directory.Build.props`), npm config (`package.json`, lockfile), and pip config (`pyproject.toml` or `requirements.txt`) exist for the project or solution.
   - Ensure required packages are installed: for .NET, analyzers (xUnit analyzers, Microsoft.CodeAnalysis.NetAnalyzers); for npm, lint and test tooling; for pip, lint and test tooling (for example ruff, pytest).
   - Method for full gate update and build to confirm packages are installed correctly.
   - Tests: missing config detected, missing package added, idempotent second run.

7. **Lint helper (extend)**
   - Verify lint config, `.editorconfig`, and formatter settings agree with each other and with the code format.
   - Tests: misaligned settings reported; aligned settings pass.

8. **Test helper (extend)**
   - Run only the tests affected by a change.
   - Tests: affected-test selection from a changed-file list.

9. **Gate helper**
   - Full gate: follow the `full-gate` skill steps (sync, detect stack, outdated check, clean, build, test, fix).
   - Lite gate: **not defined in the skill files. Needs the definition before this unit starts.**
   - Uses package helper, lint helper, and test helper.
   - Tests: step order, stop on first failure, lite vs full selection.

## Open items
- Lite gate definition (unit 9). Not found in `~/.claude/skills/`.
- Meaning of "the bridge should reference them in the Core DLL's version": assumed to mean the bridge reads the self-test doc keyed by the Core assembly version (unit 3).
- Which bridge provides the VS and VS Code APIs (assumed: the `sperry-ide-bridge` MCP tools).

## Rules for each unit
- TDD: write and run the failing test first, then implement.
- Build with `dotnet build -m:1` after a merge or clean.
- Lint must be clean before a unit is done.
