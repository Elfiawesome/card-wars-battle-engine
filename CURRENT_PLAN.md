# Current Plan

Goal: make the battle engine functionally correct first. UI and polish are later.

## Scope

- **Part 1 (active):** battle engine correctness, deck population, spells, card data, input requests.
- **Part 2 (stub):** battle UI.
- **Part 3 (stub):** battle presentation and polish.

Do not work on skins, PCK skin selection, world progression, or battle prettification yet.

## Decisions

- First-pass spell behaviors are written in C# and registered manually in `VanillaMod`.
- C# behaviors are not auto-converted later. Each one must be translated into a data-driven `BehaviourDefinition`.
- Keep C# spell behaviors small and built from existing blocks/events/inputs so conversion stays mechanical.
- Card backs are per card via `textures.back`.
- A deck displays the most common card back among its cards.
- Deck back ties resolve by first card in deck order.
- Empty decks fall back to the default card back.
- The engine stays on two core channels: player input into the engine, and authoritative blocks out of the engine.
- Do not add request IDs or extra core routing for player choices.
- A `PromptBlock` is a client-facing data block. It carries the prompt type and payload; the target player is set by `StageBlock(..., playerId)`.
- `PromptBlock` does not mutate battle state and has no block handler yet.
- Client prompt handling uses the session-level `OverlayManager`; do not add prompt state or prompt registries to the battle engine.
- `OverlayManager` has `Instance` and `Global` scopes, each with `Hud`, `Modal`, and `Toast` kinds.
- Battle UI is opened as an instance HUD overlay; `BattleInstance` no longer owns individual UI scene exports.
- Prompt controllers send normal `IInput`s through the overlay action source.
- A multi-stage behavior keeps its own stage state and uses `WaitForInput`/`Resume`.
- Inputs continue through the existing input path; behaviors decide whether an input applies to them.
- Cancellation is an `IInput`, handled by `Resume`, and does not consume the card.
- Do not change `Transaction` or `BattleEngine` for spell prompts.

## Current Progress

- [x] Unit and spell deck entities with stable deck type IDs.
- [x] Starter profile has both decks; spell deck contains `Bandage`.
- [x] Draw validation checks active player, ownership, and non-empty deck.
- [x] Debug client draw: `Q` draws from the unit deck, `E` draws from the spell deck.
- [x] `Bandage` spell definition, C# heal behavior, target filter, and cast test.
- [x] Actual `bandage.json` parses in the test suite.
- [x] Multi-stage spell behavior with `WaitForInput`, `Resume`, `SelectEntityTargetInput`, and `CancelInput`.
- [x] Data-only `PromptBlock` staged by the multi-stage behavior.
- [x] Session-level overlay manager with instance/global scopes and HUD/modal/toast kinds.
- [x] Battle UI is opened directly by `BattleInstance`; hand/inspection are appended instance HUD overlays.
- [x] Entity-target, card-selection, and option prompt scenes have controllers.
- [x] Overlay controllers support typed instance access and callback-based close.
- [x] `HandManager` split into presentation-only card selection/targeting and `CardPlayController` input handling.
- [ ] Deck UI and card backs.

## Spell Model

Spells use `GenericCard`, just like heroes and units.

- A spell's behavior is declared through `intrinsic_behaviours`.
- A spell's valid initial targets are declared through `target_filter`.
- Spell behavior listens to `UseCardRequestEvent` and applies its effects.
- The behavior decides when the card is consumed. It should only stage Pt payment, hand removal, and graveyard movement after its resolution succeeds.
- Cancelling a prompt must leave the spell in hand.
- Multi-step spells use the existing `WaitForInput` mechanism to request additional player choices.
- The same input-request mechanism must work for unit abilities later, not just spells.

Example:

```text
Heal Ally
- target_filter: own unit only
- intrinsic_behaviour: heal_target
- behavior listens to UseCardRequestEvent
- behavior stages: pay Pt, remove from hand, apply heal, send to graveyard
```

Complex example:

```text
Pick 2 ally units to take 5 ATK damage, then pick 1 enemy unit to deal 20 ATK
- behavior waits for first target input
- behavior waits for second target input
- behavior waits for enemy target input
- only after all inputs succeed: pay Pt, consume card, apply effects
- any cancel: return Complete without consuming the card
```

Converting a C# spell behavior to a data-driven definition is manual, not automatic. It is straightforward when the behavior only stages existing blocks, reads card data, and waits for registered inputs. It is not straightforward for custom runtime logic. Keep first-pass C# spells declarative so later conversion is mostly JSON authoring.

## Part 1 - Battle Engine

### 1. Two populated decks

- [x] Add one unit deck and one spell deck to the player setup/profile.
- [x] Give each `Deck` entity a stable deck type/ID.
- [x] Populate the unit deck with unit cards.
- [x] Populate the spell deck with spell cards.
- [x] Pass the correct deck ID when drawing; do not fall back to the first owned deck.
- [x] Reject drawing from a deck the player does not own.
- [x] Add tests for drawing from each deck and invalid deck selection.

