using System;
using System.Collections.Generic;
using System.Linq;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scenes.cardwars.instance.battle.entities;
using CardWars.Client.scenes.cardwars.ui.card_display;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Registry;
using CardWars.Vanilla.Shared;
using Godot;

namespace CardWars.Client.scenes.cardwars.ui.battle.battle_hud;

public partial class HandManager : Control, IOverlayController
{
	public const int IndexGap = 3;

	public int HoverZIndex => _cardOrder.Count * IndexGap;
	public Vector2 CardScale = Vector2.One * 0.25f;

	public CardDisplay? HoveredCard { get; private set; }
	public CardDisplay? SelectedCard { get; private set; }
	public EntityId? SelectedCardId { get; private set; }
	public bool IsExclusiveSelection { get; private set; }
	public IReadOnlyCollection<EntityId> Targets => _targets;

	public BattleInstance? BattleInstance { get; private set; }
	public InspectionPanelManager? InspectionPanels { get; set; }

	public event Action<EntityId>? CardClicked;

	private readonly Dictionary<EntityId, CardDisplay> _cards = [];
	private readonly List<EntityId> _cardOrder = [];
	private readonly HashSet<EntityId> _targets = [];

	private LineArrow? _lineArrow;
	private EntityNode3D? _lastInspectionTarget;

	public IReadOnlyDictionary<EntityId, CardDisplay> Cards => _cards;

	public void Open(OverlayContext context)
	{
		if (context.GetInstance<BattleInstance>() is not { } battleInstance)
		{
			context.Host.Close(context.View);
			return;
		}

		Setup(battleInstance);
	}

	public void Close(Action onClosed)
	{
		ClearSelectionInternal();
		onClosed();
	}

	public void Setup(BattleInstance battleInstance)
	{
		if (BattleInstance is not null)
			throw new InvalidOperationException("Hand manager has already been initialized.");

		BattleInstance = battleInstance;
	}

	public override void _Ready()
	{
		Resized += ArrangeCards;
	}

	public override void _Process(double delta)
	{
		UpdateArrow();
		UpdateInspection();
	}

	public bool SelectCard(EntityId cardId, IReadOnlyCollection<EntityId> targetIds, bool exclusive = false)
	{
		if (!_cards.TryGetValue(cardId, out var card)) return false;

		SelectedCard = card;
		SelectedCardId = cardId;
		IsExclusiveSelection = exclusive;
		_targets.Clear();
		_targets.UnionWith(targetIds);

		EnsureLineArrow();
		BattleInstance?.TargetHighlighter.Set(this, _targets);
		ArrangeCards();
		return true;
	}

	public void ClearSelection()
	{
		ClearSelectionInternal();
		ArrangeCards();
	}

	public CardDisplay? GetCard(EntityId entityId)
		=> _cards.TryGetValue(entityId, out var card) ? card : null;

	public void AddCard(EntityId id)
	{
		if (BattleInstance is not { } instance || instance.State.Get<GenericCard>(id) is not { } entity) return;
		if (entity.GetDisplayStyle(instance.BattleView?.DefaultCardDisplay) is not { } displayId) return;

		var card = instance.Registry.UserInterface.Instantiate<CardDisplay>(displayId);
		if (card is null) return;

		card.Scale = Vector2.Zero;
		card.Position = Vector2.Zero;
		card.MouseEntered += () => OnCardMouseEntered(card);
		card.MouseExited += () => OnCardMouseExited(card);
		card.GuiInput += @event => OnCardGuiInput(@event, card);

		AddChild(card);
		card.SetData(entity.Data, instance.Registry);
		card.SetDisplay(CardDisplay.DisplayType.Full);

		_cards[id] = card;
		_cardOrder.Add(id);
		ArrangeCards();
	}

	public void RemoveCard(EntityId id)
	{
		if (!_cards.TryGetValue(id, out var card)) return;

		_cards.Remove(id);
		_cardOrder.Remove(id);

		if (HoveredCard == card) HoveredCard = null;
		if (SelectedCardId == id) ClearSelectionInternal();

		card.currentAnimationTween?.Kill();
		card.currentAnimationTween = null;
		card.MouseFilter = MouseFilterEnum.Ignore;

		var tween = card.CreateTween()
			.SetParallel(true)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
		tween.TweenProperty(card, "scale", Vector2.Zero, 0.25);
		tween.TweenProperty(card, "position", card.Position + new Vector2(0f, 50f), 0.25);
		tween.TweenProperty(card, "modulate:a", 0.0, 0.25);
		tween.TweenProperty(card, "rotation", card.Rotation - Mathf.Pi / 4, 0.25);
		tween.Finished += card.QueueFree;

		ArrangeCards();
	}

