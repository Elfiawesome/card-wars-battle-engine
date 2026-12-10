# Current Plan: Namespaced Content, Typed Providers, and CWS

## Goal

Replace the current mod-content identity and reference system with a namespaced, load-order-driven provider system, then finish the data-driven scripting layer on top of it.

The result should let a mod:

- publish content under any namespace
- override content from a mod it depends on
- replace data/content from an earlier mod
- provide C#, JSON, or CWS implementations for the same content ID
- expose typed definitions to the systems that consume them
- use inline CWS expressions where JSON is too verbose

The engine and client must remain deterministic, moddable, session-owned, and free of global/static state.

## Scope

This plan covers:

- mod content paths and namespace identity
- content loading order and override semantics
- typed content provider registries
- `ContentPointer` resolution
- `.json` and `.cws` content parity
- CWS expression/instruction compilation
- functions
- updating current consumers such as behaviours, attacks, and hero lose conditions
- performance and validation requirements

## Non-Goals

- No legacy content-path compatibility. Development content and tests move to the new layout immediately.
- No JSON deep-merge system. Replacement is the default. Special append/merge behaviour belongs to the specific content domain only if it is explicitly needed.
- No Godot UI work in this plan. The existing card/UI work waits.
- No hot reload guarantee. The architecture should not prevent it, but it is not part of this plan.
- No new external libraries.
- No static caches, global registries, or service locators.

## Invariants

These are non-negotiable design constraints.

1. Content identity is `namespace + relative path`, not the mod ID.
2. Namespaced paths are mandatory:
   `content/<root>/<namespace>/...`
3. C# registrations, JSON definitions, and CWS definitions all participate in the same mod load order.
4. A later loaded mod overrides an earlier loaded provider for the same content ID.
5. Source type does not imply precedence. C# does not automatically beat data, and data does not automatically beat C#.
6. Within one mod, duplicate IDs with the same file extension are a load error. Different extensions may coexist and are selected by the consumer. Cross-mod collisions are intentional overrides and are logged.
7. Replacement is the default override behaviour. Domain-specific append/merge semantics are implemented by that domain, not by the generic loader.
8. `.json` and `.cws` files in the same content category must produce the same typed runtime definition.
9. CWS compiles into the existing `IExpression`/`IInstruction` AST; do not create a second evaluator.
10. Content registries store typed definitions or typed providers, not raw source strings.
11. Consumers decide how a resolved provider is executed. Registries only resolve providers.
12. Caches are application/session-owned. No static caches.
13. Vanilla is not special. It uses the same content/provider APIs as every other mod.
14. Missing or invalid content is logged and fails safely; it must not silently fall through to unrelated defaults.
15. The engine keeps its current authoritative model: server simulation, block batches to clients, no client-side canonical state.

## Target Architecture

### 1. Content paths

Every mod content root uses this layout:

```text
<mod>/content/battle/<namespace>/...
<mod>/content/server/<namespace>/...
<mod>/content/client/<namespace>/...
```

Assets under battle content use:

```text
<mod>/content/battle/<namespace>/assets/...
```

Examples:

```text
cardwars/content/battle/cardwars/cards/spells/bandage.json
test_mod/content/battle/cardwars/cards/spells/bandage.json
test_mod/content/server/cardwars/profiles/starter.json
```

The content ID is:

```text
<namespace>:<relative path without extension>
```

So:

```text
content/battle/cardwars/cards/spells/bandage.json
```

becomes:

```text
cardwars:cards/spells/bandage
```

### 2. Mod load order and override

`ModRepository` already resolves dependencies and load order. Content and code registration must follow that order.

The loading pipeline should be:

```text
discover mods
resolve dependencies/load order
load assemblies
for each mod in load order:
    register that mod's C# content
    load that mod's JSON/CWS content
```

The exact within-mod order should be fixed and documented. The recommended policy is:

- same mod registering the same ID and extension more than once: error
- later mod registering an existing ID: override and log both sources

The load metadata must be preserved for diagnostics:

```text
ResourceId
SourceModId
LoadOrder
ContentExtension
RelativePath
```

This metadata should be available in provider entries and load logs.

### 3. `ModContentResult`

