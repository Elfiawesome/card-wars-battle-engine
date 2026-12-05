using System;
using System.Collections.Generic;
using System.Linq;
using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.Rules;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.Client.scripts.core.ui;
using CardWars.Client.scenes.core.game_session;
using CardWars.Client.scripts.cardwars.registry;
using CardWars.Client.scenes.cardwars.ui.battle;
using CardWars.Client.scenes.cardwars.ui.battle.battle_hud;
using CardWars.Core.Data.Tags;
using CardWars.Client.scripts.cardwars.systems;
using CardWars.Client.scripts.core.packet;
using CardWars.Core.Network.Packet;
using CardWars.Core.Registry;
using CardWars.Vanilla.Shared;
using CardWars.Vanilla.Shared.Packet;
using Godot;
using CardWars.BattleEngine.Vanilla.State;

namespace CardWars.Client.scenes.cardwars.instance.battle;

public partial class BattleInstance : ClientInstance
{
	public BattleViewRegistry? BattleView => Registry.GetExtension<BattleViewRegistry>();
	public BattleClientRuntime? BattleRuntime => Registry.GetExtension<BattleClientRuntime>();

	[Export] public AttackController? AttackControllerNode;
	[Export] public CardPlayController? CardPlayController;
	[Export] public Node3D? PlayspaceNode;
	[Export] public Camera? CameraNode;

	public HandManager? HandManager { get; private set; }
	public InspectionPanelManager? InspectionPanel { get; private set; }
	public event Action? StateSynced;
	private BattleGameOverOverlay? _gameOverOverlay;

	public BattleAnimationHandler AnimationHandler = new();
	public TargetHighlighter TargetHighlighter = new();
	public BattleActionValidator? ActionValidator { get; private set; }

	public GameState State = new();
	private TurnState _oldTurnState = new();

	public IReadOnlyDictionary<EntityId, EntityNode3D> EntityNodes => _entityNodes;
	private readonly Dictionary<EntityId, EntityNode3D> _entityNodes = [];

	public IReadOnlyDictionary<EntityId, EntityNode3D> PendingFreeNodes => _pendingEntityNodes;
	private readonly Dictionary<EntityId, EntityNode3D> _pendingEntityNodes = [];

	public EntityNode3D? Hovered3DTarget;
	public Action<EntityNode3D>? OnHovered3DTargetClicked;