	private void OnCardMouseEntered(CardDisplay card)
	{
		if (!card.Visible) return;
		HoveredCard = card;
		ArrangeCards();
	}

	private void OnCardMouseExited(CardDisplay card)
	{
		if (HoveredCard != card) return;
		HoveredCard = null;
		ArrangeCards();
	}

	private void OnCardGuiInput(InputEvent @event, CardDisplay card)
	{
		if (IsExclusiveSelection) return;
		if (@event is not InputEventMouseButton button
			|| !button.Pressed
			|| button.ButtonIndex != MouseButton.Left) return;

		var cardId = _cards.FirstOrDefault(entry => ReferenceEquals(entry.Value, card)).Key;
		if (cardId.IsNone) return;
		CardClicked?.Invoke(cardId);
	}

	private void UpdateArrow()
	{
		if (_lineArrow is not { } arrow) return;

		if (BattleInstance?.Hovered3DTarget is not { } target
			|| BattleInstance.CameraNode is not { } camera)
		{
			arrow.FollowMouse();
			return;
		}

		if (_targets.Contains(target.EntityId))
			arrow.SnapTo(camera, target);
		else
			arrow.FollowMouse();
	}

	private void UpdateInspection()
	{
		if (BattleInstance is not { } battle) return;

		if (battle.Hovered3DTarget is not { } target)
		{
			if (_lastInspectionTarget is not null)
			{
				InspectionPanels?.ClearInspectionPanels();
				_lastInspectionTarget = null;
			}
			return;
		}

		// Inspection for Status Effect 3D
		if (_lastInspectionTarget == target) return;
		InspectionPanels?.ClearInspectionPanels();
		_lastInspectionTarget = target;

		var id = battle.EntityNodes.FirstOrDefault(entry => ReferenceEquals(entry.Value, target)).Key;
		if (id.IsNone) return;

		if (battle.State.Get<StatusEffect>(id) is { } status)
		{
			if (battle.BattleView is not { } statusBattleView) return;
			if (battle.CameraNode is not { } statusCamera) return;
			if (!battle.EntityNodes.TryGetValue(status.OwnerCardId, out var statusCardNode) || statusCardNode is not Card3D statusCard3D) return;
			if (battle.State.Get<GenericCard>(status.OwnerCardId) is not { } statusCard) return;
			if (InspectionPanels is null) return;

			InspectionPanels.AddPanels(
				InspectionPanels.GetPanelsData(
					InspectionPanelManager.PanelGroupings.StatusEffects,
					statusCard,
					battle.Registry,
					battle.State),
				statusBattleView,
				battle.Registry);
			InspectionPanels.ArrangePanels(GetScreenRect(statusCard3D, statusCamera));
			return;
		}

		// Inspection for Card 3D
		if (battle.State.Get<UnitSlot>(id)?.HoldingCardId is not { } cardId) return;
		if (battle.State.Get<GenericCard>(cardId) is not { } card) return;
		if (battle.BattleView is not { } battleView) return;
		if (!battle.EntityNodes.TryGetValue(cardId, out var cardTarget) || cardTarget is not Card3D card3D) return;
		if (battle.CameraNode is not { } camera) return;

		var rect = GetScreenRect(card3D, camera);
		InspectionPanels?.AddPanels(InspectionPanels.GetPanelsData([
			InspectionPanelManager.PanelGroupings.Ability,
			InspectionPanelManager.PanelGroupings.SpAtks,
			InspectionPanelManager.PanelGroupings.StatusEffects,
		], card, BattleInstance.Registry, battle.State), battleView, BattleInstance.Registry);
		InspectionPanels?.ArrangePanels(rect);
	}

	private static Rect2 GetScreenRect(Card3D card, Camera3D camera)
	{
		if (card.CollisionShape is not { } collisionShape) return new();

		var half = card.BoxShape.Size / 2.0f;
		var transform = collisionShape.GlobalTransform;

		var min = new Vector2(float.MaxValue, float.MaxValue);
		var max = new Vector2(float.MinValue, float.MinValue);

		for (var i = 0; i < 8; i++)
		{
			var corner = new Vector3(
				(i & 1) == 0 ? -half.X : half.X,
				(i & 2) == 0 ? -half.Y : half.Y,
				(i & 4) == 0 ? -half.Z : half.Z);

			var screen = camera.UnprojectPosition(transform * corner);
			min = min.Min(screen);
			max = max.Max(screen);
		}

		return new Rect2((min + max) / 2.0f, max - min);
	}