Extend the content result with enough identity information:

```csharp
public sealed class ModContentResult
{
    public required ResourceId Id;
    public required string SourceModId;
    public required string Namespace;
    public required string[] Category;
    public required string RelativePath;
    public required int LoadOrder;
    public required string Extension;
    public required StoragePath FilePath;
}
```

`Category` must exclude the namespace segment.

### 4. Existing registries

Use the existing domain registries. Do not introduce a parallel content-provider registry.

`RegistryFactory<TId, T>` should support both:

```csharp
void Register<TImplementation>(TId id) where TImplementation : T, new();
void Register(TId id, Func<T> factory);
T? Create(TId id);
```

- C# behaviours use the type registration overload.
- Content behaviours use the factory overload with a compiled `BehaviourDefinition`.
- `Transaction` continues to use `Registry.Behaviours.Create(id)`.
- The registry stores the final ID ? factory mapping. It does not know about mod order or file extensions.
- The content loader filters/compiles supported extensions and registers in mod load order.

The same pattern applies to other domain registries only when they need factories. Do not add a provider layer for every registry by default.

### 5. `ContentPointer`

Keep `ContentPointer` as a data-only reference:

```csharp
public readonly record struct ContentPointer(
    [DataTag("resource")] ResourceId? Resource = null,
    [DataTag("definition")] CompoundTag? Definition = null
);
```

Resolution rules:

- `Resource`: resolve through the existing domain registry using the content ID.
- `Definition`: parse the inline JSON definition into the domain's typed definition.

The resolver belongs to the consumer/domain. A behaviour does not use an attack resolver, and an attack does not use a behaviour resolver.

### 6. CWS

CWS is a source representation of the existing AST, not a new execution model.

```text
CWS source -> existing IExpression / IInstruction objects
```

The compiler should cover the current expression/instruction surface before adding new language features.

Initial expression support:

- literals
- variables
- member access
- indexing
- arithmetic
- comparisons
- boolean logic
- conditional
- calls
- construct
- list/object literals

Initial instruction support:

- declare
- set
- if/else
- while
- for
- for-each
- stage block
- stage blocks
- commit
- raise
- return
- break
- continue
- wait
- log

CWS file categories:

```text
content/battle/<namespace>/behaviours/*.cws
content/battle/<namespace>/functions/*.cws
content/battle/<namespace>/expressions/*.cws
content/battle/<namespace>/conditions/*.cws
```

The corresponding `.json` files are valid alternatives and must produce the same typed definition.

The CWS compiler belongs in the battle-engine data-driven layer, not in the Godot client.

### 7. Functions

Functions are content-provided or C#-provided implementations of `IDataDrivenFunction`.

```text
content/battle/<namespace>/functions/foo.cws
content/battle/<namespace>/functions/foo.json
```

A content function can:

- declare parameters
- execute instructions
- return a `DataTag`

C# functions remain fast-path implementations of the same interface.

The function registry uses the same load-order/provider rules as every other content type.

### 9. Consumers

Update consumers one domain at a time.

Behaviour resolution:

```text
Transaction
  -> resolve ContentPointer
  -> get C# behaviour provider or BehaviourDefinition
  -> create the behaviour
  -> execute
```

Attack resolution:

```text
AttackResolver
  -> resolve ContentPointer
  -> get attack provider/definition
```

Hero condition resolution:

```text
HeroLoseConditionEvaluator
  -> resolve ContentPointer
  -> get C# condition or expression provider
  -> evaluate with the existing expression runtime
```

No consumer should parse raw `.cws` or raw JSON itself.

## Performance Strategy

The primary risk is repeated parsing/allocation, not card count by itself.

Required optimizations:

- compile CWS once at content load
- deserialize JSON once at content load
- cache content definitions by ID
- cache inline definitions/scripts by source/hash
- share definitions by content ID across cards
- create behaviour runtime state only when execution starts
- avoid calling `DataTags.FromTag` on the same pointer during every event
- keep caches session-owned

Add a synthetic large-catalog test (1000 card definitions using shared providers) and measure:

- load time
- memory after load
- repeated behaviour execution overhead

## Implementation Phases

### Phase 0 — Documentation and baseline