	// Test random node TODO: REMOVE LTR
	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventKey inputEventKey)
		{
			if (inputEventKey.Keycode == Key.Space && inputEventKey.Pressed)
			{
				SendInput(new EndTurnRequestInput());
			}
			// if (inputEventKey.Keycode == Key.Q && inputEventKey.Pressed)
			// 	DrawFromDeck(SharedIds.DeckTypes.Unit);
			// if (inputEventKey.Keycode == Key.E && inputEventKey.Pressed)
			// 	DrawFromDeck(SharedIds.DeckTypes.Spell);

			if (inputEventKey.Keycode == Key.Q && inputEventKey.Pressed)
			{
				// Test open deck selection prompt
				var decks = new ListTag();
				foreach (var deck in State.OfType<Deck>().Where(deck => deck.OwnerPlayerId == MyPlayerId))
				{
					if (State.Get<GenericCard>(deck.CardIds.FirstOrDefault()) is { } card)
					{
						decks.Add(new ObjectRefTag(card));
					}
				}
				Context.Overlays.Open(new OverlayRequest(
					OverlayScope.Instance,
					OverlayKind.Modal,
					SharedIds.Prompts.DeckSelection,
					Payload: new CompoundTag().Set("deck", decks),
					SendInput: SendInput
				));
			}
		}
	}

	private void DrawFromDeck(ResourceId deckType)
	{
		var deck = State.OfType<Deck>().FirstOrDefault(deck => deck.OwnerPlayerId == MyPlayerId && deck.DeckType == deckType);
		if (deck is not null) SendInput(new DrawCardRequestInput(deck.Id, MyPlayerId));
	}

	public override void _Ready()
	{
		if (BattleRuntime is { } runtime) ActionValidator = new(runtime.Engine);



		HandManager = Context.Overlays.Open<HandManager>(new OverlayRequest(
			OverlayScope.Instance,
			OverlayKind.Hud,
			SharedIds.UI.BattleHandManager,
			SendInput: SendInput));

		var mouseControl = Context.Overlays.Open<MouseControl>(new OverlayRequest(
			OverlayScope.Instance,
			OverlayKind.Hud,
			SharedIds.UI.BattleMouseControl,
			Parent: HandManager));
		if (mouseControl is { } control) control.CameraNode = CameraNode;

		InspectionPanel = Context.Overlays.Open<InspectionPanelManager>(new OverlayRequest(
			OverlayScope.Instance,
			OverlayKind.Hud,
			SharedIds.UI.BattleInspectionPanelManager));

		if (HandManager is not null)
			HandManager.InspectionPanels = InspectionPanel;

		if (AttackControllerNode is not null) AttackControllerNode.Setup(this, HandManager);
		if (CardPlayController is not null) CardPlayController.Setup(this, HandManager);
		AnimationHandler.Completed += ReleasePendingNodes;
	}

	public override void _Process(double delta)
	{
		base._Process(delta);
		AnimationHandler.Process(this, delta);
		TargetHighlighter.Process(this);
	}

	public void FocusOn(EntityId entityId)
		=> CameraNode?.SetTarget(GetEntityNode<EntityNode3D>(entityId));

	private bool TryFocusOn(EntityId entityId)
	{
		if (CameraNode is null) return false;

		var node = GetEntityNode<EntityNode3D>(entityId);
		if (node is null) return false;

		CameraNode.SetTarget(node);
		return true;
	}

	public override bool OnPacket(IPacket packet, PacketContextClient context)
	{
		switch (packet)
		{
			case S2C_BattleBlockBatch battleBlockBatch:
				ProcessBlockBatch(battleBlockBatch.Batch);
				return true;
			case S2C_BattleSyncSnapshot battleSyncSnapshot:
				// USe packet here since snapshot is not really a atomic change but a snapshot. The team switching
				// we can ignore first since even if switch team we can assume the next cards on enemy will be covered
				if (BattleRuntime is not { } battleRuntime) return true;
				State.FromSnapshot(battleSyncSnapshot.GameStateSnapshot, battleRuntime.Engine.DataTags);
				SyncState();
				ReleasePendingNodes();
				return true;
		}

		return false;
	}

	public void ProcessBlockBatch(BlockBatch batch)
	{
		foreach (var block in batch.Blocks)
		{
			BattleRuntime?.Engine.BlockHandlers.Execute(State, block);
		}
		SyncState();

		foreach (var prompt in batch.Blocks.OfType<PromptBlock>())
		{
			var kind = Registry.PromptOverlays.Get(prompt.PromptType);
			Context.Overlays.Open(new OverlayRequest(
				OverlayScope.Instance,
				kind,
				prompt.PromptType,
				Payload: prompt.Payload,
				SendInput: SendInput));
		}

		// Play animation
		var parsedAnimationId = ResourceId.Parse(batch.AnimationId);
		if (!parsedAnimationId.IsEmpty)
		{
			var animation = BattleView?.Animations.Create(parsedAnimationId);
			if (animation is not null) { animation.Data = batch.AnimationArgs; AnimationHandler.QueueAnimation(animation); return; }
		}
		if (!AnimationHandler.IsBusy) ReleasePendingNodes();
	}

	public void SyncState()
	{
		if (BattleView is null) return;
		if (PlayspaceNode is null) return;

		// Handle Entity Clenup & Handling
		BattleView.EntityViewHandlers.Execute(this, State);
		TargetHighlighter.Invalidate();

		// Handle Layout
		var defaultId = BattleView.DefaultLayoutId;
		var layoutHandler = BattleView.LayoutHandler.Get(State.Ext.GetOrCreate<CardWarsBattleState>().Layout.Layout) ?? BattleView.LayoutHandler.Get(defaultId);
		layoutHandler?.Compute(this);

		// Set Camera
		UpdateCamera();
		UpdateGameOver();
		AttackControllerNode?.OnStateSynced();
		StateSynced?.Invoke();

		// Update pt label TODO: Temp...
		// GetNode<Label>("UI/ButtonsOverlay/MarginContainer/VBoxContainer/Label").Text = $"Pt: {State.Get<Player>(MyPlayerId)?.Pt ?? 0}";
	}

	private void UpdateGameOver()
	{
		var outcome = State.Ext.GetOrCreate<CardWarsBattleState>().Outcome;
		var text = outcome.IsGameOver
			? outcome.IsDraw
				? "Draw"
				: outcome.WinningTeam is { } team ? $"Team {team} Wins!" : "Game Over"
			: null;

		if (text is null)
		{
			if (_gameOverOverlay is { } overlay)
			{
				Context.Overlays.Close(overlay);
				_gameOverOverlay = null;
			}
			return;
		}

		if (_gameOverOverlay is null)
		{
			_gameOverOverlay = Context.Overlays.Open<BattleGameOverOverlay>(new OverlayRequest(
				OverlayScope.Instance,
				OverlayKind.Modal,
				SharedIds.UI.BattleGameOver,
				Payload: new CompoundTag().Set("text", text)));
		}
		else
		{
			_gameOverOverlay.SetText(text);
		}
	}

	private void UpdateCamera()
	{
		var turn = State.Ext.GetOrCreate<CardWarsBattleState>().Turn;
		if (turn.TurnOrder.Count == 0 || turn.TurnIndex >= turn.TurnOrder.Count) return;
		if (_oldTurnState is { } old && turn.Equals(old)) return;

		var playerTurnId = turn.TurnOrder[turn.TurnIndex];
		if (State.Get(playerTurnId) is not Player player) return;

		var battlefieldId = player.BattlefieldIds.FirstOrDefault();
		if (battlefieldId.IsNone) return;
		if (!TryFocusOn(battlefieldId)) return;

		_oldTurnState = turn.Clone();
	}

	// --- Entity Nodes Accessors ---
	public bool HasEntityNode(EntityId id) => _entityNodes.ContainsKey(id);

	public IReadOnlyList<EntityId> GetEntityNodeIds<T>() where T : EntityNode3D
		=> [.. _entityNodes.Where(kv => kv.Value is T).Select(kv => kv.Key)];

	public IReadOnlyList<T> GetEntityNodes<T>() where T : EntityNode3D
		=> [.. _entityNodes.Where(kv => kv.Value is T).Select(kv => kv.Value).Cast<T>()];

	public T? GetEntityNode<T>(EntityId id) where T : EntityNode3D
		=> _entityNodes.TryGetValue(id, out var node) && node is T typed ? typed : null;

	public T? GetOrCreateEntityNode<T>(ResourceId sceneId, EntityId id) where T : EntityNode3D
	{
		if (_entityNodes.TryGetValue(id, out var existing) && existing is T existingTyped) return existingTyped;
		var node = BattleView?.EntityScene.Instantiate<T>(sceneId);
		if (node is null) return null;

		node.Name = id.ToString();
		_entityNodes[id] = node;
		node.Setup(this, id);
		return node;
	}

	// --- Pending Entity Nodes Accessors ---
	public bool HasPendingEntityNode(EntityId id) => _pendingEntityNodes.ContainsKey(id);

	public IReadOnlyList<EntityId> GetPendingEntityNodeIds<T>() where T : EntityNode3D
		=> [.. _pendingEntityNodes.Where(kv => kv.Value is T).Select(kv => kv.Key)];

	public IReadOnlyList<T> GetPendingEntityNodes<T>() where T : EntityNode3D
		=> [.. _pendingEntityNodes.Where(kv => kv.Value is T).Select(kv => kv.Value).Cast<T>()];

	public T? GetPendingEntityNode<T>(EntityId id) where T : EntityNode3D
		=> _pendingEntityNodes.TryGetValue(id, out var node) && node is T typed ? typed : null;

	// Entity Node freeing ssytems
	public bool FreeEntityNode(EntityId id)
	{
		// For now Idk if i want to handle at a handler level or instance level
		if (!_entityNodes.Remove(id, out var node)) return false;
		_pendingEntityNodes.Add(id, node);
		return true;
	}

	private void ReleasePendingNodes()
	{
		foreach (var node in _pendingEntityNodes)
		{
			if (IsInstanceValid(node.Value)) node.Value.QueueFree();
		}
		_pendingEntityNodes.Clear();
	}

	// Keeps a node under its owner's node; falls back to the playspace.
	public void AttachNodeToOwner(EntityNode3D node, EntityId? ownerId)
	{
		if (PlayspaceNode is null) return;
		var target = ownerId is { } id && GetEntityNode<EntityNode3D>(id) is { } ownerNode ? ownerNode : PlayspaceNode;
		var current = node.GetParent();
		if (current == target) return;

		if (current is Node formerParent) formerParent.RemoveChild(node);
		target.AddChild(node);
	}

	public void SendInput(IInput input)
		=> SendPacket(new C2S_BattleInput() { Input = input });
}

