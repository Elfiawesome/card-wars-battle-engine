# Current Plan

## Active Work - Client System Overhaul

Goal: clean up client instance ownership, UI layering, packet routing, and overlay/prompt handling without changing battle rules or adding another abstraction layer.

This plan replaces the earlier idea of `ClientInstanceHost` and `ClientInstanceScope`. Neither is needed.

### Target Structure

```text
GameSession
  ClientRuntime
    ClientRegistry
    ClientUiHost
    Active ClientInstance (World / Battle)
```

`ClientRuntime` owns the session-level services and the active instance.

```text
ClientInstanceContext
  PlayerId
  ClientRegistry Registry
  ClientUiHost Ui
  SendPacket
  Logger
```

The context is passed into the instance. It is not a scope object and it is not owned by the instance.

### Ownership Rules

- `ClientRuntime` owns:
  - network packet processing
  - active instance switching
  - client content/registry
  - session-global UI such as pause, settings, and connection screens
- `ClientInstance` owns:
  - its scene root and instance-specific state
  - its persistent HUD and local views
  - instance-specific overlays, scoped to that instance
- `ClientUiHost` owns:
  - overlay layers and modal stack
  - input focus and modal/pass-through behavior
  - opening/closing overlay scenes
  - closing overlays when their owner instance exits

Persistent HUD can remain in the instance scene. Temporary screens, modals, prompts, deck editors, and notifications go through `ClientUiHost`.

### ClientInstanceContext

- Remove `ClientInstanceRegistry`.
- The context directly provides the real app registry and UI host.
- No instance registry wrapper.
- No nullable `Registry.Client?` chain in instance code.
- `ClientInstance` gets:
  - `Initialize(context)` before entering the tree
  - `OnEnter()` after being added
  - `OnExit()` before removal
- `ClientRuntime` removes and queues the old instance for deletion after `OnExit`.

### ClientUiHost

`ClientUiHost` is the session-level UI plumbing. It is not a battle-only overlay manager.

```text
ClientUiHost
  HUD layer
  Modal layer
  Toast layer
```

```csharp
public sealed record OverlayRequest(
    ResourceId OverlayId,
    DataTag Payload,
    OverlayOptions Options
);

public sealed record OverlayOptions(
    bool Modal = true,
    bool PassThroughInput = false,
    bool CloseOnInstanceChange = true
);
```

```csharp
public interface IOverlayHandle
{
    void Close();
    event Action? Closed;
}
```

```text
OverlayManager
  Open(request, owner) -> IOverlayHandle
  Close(handle)
  CloseOwnedBy(owner)
  CloseAll()
```

- Overlay controllers are scene scripts derived from a shared overlay base, not reflection-based `node.Set(...)` assignments.
- Overlay IDs map to scene IDs and default options through a client overlay registry.
- The top modal owns input. Pass-through overlays sit on the HUD layer and do not block 3D input.
- Closing an instance closes all overlays owned by that instance.

### UI Ownership Examples

- Pause/settings: opened by `ClientRuntime`; owner = global session.
- Connection/error dialogs: global session UI.
- Character/world HUD: owned by `WorldInstance`; usually stays in the world scene.
- Deck editor: opened by `WorldInstance`; owner = world instance.
- Quest/event screens: runtime-owned if globally available, otherwise world-owned.
- Battle HUD and targeting: owned by `BattleInstance`.
- Multi-stage spell prompt: opened by `BattleInstance`; owner = battle instance.

### Prompt Handling

Keep `PromptBlock` as data only.

```text
PromptBlock
-> client prompt controller
-> ClientUiHost overlay
-> SelectEntityTargetInput / CancelInput
```

- `BattleInstance` must not directly manage overlay internals.
- The prompt controller maps `PromptType` to the right overlay and presenter.
- The overlay controller reads the payload and sends the relevant input.
- Cancelling closes the overlay and leaves the card in hand.
- No prompt state or request IDs are added to `Transaction` or `BattleEngine`.

## Phases

### Phase 0 - Baseline and Guardrails

