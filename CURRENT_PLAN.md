# Current Plan

This is the single entry point for active work. It replaces the previous battle-engine plan and the separate data-driven plan.

**Active work: data-driven content.** Any piece of content (a behaviour, an expression or function, an attack, a rules set, and future systems) can come from any source its content kind supports: C#, inline JSON, a JSON file, an inline script, or a script file. Every source becomes the same runtime object. Every slot in content uses one pointer format. Any mod can override an entry by id, and content can replace C# (D13).

All design decisions are settled (section 0). Progress is tracked in section 12.

## How we work

- Engineering standards and the definition of done are in `.kiro/steering/engineering-standards.md`. They apply to every PR.
- Each PR is one row of section 12 and leaves the game working.
- If the code has to differ from this plan, update the plan in the same PR.
- Tick the checkboxes in section 12 in the PR that completes them.

## Next action

PR 1b: datapack layout (section 12, phase 1).

---

## 0. Decisions

### 0.1 Settled

| # | Decision |
|---|---|
| D1 | One id space per kind. C# registrations and content files share it, and any mod can override an entry by registering the same id. Example: a mod that depends on vanilla ships `cardwars/behaviours/spells/heal.cws` to replace vanilla's `cardwars:spells/heal`. Content files replace C# entries (D13). |
| D2 | Inline `{ "script": "..." }` pointers are supported. They use the same compiler as `.cws` files. |
| D3 | The script file extension is `.cws`. |
| D4 | Folder routing for game kinds lives in **vanilla**. Vanilla declares its kinds and their folders. Core provides the generic machinery (kinds, pointers, the content registry, the content pass, the compiler). A mod that builds a whole new system registers its own kinds without needing vanilla. |
| D5 | Parameterised calls are in v1 (section 7). |
| D6 | Validation failures reject the entry and loading continues. Free variables are errors, except globals. |
| D7 | Script syntax can be extended by mods. Operator, keyword and alias tables are public registries that any mod registers into. |
| D8 | The hero lose condition becomes a content file. `IEntityCondition` is removed. |
| D9 | Short type aliases are in v1, for example `unit_slot` → `cardwars:battle/entity/unit_slot`. |
| D10 | Unit targeting comes from the active rules, in phase 1. |
| D11 | Minecraft datapack layout: `content/<root>/<namespace>/<kind>/...`. Ids drop the kind folder. Any mod can place files under any namespace, so content can replace content, not just add to it. See section 4.2. |
| D12 | Named expressions and C# functions are one `functions` kind, with a single `call` expression (`@id(...)`) and no separate `ref`. See section 7. |
| D13 | Content replaces C#. Every mod's `OnLoad` (C# registration) runs first; core then loads all content files in mod load order. C# replaces C# in `OnLoad` order, content replaces content in load order, and content always replaces C#. No load-index tracking. See sections 4.3 and 5. |


---

## 1. Where we are today

### 1.1 Slots in content

