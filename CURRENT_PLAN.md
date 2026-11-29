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
- `IBlock`, `IInput`, `IEvent`, and the new `IOutput` are all `IRequest` types.
- Outputs are engine-to-host/player commands. They are not blocks and are not persisted or replayed.
- A prompt is an `IOutput`; it is requested before the behavior returns `WaitForInput`.
- `BehaviourResult` stays an enum. Behaviors emit outputs through `BehaviourContext`, not through the result.
- Cancellation is an `IInput`, sent through the existing input channel. It is not a new channel.
- `Behaviour.Resume(...)` receives the cancel input and decides whether to complete without consuming the card.
- The transaction owns the pending input request and validates the response.

## Current Progress

- [x] Unit and spell deck entities with stable deck type IDs.
- [x] Starter profile has both decks; spell deck contains `Bandage`.
- [x] Draw validation checks active player, ownership, and non-empty deck.
- [x] Debug client draw: `Q` draws from the unit deck, `E` draws from the spell deck.
- [x] `Bandage` spell definition, C# heal behavior, target filter, and cast test.
- [x] Actual `bandage.json` parses in the test suite.
- [ ] `IOutput` request pipeline and cancel input.
- [ ] Multi-step spell, prompt transport, deck UI, and card backs.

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
- [ ] Add at least:
  - [x] one simple single-target spell
  - [ ] one multi-input spell that exercises `WaitForInput`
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

### 4. Input requests for `WaitForInput`

- [ ] Add `IOutput : IRequest`.
- [ ] Add `RequestPlayerInputOutput` containing:
  - request ID
  - player who must respond
  - input type
  - prompt payload/options
- [ ] Add `BehaviourContext.EmitOutput(...)`.
- [ ] Add `BehaviourContext.RequestInput(...)` as the prompt-specific helper.
- [ ] Add a transaction-level output queue and pending input request.
- [ ] Flush newly requested outputs through a `BattleEngine` callback.
- [ ] Keep `BehaviourResult` as an enum; behaviors emit outputs through the context and then return `WaitForInput`.
- [ ] Add `CancelInput : IInput`; cancellation uses the normal input path, not a new channel.
- [ ] Make `Behaviour.Resume(...)` receive the cancel input and let the behavior return `Complete` without consuming the card.
- [ ] Validate that a response matches the pending request ID, player, and input type.
- [ ] Reject random/unsolicited inputs while waiting for a prompt.
- [ ] Add tests for:
  - one prompt
  - multiple sequential prompts
  - wrong request ID
  - wrong player
  - wrong input type
  - cancellation leaving the card in hand

### 5. Server/client bridge for input requests

- [ ] Add an output handler that turns `RequestPlayerInputOutput` into `S2C_BattleInputRequest`.
- [ ] Carry request metadata and prompt payload/options in the packet.
- [ ] Route prompts only to the player specified by the behavior.
- [ ] Add an optional request ID to the existing `C2S_BattleInput` response envelope.
- [ ] Route selection and `CancelInput` responses back to the pending behavior.
- [ ] Add a minimal client prompt resolver stub keyed by input type; full prompt GUIs belong to Part 2.
- [ ] Verify a multi-input spell can complete and fail/cancel over the real packet path.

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
- [ ] Spell target prompts.
- [ ] General input prompt registry and prompt GUIs.
- [ ] Multi-select prompts for complex spells.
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

Implement the `IOutput` request pipeline and `CancelInput` next. Add a multi-input C# spell to prove:

1. The behavior emits a prompt output and returns `WaitForInput`.
2. The transaction stores and validates the pending request.
3. Selection and cancellation both resume through the existing input path.
4. The spell is consumed only after all required inputs succeed.

After that, connect the output request to the server/client packet bridge with a minimal client prompt stub.