- [ ] Keep current build/tests green before structural changes.
- [ ] Do not add gameplay features during the client overhaul.
- [ ] Document the final structure in `Project Design.md` when implemented.
- [ ] Keep `PromptBlock`, battle rules, and packet formats unchanged unless required.

### Phase 1 - Client UI Host

- [x] Add `ClientUiHost` under the client runtime.
- [x] Add HUD, modal, and toast layering.
- [x] Add overlay request/handle/options contracts.
- [x] Add overlay controller interface and use the existing UI scene registry.
- [x] Implement owner-based cleanup and modal/pass-through input rules.
- [ ] Move the current `OverlayManager` behavior into `ClientUiHost`.
- [x] Keep existing battle UI working during the transition.

### Phase 2 - Instance Context and Lifecycle

- [x] Extend `ClientInstanceContext` with `ClientUiHost`.
- [ ] Remove `ClientInstanceRegistry`.
- [ ] Remove nullable registry chains from instance/view code.
- [ ] Add `OnEnter`/`OnExit` lifecycle to `ClientInstance`.
- [ ] Update `ClientRuntime.SwitchInstance` to:
  - close overlays owned by the old instance
  - call `OnExit`
  - remove and queue-free the old instance
  - initialize, add, and call `OnEnter` on the new instance
- [ ] Update `WorldInstance` and `BattleInstance` to the new context.
- [ ] Verify packet routing still goes instance first, then global handlers.

### Phase 3 - Battle UI and Prompts

- [ ] Move `PromptBlock` handling out of `BattleInstance`.
- [ ] Add a battle prompt controller.
- [ ] Register entity-target and card-selection prompt overlays.
- [ ] Route prompt responses through `ClientInstanceContext.SendPacket`.
- [ ] Remove the battle-local overlay manager.
- [ ] Verify:
  - multi-stage spell prompts
  - pass-through 3D target selection
  - modal card selection
  - cancellation
  - overlay cleanup on battle exit
- [ ] Keep the battle HUD in the battle scene.

### Phase 4 - World and Global UI

- [ ] Add global pause/settings screens through `ClientUiHost`.
- [ ] Move world-owned deck editor UI to world-owned overlays.
- [ ] Decide whether quests/events are global or world-owned.
- [ ] Verify modal input blocks world movement correctly.
- [ ] Verify overlays close when switching between world and battle.

### Phase 5 - Cleanup

- [ ] Delete the old instance registry/overlay manager code.
- [ ] Remove direct `UserInterface.Instantiate` calls from instance implementation code where the UI host should own them.
- [ ] Update `Project Design.md`, `AGENTS.md`, and `DESIGN_PHILOSOPHY.md`.
- [ ] Run full verification.

## Parked Battle Work

Already implemented:

- Unit and spell decks with stable deck types.
- Starter profile with both decks.
- `Bandage` heal spell.
- Multi-stage test spell using `WaitForInput`, `Resume`, `SelectEntityTargetInput`, and `CancelInput`.
- Data-only `PromptBlock`.
- Minimal prompt UI scenes under `scenes/cardwars/ui/prompts/`.

Remaining battle work after the overhaul:

- Spell rejection tests.
- Spell definition validation.
- Per-card back textures and deck back selection.
- Final client prompt UX.

## Verification

Every phase:

```text
dotnet build CardWars.sln
dotnet test src/CardWars.Tests/CardWars.Tests.csproj
godot --headless --path src/CardWars.Client --quit-after 120
```

Manual checks:

- Switch world -> battle -> world without leaked instance nodes or overlays.
- Open and close a battle prompt.
- Cancel a prompt and confirm the spell remains in hand.
- Open pause/settings while in world and battle.
- Open a world-owned deck editor and close the world instance.
- Confirm modal UI blocks world movement and pass-through prompts do not block 3D targeting.

## Risks

- Input conflicts between 3D targeting and modal UI.
- Godot lifecycle order when removing instances during active overlays.
- Overlay ownership leaks if instances are switched without cleanup.
- Accidentally moving gameplay rules into UI code.
- Making the UI host too generic before a second real use case exists.

## Current Decision

Do not add `ClientInstanceHost` or `ClientInstanceScope`. Use `ClientRuntime` for active-instance management and `ClientInstanceContext` for injected services.
