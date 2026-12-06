# Engineering Standards

These rules apply to every change in this repository. They come from the design philosophy and the current plan:

#[[file:DESIGN_PHILOSOPHY.md]]
#[[file:CURRENT_PLAN.md]]

## Working on the plan

- `CURRENT_PLAN.md` is the single entry point for active work. Each PR implements one row of its section 12 and leaves the game working.
- If the code has to differ from the plan, update the plan in the same PR and say why in the PR description.
- Tick the plan checkboxes in the PR that completes them. Update "Next action".
- Don't add features, fallbacks or refactors the plan doesn't ask for. Note them in the PR description instead.

## Before writing code

- Find the nearest existing equivalent of what you're adding and follow its shape: naming, file location, registration in `VanillaMod`, test layout.
- If nothing in the codebase is equivalent, say so in the PR description and explain the chosen pattern.
- Core (`CardWars.Core`, `CardWars.BattleEngine`) holds generic machinery. Vanilla (`CardWars.BattleEngine.Vanilla`) holds game content and registers it through the same APIs any mod would use. Vanilla never gets a path that other mods can't use.

## Code rules

- No mutable static state, singletons or globals. Stateless static helpers and `static readonly` id constants are fine.
- Never use the null-forgiving operator `!`.
- No casts `(T)value` unless there is no alternative. Prefer pattern matching (`is T t`).
- No magic strings or numbers. Ids live in one place (`*Ids`, `*Bindings` classes, or a `static readonly ResourceId Id` on the type).
- No external libraries. Parsers, serializers and similar are written in-house.
- One way to do each thing. No fallback chains or extra guard paths that keep a single feature alive.
- Data-driven types are `record struct`s with `[property: DataTag]` parameters and a `[DataTagType(...)]` id. Handlers implement the matching `I*Handler<T>` and are registered in the owning mod's `OnLoad`.
- Errors in content are reported with the content id (and line and column for scripts). They never fail silently.
- Formatting follows `.editorconfig`: tabs, file-scoped namespaces, `System` usings first.

## Tests

- xUnit, in `src/CardWars.Tests`, mirroring the source folder (`Core/`, `Scripting/`, `Vanilla/`). Shared setup goes through `Tests/Support`.
- Test names use `Subject_ExpectedBehaviour`.
- Before refactoring code with thin coverage, add tests that pin the current behaviour.
- Refactor PRs must pass the existing tests with only id or path renames.

## Definition of done

A PR is ready only when all of these hold:

1. `dotnet build CardWars.sln` passes with no new warnings.
2. `dotnet test src/CardWars.Tests/CardWars.Tests.csproj` passes.
3. Vanilla content loads with no new errors or warnings.
4. Every code rule above holds for the diff.
5. The diff has been reviewed against this file and the plan, and the findings fixed.
6. The PR description lists what changed, which plan checkboxes it closes, any deviation from the plan, and how it was verified (including anything that could not be verified, such as the headless Godot run).