	private void EnsureLineArrow()
	{
		if (_lineArrow is not null) return;

		_lineArrow = BattleInstance?.Registry.UserInterface.Instantiate<LineArrow>(SharedIds.UI.LineArrow);
		if (_lineArrow is not null) AddChild(_lineArrow);
	}

	private void ClearSelectionInternal()
	{
		SelectedCard = null;
		SelectedCardId = null;
		IsExclusiveSelection = false;
		_targets.Clear();

		BattleInstance?.TargetHighlighter.Clear(this);
		_lineArrow?.QueueFree();
		_lineArrow = null;
	}

	private void ArrangeCards()
	{
		var cards = _cardOrder
			.Where(_cards.ContainsKey)
			.Select(id => _cards[id])
			.ToList();

		if (cards.Count == 0)
		{
			HoveredCard = null;
			InspectionPanels?.ClearInspectionPanels();
			ClearSelectionInternal();
			return;
		}

		var cardSize = cards[0].Size;
		var cardWidth = cardSize.X * CardScale.X;
		var handCenter = new Vector2(Size.X / 2, Size.Y);
		var availableWidth = Size.X - 400f;
		var desiredSpacing = cardWidth * 0.55f;
		var spacing = cards.Count > 1
			? Math.Min(desiredSpacing, availableWidth / (cards.Count - 1))
			: 0;
		var halfRange = (cards.Count - 1) / 2.0f;

		Rect2? inspectionRect = null;

		for (var index = 0; index < cards.Count; index++)
		{
			var card = cards[index];
			card.Visible = true;
			card.ZIndex = index * IndexGap;

			var offset = index - halfRange;
			var normalizedOffset = offset / Math.Max(halfRange, 1);
			var position = new Vector2(
				handCenter.X + offset * spacing,
				handCenter.Y - 15.0f * normalizedOffset * normalizedOffset) - card.Size / 2;
			var rotation = float.DegreesToRadians(12.0f * normalizedOffset);
			var scale = CardScale;

			if (ReferenceEquals(card, SelectedCard))
			{
				position = new Vector2(handCenter.X + handCenter.X / 2, handCenter.Y / 2) - card.Size / 2;
				rotation = 0f;
				scale *= 0.8f;
				card.ZIndex = HoverZIndex;

				if (_lineArrow is not null)
					_lineArrow.Position = position + card.Size / 2;
			}
			else if (SelectedCard is null && ReferenceEquals(card, HoveredCard))
			{
				position.Y -= 300f;
				rotation = 0f;
				scale *= 1.2f;
				card.ZIndex = HoverZIndex;
				inspectionRect = new Rect2(position + card.Size / 2, scale * card.Size);
			}
			else if (SelectedCard is not null)
			{
				position.Y += IsExclusiveSelection ? 320f : 180f;
			}

			card.currentAnimationTween?.Kill();
			card.currentAnimationTween = card.CreateTween();
			card.currentAnimationTween
				.SetParallel(true)
				.SetTrans(Tween.TransitionType.Cubic)
				.SetEase(Tween.EaseType.Out);
			card.currentAnimationTween.TweenProperty(card, "position", position, 0.2);
			card.currentAnimationTween.TweenProperty(card, "rotation", rotation, 0.2);
			card.currentAnimationTween.TweenProperty(card, "scale", scale, 0.2);
		}

		InspectionPanels?.ClearInspectionPanels();
		if (HoveredCard is null || inspectionRect is not { } rect) return;
		if (BattleInstance?.State.Get<GenericCard>(_cards.FirstOrDefault(entry => ReferenceEquals(entry.Value, HoveredCard)).Key) is not { } hoveredCard) return;
		if (BattleInstance.BattleView is not { } battleView || InspectionPanels is not { } manager) return;

		manager.ZIndex = HoverZIndex;
		manager.AddPanels(manager.GetPanelsData([
			InspectionPanelManager.PanelGroupings.AbilityType,
			InspectionPanelManager.PanelGroupings.SpAtks,
			InspectionPanelManager.PanelGroupings.StatusEffects,
		], hoveredCard, BattleInstance.Registry, BattleInstance.State), battleView, BattleInstance.Registry);
		manager.ArrangePanels(rect);
	}
}