The deck entity and draw input already support a deck ID; this work is about populating and selecting them correctly.

### 2. Spell content

- [x] Add spell card JSON under `content/battle/cards/spells/`.
- [x] Give each spell:
  - `card_type: spell`
  - `pt`
  - front/background textures
  - `target_filter` where the initial target is required
  - `intrinsic_behaviours` pointing to its spell behavior
- [x] Add at least:
  - [x] one simple single-target spell
  - [x] one multi-input spell that exercises `WaitForInput`
- [ ] Validate spell definitions at load time:
  - behavior exists
  - target filter parses
  - required textures exist
- [ ] Add unit/spell deck validation so the wrong card type cannot be placed in the wrong deck.

### 3. Spell execution

- [x] Add C# spell behaviors listening to `UseCardRequestEvent`.
- [x] Register each spell behavior manually in `VanillaMod`.
- [x] Point each spell card's `intrinsic_behaviours` at its registered behavior resource.
- [x] Validate Pt and target before staging effects.
- [x] Stage effects, Pt payment, hand removal, and graveyard movement in the correct order.
- [x] Let the behavior decide whether the card is consumed.
- [ ] Ensure a cancelled or invalid cast does not consume the card.
- [ ] Add tests for successful casts, insufficient Pt, invalid targets, cancellation, and graveyard placement.

### 4. Multi-stage behavior input flow

- [x] Keep multi-stage input state inside the spell behavior.
- [x] Use `WaitForInput` between stages.
- [x] Resume with `SelectEntityTargetInput`; the behavior validates entity types.
- [x] Handle `CancelInput` in `Resume` without consuming the card.
- [x] Do not add pending-input state or request IDs to `Transaction` or `BattleEngine`.
- [x] Add a multi-stage test spell: select two allies together, then one enemy.
- [x] Decide the client prompt UX without adding core state.
- [ ] Add tests for wrong-stage and wrong-player inputs.

The engine only needs to continue offering inputs to the waiting behavior; the behavior decides whether the input is relevant.

### 5. PromptBlock data

- [x] Add a data-only `PromptBlock` with prompt type and payload; delivery targets the player.
- [x] Have the multi-stage behavior stage `PromptBlock`.
- [x] Do not store prompt state in the battle state.
- [x] Do not add a block handler for `PromptBlock` yet.
- [x] Add client prompt handling through the session overlay manager.
- [x] Add UI prompt controllers.

The block is delivered through the normal block-batch path. Client behavior is intentionally deferred.

### 6. Card backs data

- [ ] Add `textures.back` to card definitions.
- [ ] Add a default card back resource ID for cards without a back.
- [ ] Add the default card back asset under the client `assets` folder.
- [ ] Expose the back texture through card data and deck data.
- [ ] Resolve a deck back from the most common card back; ties use first card order.
- [ ] Add validation for missing backs.

Card back rendering is Part 2.

### 7. Correctness checks

- [ ] Draw, play, cast, and end turn require the active player.
- [ ] Keep every state mutation inside blocks/transactions.
- [ ] Ensure behaviors cannot mutate the state directly.
- [ ] Add tests for all rejected actions.
- [ ] Verify a full battle can be played without debug-only shortcuts.

## Part 2 - Battle UI (stub)

- [ ] Deck selection popup.
- [ ] Card back rendering for decks, hidden cards, and opponent hands.
- [x] Spell target prompts.
- [x] General prompt overlay manager and prompt GUIs.
- [x] Multi-select prompts for complex spells.
- [ ] Deck/graveyard/hand views and action buttons.

## Part 3 - Battle Polish (stub)

- [ ] Animations and effects.
- [ ] Turn/camera transitions.
- [ ] Presentation and feel.
- [ ] Gray world-to-battle transition.

## Verification

```text
dotnet build CardWars.sln
dotnet test src/CardWars.Tests/CardWars.Tests.csproj
godot --headless --path src/CardWars.Client --quit-after 120
```

Part 1 manual verification:

- Draw from the unit deck and confirm only unit cards are drawn.
- Draw from the spell deck and confirm only spell cards are drawn.
- Cast a simple single-target spell and confirm Pt, effect, and graveyard behavior.
- Cast a multi-input spell and confirm prompts happen in order.
- Cancel a prompt and confirm the spell stays in hand.
- Draw from the wrong deck/player and confirm rejection.
- Finish a battle through the win condition.

## Next Action

`PromptBlock` is now handled through the session-level `OverlayManager`; battle UI is opened directly by `BattleInstance`. Next:

1. Add the remaining multi-stage rejection tests.
2. Finish spell validation and card back data.
3. Verify prompt cancellation and instance-switch cleanup manually.