| Slot | Location | Current value | Resolved by |
|---|---|---|---|
| `intrinsic_behaviours[]` | card | `ContentPointer` | `Transaction.InstantiateBehaviour` (C# factory or inline definition) |
| `abilities[].behaviour` | card | `ContentPointer` | same |
| `target_filter` | card | bare `IExpression` | `CardTargetFilterEvaluator` |
| `lose_condition` | hero card | `ContentPointer` (C# `IEntityCondition` or inline `IExpression`) | `HeroLoseConditionEvaluator` |
| `unit_target_filter` | rules | bare `IExpression` | copied into unit cards at load |
| `win_condition` | rules | bare `IExpression` | `WinConditionEvaluator` |
| `ba_atk`, `sp_atks[]` | card | `ContentPointer` (JSON file or inline) | `AttackResolver` |
| `ability_type` | card ability | plain id | display only |

### 1.2 Problems

1. `resource` means something different for each slot: C# factory, JSON file, or C# condition.
2. Expressions can't be pointed at, shared, or overridden.
3. One expression can't reuse another. `call` only reaches C# functions, and none are registered.
4. `IEntityCondition` duplicates what an expression already does.
5. Failures are silent and happen late. Unknown expressions return `NullTag`, unknown instructions end their block, unbound variables are null, and parse errors are only logged when used.
6. `target_filter` is re-parsed on every call, and behaviour definitions on every dispatch.
7. `call` ignores argument names and passes values in dictionary order.
8. The unit target filter is frozen from `rules/default` at load time.
9. A mod can't put content under another mod's namespace, so content can't override vanilla content today. Ids always come from the mod that owns the file.
10. Override order between C# and content is accidental. Vanilla's `OnLoad` processes every mod's content files, so whether C# or content wins depends on `OnLoad` call order. D13 replaces this with a fixed rule: content always wins over C#.
11. JSON logic is verbose. The Bandage filter is about 55 lines for one line of logic.

---

## 2. Content kinds

### 2.1 Idea

A **content kind** is a named category of content with its own registry. Pointers, file loading, overrides and validation all work per kind, and nothing in them is specific to behaviours or expressions.

| Kind | Value stored | Sources supported |
|---|---|---|
| `behaviours` | `Func<IBehaviour>` factory | C#, inline JSON, `.json`, inline script, `.cws` |
| `functions` | `IDataDrivenFunction` | C#, inline JSON, `.json`, inline script, `.cws` |
| `attacks` | `AttackDefinition` | C#, inline JSON, `.json` |
| `rules` | `GameRulesDefinition` | C#, `.json` |
| `ability_types` | `AbilityTypeDefinition` (or `CompoundTag` until a type exists) | `.json` |
| `cards` | `CompoundTag` (vanilla preprocesses it) | `.json` |

A kind only supports `script` if it has a script front end. Attacks have none, so `{ "script": ... }` in an attack slot is a load error. Adding an attack DSL later only means giving the `attacks` kind a script parser. Pointers and loading don't change.

Future systems, such as status effects, quests or world events, register a new kind and get pointers, file loading, overrides and validation without new infrastructure. Data kinds can contain logic slots: a `status_effects` definition can have an `on_apply` behaviour pointer and a `stacks_when` function pointer. Pointers nest.

### 2.2 Core types (`CardWars.Core`)

```csharp
public sealed class ContentKind<T>(ResourceId id, string folder, Logger logger) where T : notnull
{
	public ResourceId Id { get; } = id;
	public string Folder { get; } = folder;                 // e.g. "behaviours"
	public ContentRegistry<T> Entries { get; } = new(id, logger);
	public Func<CompoundTag, T>? FromDefinition { get; init; } // inline "definition" and .json files
	public Func<ScriptSource, T>? FromScript { get; init; }    // inline "script" and .cws files; null = unsupported
	public bool TryResolve(ContentPointer pointer, string owner, [MaybeNullWhen(false)] out T value); // owner names the slot in errors
}
```

- `ContentKind<T>` and `ContentRegistry<T>` live in `CardWars.Core`, next to `ContentPointer`, so server and client content can use them later.
- The battle engine keeps its kinds on `BattleEngineRegistry`.
- `ScriptSource(string Origin, string Text)` carries the origin for diagnostics: the file path for `.cws` files, or the pointer's owner for inline scripts.

### 2.3 Pointer resolution

Each kind resolves its own pointers with `ContentKind<T>.TryResolve`. The kind already owns the registry, the parsers and the caches, so a separate resolver class would only forward to it. (The earlier draft had a `ContentResolver`; PR 1a folded it into the kind.)

| Pointer field | Result |
|---|---|
| `resource` | `kind.Entries.TryGet(id)`, looked up when resolved, so overrides and reloads apply |
| `definition` | `kind.FromDefinition(tag)`, parsed on each resolve (see below) |
| `script` | `kind.FromScript(source)`, cached by source text |

Zero or several fields set, an unknown id, an unsupported field for the kind, or a parser exception logs an error naming the owner and returns false. Failed parses aren't cached.

Caching:
- File entries (`.json`, `.cws`) are parsed once at load and stored in `Entries`.
- Inline scripts are cached by source text. Equal text always compiles to an equal tree, so this is safe even though card data is copied and edited at runtime. Compiled trees hold no bindings.
- Inline `definition`s are **not** cached. Reading a pointer from card data copies its tags, and `SetCardDataBlock` edits card data in place, so a cache keyed by tag reference never hits and would be unsafe if it did. DataTags have no content equality to key on. Inline definitions are therefore parsed on each resolve. Content that's resolved often should use a file or a script. (The PR 1a review found this; the earlier draft cached by tag reference.)
- The script cache isn't trimmed. Script text comes from content, so it's bounded by the content loaded. Validation catches these at load (section 8).

The slot defines the kind, and the pointer never names it. `target_filter` is always a `functions` pointer, and `ba_atk` is always an `attacks` pointer.

---

## 3. Pointer format

```csharp
public readonly record struct ContentPointer(
	[property: DataTag("resource")] ResourceId? Resource = null,
	[property: DataTag("definition")] CompoundTag? Definition = null,
	[property: DataTag("script")] string? Script = null);
```

```jsonc
{ "resource": "cardwars:spells/heal" }
{ "definition": { "_type": "cardwars:script/expression/and", "left": ..., "right": ... } }
{ "script": "candidate is unit_slot and candidate.holding_card_id == null" }
```

**Exactly one field must be set.** This replaces today's "resource wins" behaviour.

Every slot takes the pointer object. There is no bare-string shorthand.

### 3.1 Slots after the change

| Slot | Kind | Contract |
|---|---|---|
| `intrinsic_behaviours[]`, `abilities[].behaviour` | `behaviours` | behaviour |
| `target_filter`, `unit_target_filter` (rules) | `functions` | `target_filter` |
| `lose_condition` | `functions` | `entity_condition` |
| `win_condition` (rules) | `functions` | `win_condition` |
| `ba_atk`, `sp_atks[]` | `attacks` | none (data) |

Card `ability_type` and deck card lists stay **plain ids**, resolved in the named kind. Inline values don't make sense there, so they aren't pointers. The rule: a slot is a pointer when inline content makes sense, and a plain id otherwise.

---

## 4. Ids, overrides, load order

### 4.1 Id convention

The id is `<namespace>:<path inside the kind folder>`. The kind folder is **not** part of the id, because each kind has its own registry. This matches how asset ids already drop the `assets/` folder (`cardwars:texture/...`), and how Minecraft datapacks work.

| File | Kind | Id |
|---|---|---|
| `cardwars/behaviours/spells/heal.cws` | behaviours | `cardwars:spells/heal` |
| `cardwars/functions/targeting/own_unit_slot.cws` | functions | `cardwars:targeting/own_unit_slot` |
| `cardwars/attacks/pierce.json` | attacks | `cardwars:pierce` |
| `cardwars/rules/default.json` | rules | `cardwars:default` |
| `cardwars/cards/spells/bandage.json` | cards | `cardwars:spells/bandage` |

C# registrations use the same ids. The current C# behaviours are renamed:

| Today | New |
|---|---|
| `cardwars:heal_unit_spell_behaviour` | `cardwars:spells/heal` |
| `cardwars:multi_stage_unit_spell_behaviour` | `cardwars:spells/multi_stage` |
| `cardwars:summon_unit_card_to_unit_slot_behaviour` | `cardwars:units/summon_to_slot` |
| `cardwars:test_ability` | `cardwars:test/ability` |
| `cardwars:hero_lose_conditions/hrt` (C#) | `cardwars:hero/hrt_depleted` (functions file) |

The same id can exist in two kinds, for example a `cardwars:spells/bandage` card and a `cardwars:spells/bandage` behaviour. The slot's kind makes it unambiguous.

### 4.2 Folder layout **[D11]**

The namespace becomes a folder inside each content root:

```
gamedata/mods/<mod>/content/battle/
  <namespace>/
    assets/...            (asset ids, unchanged: <ns>:texture/...)
    behaviours/...
    functions/...
    attacks/...
    rules/...
    ability_types/...
    cards/...
```

Vanilla moves from `content/battle/cards/...` to `content/battle/cardwars/cards/...`. An override mod that depends on vanilla ships:

```
gamedata/mods/my_balance_mod/content/battle/
  cardwars/cards/spells/bandage.json        -> replaces the vanilla card cardwars:spells/bandage
  cardwars/behaviours/spells/heal.cws       -> replaces vanilla's C# cardwars:spells/heal
  my_balance_mod/cards/spells/big_heal.json -> new card my_balance_mod:spells/big_heal
```

Changes:
- `ModRepository.LoadContentFiles` takes the namespace from the first folder instead of from the mod id. It also adds `SourceModId` to `ModContentResult`, which is used in override logs.
- `ModContentResult.Category` starts after the namespace. The asset folder check moves down one level.
- `ModRepository` is shared, so this applies to all content roots (`battle`, `server`, `client`). Server and client content move under `cardwars/` too, but keep their current id paths, because they don't use kinds yet.

Rejected alternative: keep today's layout and add an `overrides/<namespace>/` folder. That gives two ways to place a file, against the "Simple Design" principle.

### 4.3 Override priority **[D13]**

```csharp
public sealed class ContentRegistry<T>(ResourceId kindId, Logger logger) where T : notnull
{
	public void Register(ResourceId id, T value, string origin); // origin: a C# type name or the file path
	public bool TryGet(ResourceId id, [MaybeNullWhen(false)] out T value);
}
```

Loading runs in two passes (section 5):

1. **C# pass.** Every mod's `OnLoad` runs in mod load order and registers its C# entries and its kinds.
2. **Content pass.** After all `OnLoad` calls, core loads every content file for every registered kind, in mod load order.

Within one registry, the last registration wins. That gives these rules:

| Earlier | Later | Winner |
|---|---|---|
| C# (mod A) | C# (mod B, loaded after A) | mod B |
| content (mod A) | content (mod B, loaded after A) | mod B |
| C# (any mod) | content (any mod) | content |

Each replacement is logged at info level with both origins, so override chains can be traced. The order comes from the two passes, so no load-index tracking is needed and `IBattleEngineMod.OnLoad` keeps its signature.

Trade-off: a C# registration can't replace a content file, even from a DLL mod that loads later. Such a mod registers its C# entry under its own id (for example `mymod:spells/heal`) and ships content that points at it, for example an override of the card JSON whose `intrinsic_behaviours` uses `{ "resource": "mymod:spells/heal" }`. This matches the goal that content is the primary modding path.

A mod that ships both C# and a content file for the same id gets the content version, and the log shows the replacement.

Bare ids still default to the `cardwars` namespace, as `ResourceId` parsing does today. That stays the same, but it means mod authors should write full ids for their own content.

---

## 5. Kind loading

Vanilla registers its kinds in `OnLoad`. It does not load their files itself:

```csharp
registry.ContentKinds.Register(behavioursKind);   // IContentKind, the non-generic view of ContentKind<T>
```

After every mod's `OnLoad` has run, `SessionRuntime` calls the core loader once:

```csharp
ContentKindLoader.LoadAll(registry.ContentKinds, battleData, dataTags, logger);
```

For each content file, in mod load order, the loader:
1. finds the kind whose `Folder == Category[0]`; files that match no kind are ignored, as today;
2. picks the parser by extension: `.json` → `FromDefinition`, `.cws` → `FromScript`;
3. registers the entry with the file path as its origin.

Kinds stay declared by the mod that owns the system (D4). Core only runs the content pass, so content loads after C# for every kind.

Any other extension, or `.cws` for a kind without a script front end, is a load error.

Kind-specific preprocessing becomes an optional `Prepare` callback on the kind, run on each entry as it loads. Vanilla uses it for:
- cards: `card_type`, intrinsic behaviours, `lose_condition` default;
- rules: no more `DefaultUnitTargetFilter` copy (section 10).

The four existing `Register*` methods in `VanillaMod` are replaced by kind registrations.

---

## 6. Behaviours

- The `behaviours` kind stores factories. C# entries are `() => new HealUnitSpellBehaviour()`. Data entries are `() => new ScriptBehaviour(definition, dataDriven)`, with `definition` parsed **once** at load.
- `RegistryFactory<ResourceId, IBehaviour>` (`BattleEngineRegistry.Behaviours`) is replaced by the kind.
- `Transaction.InstantiateBehaviour` resolves through the kind's `TryResolve` and keeps the `ListeningEventType` check.

---

## 7. Functions **[D12]**

### 7.1 One kind for named expressions and C# functions

A named expression is a function with no declared parameters. A C# `IDataDrivenFunction` is also a function. Putting both in **one kind** means:

- **One expression type:** the existing `call { function, arguments }`. There is no separate `ref`.
- **One syntax:** `@id` or `@id(name: value, ...)`.
- **Overrides work across sources (D1):** a mod can replace the C# `cardwars:math/min` with a script, or replace the script `cardwars:targeting/own_unit_slot` with C#.

```csharp
public interface IDataDrivenFunction
{
	DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments);
}

// Built by the functions kind for .json / .cws / inline content
public sealed class ExpressionFunction(IExpression body) : IDataDrivenFunction { ... }
```

`ExpressionFunction.Invoke`:
1. pushes a scope;
2. declares each argument as a variable named `<default namespace>:<argument name>`;
3. evaluates the body;
4. pops the scope.

The callee **sees the caller's bindings**, so `@targeting/own_unit_slot` can read `candidate` with no arguments.

A slot that points at `{ "resource": id }` is a call to `id` with no arguments. Inline `definition` and `script` in a function slot become an anonymous `ExpressionFunction`.

### 7.2 `call` fix

`CallExpression` evaluates arguments by name into a dictionary. It no longer builds a positional list.

### 7.3 Parameters

- C# functions can declare `IReadOnlyList<string> Parameters`. Validation rejects unknown argument names for them.
- Content functions don't declare parameters in v1. Validation checks each **use site**: the body is walked with the caller's contract bindings plus the argument names. A missing argument shows up as an unbound-variable error at that call. This catches real errors without a parameter syntax. It can't catch an extra, unused argument.

Alternative if D12 is rejected: keep a separate `expressions` kind and a `ref { id, arguments }` expression type next to `call`. Behaviour would be the same, but there would be two concepts and two syntaxes, and C#/content overrides couldn't cross between them.

---

## 8. Contracts and load-time validation

### 8.1 Contracts

```csharp
public sealed record LogicContract(ResourceId Id, IReadOnlyList<ResourceId> Bindings);
```

| Contract | Bindings |
|---|---|
| `target_filter` | `card`, `player`, `owner`, `self`, `candidate`, `state`, `vars` |
| `win_condition` | `team`, `team_alive`, `alive_team_count`, `alive_player_count`, `alive_teams`, `state`, `vars` |
| `entity_condition` | `self`, `owner`, `state`, `vars` |
| behaviour event hook | `event`, `event_args`, `owner`, `self`, `state`, `vars` |
| behaviour input hook | event bindings plus `input`, `input_args`, `input_player` |

- Contracts are registered (vanilla registers these). Each evaluator declares bindings from its contract, which is the single source of truth.
- The `win/*` binding ids become flat (`cardwars:team`, ...), so scripts can use them as plain names.

### 8.2 Validation pass

After the content pass, on server and client, validation checks:

1. Every pointer in every card and rules entry has exactly one field, the field is supported by the slot's kind, and the target resolves, parses or compiles.
2. Every `_type` is registered and has a handler.
3. No free variables: each `variable` is declared in a scope (`declare`, `for`, `for_each`, function arguments) or bound by the contract. Calls are followed with the caller's bindings plus the argument names. Global declarations (`is_global`) are skipped.
4. Call targets exist, there are no call cycles, and C# argument names match their declared parameters.
5. `construct` types, hook event types and hook input types exist.
6. Script diagnostics from compilation (section 9.6).

On failure, the entry is removed from its kind with an error log that includes the content id and, for scripts, the line and column. Loading continues.

This covers the backlog item "Validate spell definitions at load time" (section 15).

---

## 9. Script language

### 9.1 Principles

- Each construct maps 1:1 to a registered expression or instruction type. Scripts have no runtime semantics of their own.
- The grammar engine (lexer, parser, emitter) lives in `CardWars.BattleEngine/Behaviour/DataDriven/Scripting/`, next to `ScriptBehaviour`.
- **The tables are registries (D7).** `ScriptSyntax` holds:
  - binary/unary operator → expression type id, with precedence;
  - statement keyword → instruction type id;
  - type alias → full type id.
  
  Vanilla registers its tables in `OnLoad`. Any mod can register more. These are C# registrations, so a later `OnLoad` replaces an earlier one (4.3, rule 2), and replacements are logged.
- Any registered type can always be written in the generic `node` form (9.4).
- Server and client both run `IBattleEngineMod.OnLoad` on the same content, so both compile scripts. No new project references are needed.

### 9.2 Expressions (Pratt parser)

| Syntax | Compiles to |
|---|---|
| `1`, `1.5`, `"text"`, `true`, `null` | `literal` |
| `name`, `ns:name` | `variable` (bare name → default namespace) |
| `a.b`, `a[b]` | `member`, `index` |
| `-a`, `not a` | `negate`, `not` |
| `* / %`, `+ -` | arithmetic |
| `== != < <= > >=` | comparison |
| `and`, `or`, `??`, `c ? a : b` | `and`, `or`, `coalesce`, `conditional` |
| `[a, b]`, `{ key: a }` | `list`, `object` |
| `a is type` | `is_entity_type` |
| `new type(name: a)` | `construct` |
| `@id`, `@id(name: a)` | `call` |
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
10. postfix `.`, `[]`

The `@` token consumes a whole id (`ns:a/b/c`), so `/` inside an id is never read as division.

**Type positions** (`is`, `new`, `on event`, `on input`, `node`) look up the **alias table** (D9) first, then fall back to a full id with the default namespace. Types with default names (`[DataTagType()]`) already have short ids such as `cardwars:use_card_request_event` or `cardwars:modify_player_pt_block`, so they need no alias. Only types with explicit path ids need one, for example the entities under `battle/entity/*`.

### 9.3 Statements and behaviour files

| Syntax | Compiles to |
|---|---|
| `let x = e` / `const x = e` / `global x = e` | `declare` |
| `x = e` | `set` |
| `if c { } else if c { } else { }` | `if` |
| `while c { }`, `for (i; c; s) { }`, `for x in e { }` | `while`, `for`, `for_each` |
| `stage e`, `stage_all e`, `commit`, `raise e`, `wait` | the matching instructions |
| `return`, `break`, `continue`, `log e` | the matching instructions |

Behaviour file top level:

```
priority 0
on event <type> { ... }
on input <type> { ... }
```

A file in the `functions` kind contains exactly one expression. Comments are `//` and `/* */`.

### 9.4 Generic node form

```
node mymod:roll_dice_expression { sides: 6, bonus: self.atk }
node mymod:shake_camera_instruction { strength: 2 }
```

The compiler resolves the CLR type from the id and compiles each field according to the field's declared type: `IExpression` fields as expressions, `List<IInstruction>` fields as blocks, and so on.

### 9.5 Examples

```
// cardwars/functions/targeting/own_unit_slot.cws
candidate is unit_slot
  and candidate.owner_battlefield_id == state[card.owner_player_id].battlefield_ids[0]
```

```jsonc
// cardwars/rules/default.json
"unit_target_filter": { "script": "@targeting/own_unit_slot and candidate.holding_card_id == null" },
"win_condition":      { "script": "team_alive and alive_team_count == 1" }

// cardwars/cards/spells/bandage.json
"target_filter": { "script": "@targeting/own_unit_slot and candidate.holding_card_id != null" },
"intrinsic_behaviours": [{ "resource": "cardwars:spells/heal" }]
```

```
// cardwars/behaviours/spells/heal.cws  (replaces C# HealUnitSpellBehaviour, same id)
priority 0

on event use_card_request_event {
  if event.is_cancelled or event.card_id != self.id { return }
  if not @cards/can_play(player: self.owner_player_id, card: self, target: event.target_entity_id) { return }

  let slot   = state[event.target_entity_id]
  let target = state[slot.holding_card_id]
  let hp     = @math/min(a: target.hp_max, b: target.hp + self.heal)

  stage new modify_player_pt_block(player_id: self.owner_player_id, amount: -self.pt)
  stage new detach_card_from_player_block(player_id: self.owner_player_id, card_id: self.id)
  stage new set_card_data_block(card_id: target.id, key: "hp", value: hp)
  stage new attach_card_to_graveyard_block(player_id: self.owner_player_id, card_id: self.id)
}
```

The event and block names follow the default snake_case type ids. The field names are illustrative and get checked during phase 5.

### 9.6 Compiler pipeline

`Lexer` (tokens with spans) → `Parser` (Pratt for expressions, recursive descent for statements) → syntax tree → `Emitter` → `CompoundTag` → `FromTag<T>`.

- Diagnostics are collected as `ScriptDiagnostic(Origin, Line, Column, Message)`, so one file reports all of its errors.
- The emitter is deterministic: field order is fixed by the type, not by dictionary iteration. Server and client produce identical trees.
- The syntax tree keeps spans, so validation errors point at script lines. Runtime source maps come later (phase 6).

---

## 10. Rules-driven unit targeting

- Stop copying `unit_target_filter` into unit cards at load, and remove `CardWarsDefinitions.DefaultUnitTargetFilter`.
- `CardTargetFilterEvaluator` uses the card's `target_filter` pointer if present. Otherwise, for unit cards, it uses the active rules' `unit_target_filter` (`CardWarsBattleState.RuleId`).
- Out of scope: the forced overwrite of unit `intrinsic_behaviours` in the same loader. It's noted here so it doesn't surprise anyone when converting summon to data.

---

## 11. Function library (needed to convert C# spells)

Vanilla registers C# functions into the `functions` kind, but only those that `heal` and `multi_stage` need:

| Id | Purpose |
|---|---|
| `cardwars:cards/can_play(player, card, target)` | `BattleActionValidator.CanPlayCard` |
| `cardwars:cards/can_start_play(player, card)` | `CanStartPlayCard` |
| `cardwars:math/min`, `max`, `clamp` | math |
| `cardwars:state/parent_of(entity, type)` | `GameState.GetParent<T>` |

Phase 5 confirms the final list against the two C# spells.

---

## 12. Phases

Each phase ends with `dotnet build CardWars.sln` and `dotnet test` green, and vanilla content loading with no validation errors.

### Phase 1: Content kinds, layout, load order

Phase 1 is split into PRs so each diff stays reviewable.

**1a. Core types** (no behaviour change; nothing uses them yet)
- [x] `ContentRegistry<T>` in Core (last registration wins, logs replacements with both origins).
- [x] `ContentKind<T>` with `TryResolve(pointer, owner, out value)` and script caching in Core. `ContentResolver` folded into the kind; `IContentKind` moved to 1c, where the loader first needs it.
- [x] `ContentPointer.Script`, `ScriptSource`, and the exactly-one-field rule (enforced by `TryResolve`; existing callers move to it in 1d–1f).
- [x] Tests for the registry, the kind's resolution and caching, and pointer shapes.

**1b. Datapack layout** (ids only)
- [ ] Namespace-folder layout in `ModRepository` (D11); `SourceModId` on `ModContentResult`.
- [ ] Move vanilla, test mod and server/client content; update id references.

**1c. Kind loading** (loading path only)
- [ ] `IContentKind`, `ContentKindLoader` and two-pass loading in `SessionRuntime`: all `OnLoad` calls, then the content pass.
- [ ] Vanilla kinds: `attacks`, `rules`, `ability_types`, `cards`, with `Prepare` callbacks. Remove the four `Register*` loaders and the `CompoundTag` registries in `CardWarsDefinitions`.
- [ ] Tests: content replaces content in load order, C# replaces C#, content replaces C#, C# can't replace content, cross-namespace override file, kind without script support.

**1d. Behaviours kind**
- [ ] `behaviours` kind replaces `RegistryFactory<ResourceId, IBehaviour>`; `Transaction` resolves through the kind.
- [ ] Rename C# behaviour ids (4.1) and update card references.

**1e. Functions kind**
- [ ] Named-argument `IDataDrivenFunction`, `call` fix, `ExpressionFunction`, `functions` kind.
- [ ] Replace `IEntityCondition` / `HeroHrtLoseCondition` with `functions/hero/hrt_depleted.json`; remove `EntityConditions`.

**1f. Logic slots as pointers**
- [ ] `target_filter`, `unit_target_filter`, `win_condition` become pointers. Migrate JSON (still JSON definitions in this phase) and tests.
- [ ] Rules-driven unit targeting (section 10).
- [ ] Flat `win` binding ids.

### Phase 2: Contracts and validation
- [ ] `LogicContract` registry; evaluators bind from contracts.
- [ ] Validation pass (8.2), including call cycles and use-site argument checks.
- [ ] Tests: each validation rule; all vanilla content validates.

### Phase 3: Expression language
- [ ] Lexer, Pratt parser, syntax tree, emitter, diagnostics.
- [ ] `ScriptSyntax` registries (operators, aliases); vanilla registrations.
- [ ] `@id(...)` calls; generic `node` form.
- [ ] `FromScript` for the `functions` kind; inline `script` pointers.
- [ ] Reject empty or whitespace-only scripts with a diagnostic.
- [ ] Tests: operators, precedence, aliases, diagnostics, and an **equivalence test** showing the script Bandage filter compiles to the same tree as today's JSON.
- [ ] Migrate the Bandage, multi-stage and rules filters to scripts; add `targeting/own_unit_slot.cws`.

### Phase 4: Statement and behaviour language
- [ ] Statement grammar, keyword registry, behaviour file top level.
- [ ] `FromScript` for the `behaviours` kind.
- [ ] Tests: each instruction matches the `DefinitionSerializationTests` shapes; `wait` / `Resume` from a script.

### Phase 5: Function library and spell conversion
- [ ] Vanilla C# functions (section 11).
- [ ] `spells/heal` and `spells/multi_stage` as `.cws` under the same ids; delete the C# classes.
- [ ] Existing spell tests pass with no changes beyond the ids. This is the acceptance test for the design.
- [ ] Test: a second mod overrides `cardwars:spells/heal` with a script.

### Phase 6: Tooling (later)
- [ ] Runtime source maps.
- [ ] Tag → script printer.
- [ ] Optional declared parameters for content functions.

---

## 13. Out of scope

- Converting `units/summon_to_slot` and `test/ability` (they follow phase 5 the same way).
- Linking `ability_types` to behaviours (the code in `VanillaMod` is commented out).
- Kind-based ids for server and client content.
- Hot reload. The design doesn't block it, because `resource` resolves by id when used.
- Sandboxing beyond `MaxLoopIterations`; editor support for `.cws`.

## 14. Risks

| Risk | Mitigation |
|---|---|
| Scripts drift from JSON semantics | 1:1 mapping rule; equivalence tests in phases 3 and 4 |
| Mod-registered keywords reserve words used as names in other mods' scripts | Log keyword registrations; reject a keyword that matches a contract binding name |
| Callee reads caller bindings implicitly (dynamic scope) | Use-site validation reports unbound names per call |
| Layout move breaks paths in tests and tools | Done in one commit in phase 1; content id references are few (about 15 in JSON) |
| A later DLL mod can't replace content with C# | Thin content wrapper pointing at the C# entry (4.3); revisit if this becomes common |
| Client and server compile differently | Same assembly and content; deterministic emitter |

---

## 15. Backlog from the previous plan

Unfinished items from the earlier battle-engine plan, kept so they aren't lost. They are not part of the data-driven work unless noted.

- [ ] Deck UI and deck-back resolution: a deck shows the most common card back among its cards; ties resolve by first card in deck order.
- [ ] Validate spell definitions at load time (covered by phase 2 validation).
- [ ] Unit/spell deck validation so the wrong card type can't be placed in the wrong deck.
- [ ] Cancelled or invalid casts don't consume the card; tests for successful casts, insufficient Pt, invalid targets, cancellation and graveyard placement.
- [ ] Tests for wrong-stage and wrong-player inputs in multi-stage behaviours.
- [ ] Correctness: draw, play, cast and end turn require the active player; all state mutation goes through blocks/transactions; behaviours can't mutate state directly; tests for all rejected actions; a full battle is playable without debug shortcuts.
- [ ] Battle UI (deck selection popup, card back rendering, deck/graveyard/hand views) and battle polish (animations, turn/camera transitions, world-to-battle transition).

## Verification

```text
dotnet build CardWars.sln
dotnet test src/CardWars.Tests/CardWars.Tests.csproj
godot --headless --path src/CardWars.Client --quit-after 120
```