- Replace the old plan with this plan.
- Update architecture docs for namespaced content, provider ordering, and CWS.
- Record the same-mod duplicate-ID policy.
- Establish a baseline for current build/tests/content loading.

Acceptance:

- Docs and current code agree on the plan.
- Build and tests are green before structural changes.

### Phase 1 — Namespaced content and deterministic overrides

Tasks:

- Change `ModRepository` path parsing to require `content/<root>/<namespace>/...`.
- Strip the namespace from `Category`.
- Build `ResourceId` from the folder namespace.
- Add `SourceModId`, `LoadOrder`, and file-extension metadata.
- Update battle assets to `<namespace>/assets/...`.
- Update client pack handling if needed.
- Migrate `cardwars` and `test_mod` content to the new layout.
- Update tests that assert paths/content IDs.

Acceptance:

- A test mod can override a vanilla card by using the same namespace and relative path.
- Content from a later mod wins.
- Duplicate IDs with the same extension within one mod fail with a clear error.
- Assets resolve through their namespaced resource IDs.
- No legacy path fallback exists.

### Phase 2 — Typed provider registries and content resolution

Tasks:

- Extend `RegistryFactory` with a `Register(id, Func<T>)` factory overload.
- Register C# behaviours through the existing `BattleEngineRegistry.Behaviours` registry.
- Register compiled content behaviours through the same registry.
- Add domain-specific resolution through `ContentPointer` where needed.
- Update `Transaction`, `AttackResolver`, and `HeroLoseConditionEvaluator`.
- Keep registration order as the override order; do not add load-order metadata to registries.
- Ensure registries remain session-owned.

Acceptance:

- A content behaviour can replace a C# behaviour from an earlier mod.
- A later C# behaviour can replace an earlier content behaviour.
- Cross-domain resolution never mixes attack/behaviour/condition types.
- Missing providers fail with a useful error.

### Phase 3 — JSON/CWS dual loaders

Tasks:

- Add a content-category loader that accepts `.json` and `.cws`.
- Compile both into the same typed definitions.
- Reject duplicate IDs with the same extension within one mod; consumers choose between supported extensions.
- Add shared compile/parse cache.
- Add tests for JSON/CWS parity.

Acceptance:

- A behaviour authored in `.json` and `.cws` produces equivalent runtime definitions.
- An expression authored in `.json` and `.cws` produces equivalent AST.
- Unsupported categories/extensions are reported clearly.

### Phase 4 — CWS expression compiler

Tasks:

- Implement lexer/parser/source-location errors.
- Compile expressions into the existing `IExpression` records.
- Validate unknown variables/functions and malformed expressions at load time.

Acceptance:

- CWS expressions evaluate identically to equivalent JSON expressions.
- Parse errors identify file and location.

### Phase 5 — CWS instructions, behaviours, and functions

Tasks:

- Implement instruction parsing.
- Compile behaviour definitions.
- Implement content function definitions with parameters and return values.
- Register functions through the existing function registry.
- Convert one existing trivial behaviour as a proof.

Acceptance:

- A CWS behaviour can stage/commit blocks and wait for input.
- A CWS function can take arguments and return a `DataTag`.
- C# and CWS providers can override each other by load order.
- Existing behaviour tests still pass.

### Phase 6 — Performance and cleanup

Tasks:

- Remove per-event re-parsing of definitions.
- Cache compiled CWS/JSON definitions.
- Add large-catalog load/execution tests.
- Review provider lookup hot paths.
- Remove obsolete content conventions and tests.
- Update `CURRENT_PLAN.md` status and architecture docs.

Acceptance:

- No repeated parsing in normal event execution.
- Load time and memory are measured and documented.
- Full build, tests, and headless verification pass.

## Migration Checklist

- [ ] Move all `cardwars` content into namespaced folders.
- [ ] Move all `test_mod` content into namespaced folders.
- [ ] Move battle assets into `<namespace>/assets`.
- [ ] Update server/client content loading paths.
- [ ] Update card/back and content tests.
- [ ] Update `Project Design.md`.
- [ ] Update `DESIGN_PHILOSOPHY.md` with provider/load-order rules.
- [ ] Remove all legacy-path assumptions.

