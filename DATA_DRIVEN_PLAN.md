# Data-Driven Logic Plan

Status: **draft for review**. Nothing here is implemented yet. Items marked **[DECIDE]** need an answer before the phase that depends on them starts.

Goal: any piece of game logic (a behaviour, or an expression such as a target filter or win condition) can come from any source: C#, inline JSON, a JSON file, an inline script, or a script file. Every source compiles down to the same runtime objects. Logic slots in content all use one pointer format.

---

## 1. Where we are today

### 1.1 Two kinds of logic

| Kind | Runtime type | Built from |
|---|---|---|
| Behaviour | `IBehaviour` (C# `Behaviour<TEvent>` or `ScriptBehaviour`) | `BehaviourDefinition` → `EventHook`/`InputHook` → `IInstruction` tree |
| Expression | `IExpression` tree evaluated by `ScriptContext.Evaluate` | `script/expression/*` record structs with `_type` |

### 1.2 Logic slots in content

| Slot | Location | Current value type | Resolved by |
|---|---|---|---|
| `intrinsic_behaviours[]` | card | `ContentPointer` | `Transaction.InstantiateBehaviour` |
| `abilities[].behaviour` | card | `ContentPointer` | `Transaction.InstantiateBehaviour` |
| `target_filter` | card | bare `IExpression` | `CardTargetFilterEvaluator.GetFilter` |
| `lose_condition` | hero card | `ContentPointer` (C# `IEntityCondition` or inline `IExpression`) | `HeroLoseConditionEvaluator` |
| `unit_target_filter` | rules | bare `IExpression` | copied into unit cards at load (`VanillaMod.RegisterCardDefinitions`) |
| `win_condition` | rules | bare `IExpression` | `WinConditionEvaluator` |
| `ba_atk`, `sp_atks[]` | card | `ContentPointer` → `AttackDefinition` | `AttackResolver` (data, not logic; listed for consistency) |

### 1.3 Problems this plan fixes

1. **`resource` means something different everywhere.** For behaviours it means the C# factory, for attacks a JSON file, and for lose conditions a C# `IEntityCondition`. A behaviour cannot live in its own JSON file.
2. **Expressions don't use pointers.** `target_filter`, `unit_target_filter` and `win_condition` must be inline. They can't be shared or overridden by id.
3. **No reuse.** One expression can't refer to another named expression.
4. **Two C# condition systems.** `IEntityCondition` duplicates what an expression does.
5. **Errors show up late and quietly.** An unknown expression evaluates to `NullTag`, an unknown instruction ends its block, an unbound variable is null, and parse errors are only logged when the logic first runs.
6. **Re-parsing.** `target_filter` is parsed on every `CanTarget`/`ResolveTargets` call and behaviours on every event dispatch.
7. **`call` ignores argument names.** `CallExpression` evaluates arguments in dictionary order and passes a positional list.
8. **Unit targeting is frozen at load.** Only `rules/default` is used, and the filter is copied into card data once.
9. **JSON is verbose.** The Bandage `target_filter` is about 55 lines of JSON for one line of logic.

---

## 2. Core model

Three separate ideas:

- **Slot**: a place in content where logic plugs in (`target_filter`, `win_condition`, `intrinsic_behaviours[i]`).
- **Contract**: what a slot expects. That is the kind (behaviour or expression), the variables it binds, and what the result means.
- **Source**: where the logic comes from (C#, inline JSON, JSON file, inline script, script file).

Rule: **any source can fill any slot, as long as it matches the slot's kind and contract.**

```
            source                       compile/parse            runtime
 ┌────────────────────────┐
 │ C# registered          │──────────────────────────────┐
 │ inline JSON definition │── FromTag ──────────────────┐ │
 │ JSON file              │── FromTag ──────────────────┤ ├──► IBehaviour / IExpression
 │ inline script          │── ScriptCompiler → tag ─────┤ │
 │ script file            │── ScriptCompiler → tag ─────┘ │
 └────────────────────────┘                               │
                                               (C# skips compile)
```

The script language is a **front end only**. The compiler outputs the same `CompoundTag` tree with `_type` that a person would write by hand. The runtime, handlers and `DataTag` mapping stay the same, so scripts and JSON always behave the same way.

---

## 3. Pointer format

### 3.1 Shape

`ContentPointer` gains one field:

```csharp
public readonly record struct ContentPointer(
	[property: DataTag("resource")] ResourceId? Resource = null,     // by id: C#, JSON file, or script file
	[property: DataTag("definition")] CompoundTag? Definition = null, // inline JSON
	[property: DataTag("script")] string? Script = null);            // inline script source
```

```jsonc
{ "resource": "cardwars:spells/heal" }
{ "definition": { "_type": "cardwars:script/expression/and", "left": ..., "right": ... } }
{ "script": "candidate is unit_slot and candidate.holding_card_id == null" }
```

**Exactly one field must be set.** Zero or more than one is a load error. This replaces today's "resource wins" behaviour, in line with "no multiple fallbacks".

### 3.2 One id space per kind

`resource` looks up **one registry per kind**. C# registrations, JSON files and script files all register into that same registry.

- Card authors don't know or care how `cardwars:spells/heal` is implemented.
- Converting a C# spell to a script means deleting the C# registration and adding a file with the same id. No card JSON changes. This is the CURRENT_PLAN conversion path.
- A content mod overrides any vanilla logic, C# or data, by registering the same id later in load order. Registries already overwrite by id.
- Two sources for the same id **in the same mod** (for example `heal.json` and `heal.cws`) is a load error.

**[DECIDE] D1** One id space (proposed), or separate keys such as `builtin` / `file` / `script_file`?

### 3.3 Shorthand

**[DECIDE] D2** Should a slot also accept a bare string as shorthand for `{ "script": "..." }`?
- Proposed: **no**. Every slot always takes the pointer object. One shape, no special cases, which fits "Simple Design". It costs an extra `{ "script": ... }` wrapper.

### 3.4 Slots after the change

| Slot | New value | Kind | Contract |
|---|---|---|---|
| `intrinsic_behaviours[]` | pointer | behaviour | behaviour |
| `abilities[].behaviour` | pointer | behaviour | behaviour |
| `target_filter` | pointer | expression | `target_filter` |
| `lose_condition` | pointer | expression | `entity_condition` |
| `unit_target_filter` (rules) | pointer | expression | `target_filter` |
| `win_condition` (rules) | pointer | expression | `win_condition` |

This changes the content format. All vanilla JSON gets migrated in the same phase. There is no backwards-compatible "bare expression" path.

---

## 4. Registries and resolution

### 4.1 Behaviours

`BattleEngineRegistry.Behaviours` (`RegistryFactory<ResourceId, IBehaviour>`) stays the single behaviour registry.

- Add `Register(ResourceId id, Func<IBehaviour> factory)` next to the existing `Register<TT>()`.
- Data-driven behaviours register as `() => new ScriptBehaviour(definition, dataDriven)`, with `definition` parsed **once** at load.
- `Transaction.InstantiateBehaviour` keeps its current shape and resolves through a shared `LogicResolver` (4.3).

### 4.2 Expressions

New `DataDrivenRegistry.Expressions : Registry<ResourceId, IExpression>`.

- Files under `expressions/` register their parsed or compiled tree.
- C# can register a named expression instance directly, for example `Expressions.Register(id, new SomeExpression(...))`.
- Custom C# expression **types** still use the existing path: a DLL mod adds a `[DataTagType]` record and an `IExpressionHandler<T>`. Nothing new is needed for that.

`IEntityCondition` and `EntityConditions` get **removed**. `HeroHrtLoseCondition` becomes the content file `expressions/hero/hrt_depleted.cws` containing `self.hrt <= 0`, and keeps the id `cardwars:hero_lose_conditions/hrt` via its path, or gets a new id (see D8).

### 4.3 LogicResolver

One class in `CardWars.BattleEngine` resolves pointers for both kinds:

```csharp
public sealed class LogicResolver(BattleEngineRegistry registry)
{
	public IBehaviour? ResolveBehaviour(ContentPointer pointer);
	public IExpression? ResolveExpression(ContentPointer pointer);
}
```

| Pointer | Behaviour | Expression |
|---|---|---|
| `resource` | `Behaviours.Create(id)` | `RefExpression(id)` (looked up when evaluated, so overrides and reloads apply) |
| `definition` | `FromTag<BehaviourDefinition>` → `ScriptBehaviour` | `FromTag<IExpression>` |
| `script` | compile (behaviour grammar) → tag → as `definition` | compile (expression grammar) → tag → as `definition` |

**Caching.** Inline `definition` and `script` results are cached in the resolver, keyed by the `CompoundTag` reference (`ConditionalWeakTable`) and by source string respectively. That fixes the re-parse problem without changing how card data is stored. Card data stays a plain `DataTag`, so state sync to clients doesn't change.

All call sites move to the resolver: `Transaction.InstantiateBehaviour`, `CardTargetFilterEvaluator`, `HeroLoseConditionEvaluator`, `WinConditionEvaluator`.

---

## 5. Content files

### 5.1 Layout

```
content/battle/
  behaviours/
    spells/heal.cws              -> cardwars:behaviours/spells/heal
    spells/multi_stage.json      -> cardwars:behaviours/spells/multi_stage
  expressions/
    targeting/own_unit_slot.cws  -> cardwars:expressions/targeting/own_unit_slot
    hero/hrt_depleted.cws        -> cardwars:expressions/hero/hrt_depleted
```

- The **folder** decides the kind: `behaviours/` or `expressions/`.
- The **extension** decides the parser: `.json` → `FromTag`, `.cws` → `ScriptCompiler`.
- `ModRepository` already strips extensions when building ids, so no loader change is needed. `VanillaMod.OnLoad` adds the two category routes next to `rules`, `attacks` and the rest.

**[DECIDE] D3** File extension for scripts. Proposed `.cws` ("Card Wars Script").

**[DECIDE] D4** Should the folder routing for `behaviours/` and `expressions/` live in **core** (`CardWars.BattleEngine`), so every mod gets it without depending on vanilla? Proposed: **yes**, because logic loading is engine-level and not vanilla content. `VanillaMod` keeps routing its own categories.

### 5.2 JSON file shapes

```jsonc
// behaviours/spells/multi_stage.json  (a BehaviourDefinition)
{ "_type": "cardwars:script/behaviour", "priority": 0, "on_event": [...], "on_input": [...] }

// expressions/targeting/own_unit_slot.json  (a single IExpression)
{ "_type": "cardwars:script/expression/and", "left": ..., "right": ... }
```

---

## 6. Reuse: the `ref` expression

New core expression `script/expression/ref { id: ResourceId }`, written as `@id` in scripts.

```
// cards/spells/bandage target_filter
@targeting/own_unit_slot and candidate.holding_card_id != null
```

- Evaluates `Expressions.Get(id)` in the **caller's** scope. Bindings pass through, and there are no parameters in v1.
- Unknown id: load-time error from validation (section 7). At runtime it logs an error and returns `NullTag`.
- Cycles (`a → b → a`) are a load-time error.

Behaviours don't need `ref`. They're already reused by pointing several cards at the same `resource`.

**[DECIDE] D5** Parameterised refs, for example `@targeting/slot(owner: player)`? Proposed: **not in v1**. Add them later as `ref` with an `arguments` map that declares the arguments in a new scope.

---

## 7. Contracts and load-time validation

### 7.1 Contracts

A contract is registered data describing a slot:

```csharp
public sealed record LogicContract(
	ResourceId Id,
	LogicKind Kind,                       // Behaviour | Expression
	IReadOnlyList<ResourceId> Bindings);  // variables guaranteed to be bound
```

| Contract | Bindings |
|---|---|
| `target_filter` | `card`, `player`, `owner`, `self`, `candidate`, `state`, `vars` |
| `win_condition` | `team`, `team_alive`, `alive_team_count`, `alive_player_count`, `alive_teams`, `state`, `vars` |
| `entity_condition` | `self`, `owner`, `state`, `vars` |
| behaviour `on_event` hook | `event`, `event_args`, `owner`, `self`, `state`, `vars` |
| behaviour `on_input` hook | the event bindings plus `input`, `input_args`, `input_player` |

The evaluators **declare exactly these bindings** using the contract as the single source of truth. The id constants stay in `ScriptBindings` / `TargetBindings` / `WinBindings`.

`win/*` bindings get renamed to flat ids (`cardwars:team`, …) so they're plain identifiers in scripts. The contract already scopes them, so the `win/` prefix adds nothing.

### 7.2 Validation pass

This runs after all mods load, on both server and client:

1. Every pointer in every card and rules definition resolves and parses or compiles.
2. Every `_type` is registered and has a handler. This catches what are silent no-ops today.
3. Free variables: walk the tree, follow `declare`/`for`/`for_each` scopes and `ref`s, and report any `variable` that is neither declared locally nor in the slot's contract bindings.
4. `ref` targets exist and form no cycles.
5. `call` functions exist in `Functions`.
6. `construct` types exist.
7. Event and input type ids in hooks exist.

Errors include the content id, and for scripts the file, line and column (8.6).

**[DECIDE] D6** Severity. Proposed:
- Failures 1, 2, 4, 6 and 7 are **errors**. That content entry gets rejected with a log line, and loading continues.
- Free variables (3) are **errors**, except names in a `global` namespace (8.3). Those are only known at runtime, from `GameState.GlobalScope`, so they're skipped.

This covers the CURRENT_PLAN item "Validate spell definitions at load time: behavior exists, target filter parses".

---

## 8. The script language

### 8.1 Principles

- Every construct maps 1:1 to an existing expression or instruction type. No runtime features exist only in scripts.
- The **grammar is in core**. The **mapping from syntax to type ids is registered by vanilla.** Vanilla gets no special path, and a mod can register extra operators or keywords the same way (D7).
- Any registered type stays reachable without new syntax through the generic node form (8.4), so DLL-mod expressions and instructions work in scripts immediately.
- No new runtime semantics: no closures, no user-defined functions, no types.

### 8.2 Expressions (Pratt parser)

| Syntax | Compiles to |
|---|---|
| `1`, `1.5`, `"text"`, `true`, `null` | `literal` |
| `name`, `ns:name` | `variable` (bare name → default namespace) |
| `a.b` | `member` |
| `a[b]` | `index` |
| `-a`, `not a` | `negate`, `not` |
| `a * b`, `a / b`, `a % b`, `a + b`, `a - b` | arithmetic |
| `==`, `!=`, `<`, `<=`, `>`, `>=` | comparison |
| `a and b`, `a or b` | `and`, `or` |
| `a ?? b` | `coalesce` |
| `c ? a : b` | `conditional` |
| `[a, b]` | `list` |
| `{ key: a }` | `object` |
| `a is type_id` | `is_entity_type` |
| `fn(name: a)` | `call` |
| `new type_id(name: a)` | `construct` |
| `@id` | `ref` |
| `( a )` | grouping |

Precedence, from lowest to highest:

1. `?:`
2. `??`
3. `or`
4. `and`
5. `not`
6. comparison and `is`
7. `+ -`
8. `* / %`
9. unary `-`
10. postfix `.` `[]` `()`

Type ids in `is` and `new` resolve against the default namespace, so `unit_slot` would be `cardwars:unit_slot`. That doesn't match the real id `cardwars:battle/entity/unit_slot`. Two options:
- (a) write full paths, `candidate is battle/entity/unit_slot`;
- (b) let vanilla register short aliases (`unit_slot` → `battle/entity/unit_slot`).

**[DECIDE] D9** Proposed: **(a)** in v1. It's explicit and needs no alias table. Aliases can be added later without breaking anything.

### 8.3 Statements and behaviour files

| Syntax | Compiles to |
|---|---|
| `let x = e` / `const x = e` / `global x = e` | `declare` (`is_constant` / `is_global`) |
| `x = e` | `set` |
| `if c { } else if c { } else { }` | `if` (else-if nests) |
| `while c { }` | `while` |
| `for (init; cond; step) { }` | `for` |
| `for x in e { }` | `for_each` |
| `stage e` / `stage_all e` | `stage_block` / `stage_blocks` |
| `commit` | `commit` |
| `raise e` | `raise` |
| `wait` | `wait` |
| `return` / `break` / `continue` | control flow |
| `log e` | `log` |

Behaviour file top level:

```
priority 0

on event <event_type_id> { ...statements }
on input <input_type_id> { ...statements }
```

A file in `expressions/` contains exactly one expression. Comments use `//` and `/* */`.

### 8.4 Generic node form

Any registered type can be written with its id, and fields are compiled recursively:

```
node mymod:script/expression/roll_dice { sides: 6, bonus: self.atk }
node mymod:script/instruction/shake_camera { strength: 2 }
```

The compiler looks up the CLR type for the id and checks each field's declared type. An `IExpression` field compiles the value as an expression, a `List<IInstruction>` field compiles a `{ }` block, and so on. This keeps the language open to DLL mods without grammar changes.

### 8.5 Examples (type ids are illustrative and get checked during implementation)

```
// expressions/targeting/own_unit_slot.cws
candidate is battle/entity/unit_slot
  and candidate.owner_battlefield_id == state[card.owner_player_id].battlefield_ids[0]
```

```
// rules/default.json
"unit_target_filter": { "script": "@targeting/own_unit_slot and candidate.holding_card_id == null" },
"win_condition":      { "script": "team_alive and alive_team_count == 1" }
```

```
// behaviours/spells/heal.cws  (replaces HealUnitSpellBehaviour)
priority 0

on event use_card_request_event {
  if event.is_cancelled or event.card_id != self.id { return }
  if not can_play_card(player: self.owner_player_id, card: self, target: event.target_entity_id) { return }

  let slot   = state[event.target_entity_id]
  let target = state[slot.holding_card_id]
  let hp     = min(a: target.hp_max, b: target.hp + self.heal)

  stage new modify_player_pt_block(player_id: self.owner_player_id, amount: -self.pt)
  stage new detach_card_from_player_block(player_id: self.owner_player_id, card_id: self.id)
  stage new set_card_data_block(card_id: target.id, key: "hp", value: hp)
  stage new attach_card_to_graveyard_block(player_id: self.owner_player_id, card_id: self.id)
}
```

The heal example shows what is still missing: `can_play_card` and `min` have to exist as `IDataDrivenFunction`s (section 9).

### 8.6 Compiler design

- Location: `CardWars.BattleEngine/Behaviour/DataDriven/Scripting/`. Both the server and the client run `IBattleEngineMod.OnLoad` on battle content, so the compiler is available on both sides without new project references.
- Pipeline: `Lexer` → tokens with spans → `Parser` (Pratt expressions plus recursive-descent statements) → **syntax tree** → `Emitter` → `CompoundTag`.
- The syntax tree is kept separate from emitting, so validation errors and a future tag → script printer can reuse spans.
- `ScriptSyntax` holds the registered tables (operator → type id, keyword → instruction id). Vanilla fills it in `OnLoad`.
- Errors are reported as `ScriptDiagnostic(ContentId, Line, Column, Message)` and collected rather than thrown, so one bad file reports all of its errors.
- Optional **source map**: the emitter records the span for each emitted node, so runtime and validation errors can point to a script line. If this is deferred, validation errors still report the span through the syntax tree.

**[DECIDE] D7** Should mods be able to register new operators and keywords, or only use the generic node form (8.4)?
- Proposed: **tables registered by vanilla, and node form for mods** in v1.
- The tables make it possible to open this to mods later without redesign.

---

## 9. Function library (needed before C# spells can be converted)

`DataDriven.Functions` is empty in production today. Converting `HealUnitSpellBehaviour` and `MultiStageUnitSpellBehaviour` needs vanilla functions for whatever those behaviours call in C#:

| Function | Purpose |
|---|---|
| `can_play_card(player, card, target)` | wraps `BattleActionValidator.CanPlayCard` |
| `can_start_play_card(player, card)` | wraps `CanStartPlayCard` |
| `min(a, b)`, `max(a, b)`, `clamp(value, min, max)` | math |
| `parent_of(entity, type)` | `GameState.GetParent<T>` |
| `count(list)` / `contains(list, value)` | collection helpers, if `member`/`index` aren't enough |

The exact list comes from reading both C# spells during phase 5. Keep it to what those spells need (YAGNI).

**`call` argument fix**, a prerequisite: change `IDataDrivenFunction.Invoke` to receive named arguments (`IReadOnlyDictionary<string, DataTag>`). Functions read arguments by name, and the validator can check names against a declared parameter list:

```csharp
public interface IDataDrivenFunction
{
	IReadOnlyList<string> Parameters { get; }
	DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments);
}
```

---

## 10. Rules-driven unit targeting

Today the default unit `target_filter` is copied from `rules/default` into every unit card at load.

Proposed:
- Stop copying it.
- `CardTargetFilterEvaluator` uses the card's `target_filter` if present. Otherwise, for unit cards, it uses the `unit_target_filter` of the **active** rules (`CardWarsBattleState.RuleId`).

**[DECIDE] D10** Do this in phase 1 (proposed, because the slot changes anyway), or leave it as a separate task?

The forced overwrite of unit `intrinsic_behaviours` in the same loader is out of scope here. It's noted so it doesn't surprise anyone when converting summon to data.

---

## 11. Phases

Each phase ends with `dotnet build CardWars.sln` and `dotnet test` green, and vanilla content still loading.

### Phase 1: Unified pointers and registries
- [ ] `ContentPointer.Script` field and the "exactly one field" rule.
- [ ] `RegistryFactory.Register(id, Func<T>)`.
- [ ] `DataDrivenRegistry.Expressions`.
- [ ] Core loading of `behaviours/` and `expressions/` folders (`.json` only for now).
- [ ] `LogicResolver` with caching; move all four call sites to it.
- [ ] Turn `target_filter`, `unit_target_filter` and `win_condition` into pointers; migrate vanilla JSON and tests.
- [ ] Replace `IEntityCondition` / `HeroHrtLoseCondition` with an expression file; remove `EntityConditions`.
- [ ] Rules-driven unit targeting (if D10 is accepted).
- [ ] Rename `win/*` bindings.

### Phase 2: Contracts, validation, `ref`
- [ ] `LogicContract` registry; evaluators bind from contracts.
- [ ] `ref` expression and handler.
- [ ] Validation pass (7.2), including cycle detection.
- [ ] Tests: unknown type, unknown ref, cycle, unbound variable, bad pointer shape.

### Phase 3: Expression language
- [ ] Lexer, Pratt parser, syntax tree, emitter, diagnostics.
- [ ] Vanilla registers the operator table.
- [ ] Generic node form.
- [ ] Inline `script` pointers and `.cws` files in `expressions/`.
- [ ] Tests: each operator, precedence, and an **equivalence test** showing the script Bandage filter compiles to the same tag tree as the current JSON.
- [ ] Migrate `bandage.json`, `multi_stage_test.json` and `rules/default.json` filters to scripts.

### Phase 4: Statement and behaviour language
- [ ] Statement grammar and behaviour file top level.
- [ ] `.cws` files in `behaviours/` and inline behaviour scripts.
- [ ] Tests: round-trip each instruction against `DefinitionSerializationTests` shapes; `wait`/`Resume` flow from a script.

### Phase 5: Functions and C# spell conversion
- [ ] Named-argument `IDataDrivenFunction` and `call` fix.
- [ ] Vanilla function library (section 9, driven by what the spells need).
- [ ] Convert `heal_unit_spell_behaviour` and `multi_stage_unit_spell_behaviour` to scripts under the **same ids**; delete the C# classes.
- [ ] Existing spell tests pass unchanged. This is the acceptance test for the whole design.

### Phase 6: Tooling (later)
- [ ] Source maps for runtime errors.
- [ ] Tag → script printer (debugging, and converting existing JSON).
- [ ] Optional: parameterised refs (D5), mod-registered syntax (D7), type aliases (D9).

---

## 12. Out of scope

- Converting `summon_unit_card_to_unit_slot_behaviour` and `test_ability` (after phase 5, using the same process).
- Linking `ability_types` to behaviours (the code in `VanillaMod` is commented out today).
- Hot reload of content at runtime. The design doesn't block it: `resource` refs resolve by id when evaluated.
- Sandboxing and execution limits beyond the existing `MaxLoopIterations`.
- An editor or IDE integration for `.cws`.

---

## 13. Risks

| Risk | Mitigation |
|---|---|
| The language grows its own semantics and drifts from JSON | 1:1 mapping rule; equivalence tests in phases 3 and 4 |
| Strict validation rejects content that works today | Run validation on vanilla content in tests from phase 2 |
| Client and server compile differently | The same compiler assembly and content on both sides; deterministic emitter (no dictionary-order dependence) |
| Content format break for third-party mods | Only vanilla content exists today; do the migration in one phase |
| `ref` lookup cost in hot paths (target filters run per entity) | Dictionary lookup per eval; measure before adding resolution at load |

---

## 14. Decisions summary

| # | Question | Proposed |
|---|---|---|
| D1 | One id space per kind for `resource`? | Yes |
| D2 | Bare-string shorthand for scripts in slots? | No, always the pointer object |
| D3 | Script file extension | `.cws` |
| D4 | `behaviours/`/`expressions/` loading in core? | Yes |
| D5 | Parameterised refs in v1? | No |
| D6 | Validation severity | Errors reject the entry; free globals skipped |
| D7 | Mod-extensible grammar in v1? | Vanilla tables plus generic node form for mods |
| D8 | Keep the id `cardwars:hero_lose_conditions/hrt` or move to `expressions/hero/hrt_depleted`? | Move, update the loader default |
| D9 | Short type aliases (`unit_slot`)? | Not in v1, use full ids |
| D10 | Rules-driven unit targeting in phase 1? | Yes |