public readonly record struct HighlightBounds(Vector3 Center, Vector2 Size, float Rotation = 0f);

public partial class EntityNode3D : Node3D
{
	public Action? OnMouseEntered;
	public Action? OnMouseExited;
	public Action? OnMouseClicked;

	public BattleInstance? BattleInstance { get; set; } // TODO: Rename to something else ig?
	public EntityId EntityId { get; set; } = EntityId.None;
	public bool IsValidTarget { get; private set; }

	private TargetHighlight? _targetHighlight;

	public virtual HighlightBounds? GetHighlightBounds() => null;

	public void SetValidTarget(bool valid)
	{
		IsValidTarget = valid;

		if (!valid)
		{
			if (_targetHighlight is not null)
			{
				RemoveChild(_targetHighlight);
				_targetHighlight.QueueFree();
				_targetHighlight = null;
			}

			return;
		}

		if (GetHighlightBounds() is not { } bounds) return;

		if (_targetHighlight is null)
		{
			_targetHighlight = BattleInstance?.Registry.UserInterface.Instantiate<TargetHighlight>(SharedIds.UI.TargetHighlight);
			if (_targetHighlight is null) return;

			AddChild(_targetHighlight);
		}

		_targetHighlight.Configure(bounds);
		_targetHighlight.SetHighlighted(true);
	}

	public override void _Process(double delta)
	{
		if (IsValidTarget)
		{
			_targetHighlight?.SetHovered(BattleInstance?.Hovered3DTarget == this);
		}
	}

	public T? GetData<T>(EntityId? entityId = null) where T : IEntity
		=> BattleInstance?.State.Get(entityId ?? EntityId) is T typed ? typed : default;

	public bool TryGetData<T>(out T? data, EntityId? entityId = null) where T : IEntity
	{
		data = GetData<T>(entityId ?? EntityId);
		return data is not null;
	}

	private bool _hasHookedMouseEvents = false;

	public void Setup(BattleInstance battleInstance, EntityId entityId)
	{
		BattleInstance = battleInstance;
		EntityId = entityId;
	}

	public void HookMouseEvents()
	{
		if (BattleInstance is { } instance)
		{
			if (!_hasHookedMouseEvents)
			{
				OnMouseEntered += () => { instance.Hovered3DTarget = this; };
				OnMouseExited += () => { instance.Hovered3DTarget = null; };
				OnMouseClicked += () => { instance.OnHovered3DTargetClicked?.Invoke(this); };
				_hasHookedMouseEvents = true;
			}
		}
	}
}