## Risks

- `ModRepository` currently loads all content before some code registration; the new load-order guarantee requires restructuring this pipeline.
- Existing expression/instruction types live in the battle-engine data-driven layer; CWS compiler placement must not create a client or Godot dependency.
- Provider override ordering can become confusing; logs must always identify source mod, load order, and file extension.
- C# fast-path providers and content definitions need one common resolution model, or precedence will become inconsistent.
- DataTag reflection parsing remains a performance risk if cached definitions are not reused.

## Open Decisions for Veto

1. Same-mod duplicate IDs with the same extension: fail the mod load, or define a fixed within-mod order?
   Recommendation: fail.
2. Should `.cws` be allowed for expressions, conditions, functions, behaviours, and inline wrappers, or only some categories initially?
   Recommendation: expressions/conditions/functions/behaviours; cards remain JSON.
3. Should content functions be allowed to have side effects through instructions, or return values only?
   Recommendation: allow instructions and return values through the existing runtime context.
4. Should CWS support comments, imports, and constants in the first version?
   Recommendation: comments and constants only if trivial; no imports yet.
5. Should provider entries keep a resolved-typed definition or only a factory/provider interface?
   Recommendation: each domain exposes a typed provider interface, with data definitions compiled into it.

## Verification

Every phase must run:

```text
dotnet build CardWars.sln
dotnet test src/CardWars.Tests/CardWars.Tests.csproj
```

Client changes must also be checked with the headless smoke test:

```text
godot --headless --path src/CardWars.Client --quit-after 120
```

The plan is complete only when:

- namespaced content and overrides are verified
- registration order works across C#, JSON, and CWS
- ContentPointer resolves all existing consumers
- JSON/CWS parity is tested
- functions work
- performance is measured
- no legacy path remains
- docs match the implementation

## Current Progress

- Phase 0 (baseline/docs) complete.
- Phase 1 (mandatory namespaced content, load-order metadata, same-mod duplicate errors, content migration) complete.
- Phase 2 complete: factory overloads, content behaviours through `Behaviours`, typed attack definitions, content attack loading, shared `ExpressionCondition`, and content condition loading are implemented and tested.
- CWS lexer, parser, expression compiler, instruction compiler, source diagnostics, and load-time `.cws` registration for behaviours and conditions are implemented.
- CWS expression-bodied functions compile into the existing function registry, including named-argument binding; instruction-bodied content functions and JSON function definitions remain.
- Inline script wrappers and their runtime cache were intentionally removed; CWS is loaded and compiled only from content files.
- Phase 3 is partially complete: CWS works for behaviours, conditions, and functions; standalone expression content and JSON function definitions remain.
- Phase 4 is complete for the initial expression surface, with CWS/JSON AST round-trip coverage.
- Phase 5 is partially complete for behaviours and expression-bodied functions; instruction-bodied functions remain.
- Build, 166 tests, headless startup, and an integrated battle load pass.

## Ability Batch Progress

- Status effects are now entities with their own Data and behaviours; presets load from status_effects/*.json.
- Added status attach/create/detach/data blocks, EndOfTurnTickEvent, UnitTakeDamageEvent event type, and CWS member assignment.
- Batch A implemented: Auditor, Doubled Mint, Wall-Nut. Wall-Nut now applies a DEF status; DEF is no longer a card stat.
- Added Burn, Stun, and Taunt status behaviours and CWS presets. DEF temporarily uses the immunity icon.
- Batch A and status tests pass; 169 tests total.
- Batch B started: Fastpass applies Burn per hit with source-aware stacking; Kernel Pult uses generic ability cooldowns configured through ability data. Cooldown ticking is centralized in the end-of-turn handler and uses ModifyAbilityCooldownBlock.- Next: Assault Destroyer active ability, remaining statuses, and manual UI verification.

- Status effect display: StatusEffectNode3D icons are arranged under each card by StatusEffectViewHandler using Card3D.StatusEffectAnchor. 

- Keyword system now resolves resource IDs with parameters and status-effect metadata; legacy keyword tokens were removed from content.
- Status descriptions render from instance data and appear in card/status inspection panels.
