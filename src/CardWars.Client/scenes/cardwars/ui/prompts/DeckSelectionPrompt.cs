using System;
using System.Collections.Generic;
using System.Linq;
using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scenes.cardwars.ui.card_display;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Data.Tags;
using Godot;

namespace CardWars.Client.scenes.cardwars.ui.prompts;

// TODO: THIS SHIT LOOKS HORRENDOUS!!!
public partial class DeckSelectionPrompt : Control, IOverlayController
{
	private const float CardScale = 0.2f;
	private const float CardGap = 32f;
	private const float CountGap = 8f;
	private const float CountHeight = 24f;

	private OverlayContext? _context;
	private BattleInstance? _battle;
	private bool _closeOnSelect = true;
	private bool _closed;
	private bool _animateNextArrange;

	public override void _Ready()
	{
		GetNode<Button>("CancelButton").Pressed += OnCancelPressed;
		Resized += ArrangeDecks;
	}

	public void Open(OverlayContext context)
	{
		_context = context;
		_battle = context.GetInstance<BattleInstance>();
		if (_battle is null) return;

		_closeOnSelect = context.Payload.GetBool("close_on_select", true);
		GetNode<Label>("Title").Text = context.Payload.GetString("title", "CHOOSE A DECK");
		_animateNextArrange = true;
		ArrangeDecks();
		_battle.StateSynced += OnStateSynced;
	}

	public void Close(Action onClosed)
	{
		if (_closed)
		{
			onClosed();
			return;
		}

		_closed = true;
		if (_battle is not null)
			_battle.StateSynced -= OnStateSynced;

		_context = null;
		_battle = null;
		onClosed();
	}

	private void OnStateSynced()
	{
		if (_closed || _closeOnSelect) return;
		ArrangeDecks();
	}

	public void ArrangeDecks()
	{
		if (_context is null || _battle is null) return;
		if (_context.Payload.GetList("decks") is not { Count: > 0 } deckList) return;

		var container = GetNode<Control>("Decks");
		foreach (var child in container.GetChildren())
		{
			container.RemoveChild(child);
			child.QueueFree();
		}

		var entries = new List<DeckEntry>();
		foreach (var item in deckList.Items)
		{
			if (item is not GuidTag id || _battle.State.Get<Deck>(new EntityId(id.Value)) is not { } deck)
				continue;

			var view = CreateDeckView(deck, _context);
			if (view is null) continue;

			container.AddChild(view);
			var count = new Label
			{
				Text = $"{deck.CardIds.Count} cards",
				HorizontalAlignment = HorizontalAlignment.Center,
				Size = new Vector2(view.Size.X, CountHeight)
			};
			container.AddChild(count);
			entries.Add(new DeckEntry(view, count, deck.Id));
		}

		if (entries.Count == 0) return;

		var area = container.Size;
		if (area.X <= 0f || area.Y <= 0f) area = Size;

		var totalWidth = entries.Sum(entry => entry.View.Size.X) + CardGap * (entries.Count - 1);
		var maxHeight = entries.Max(entry => entry.View.Size.Y + CountGap + CountHeight);
		var startX = Math.Max(0f, (area.X - totalWidth) / 2f);
		var startY = Math.Max(0f, (area.Y - maxHeight) / 2f);
		var x = startX;

		var animate = _animateNextArrange;
		_animateNextArrange = false;

		for (var index = 0; index < entries.Count; index++)
		{
			var entry = entries[index];
			var targetPosition = new Vector2(x, startY);
			entry.View.Position = targetPosition;
			entry.Count.Position = new Vector2(x, startY + entry.View.Size.Y + CountGap);
			x += entry.View.Size.X + CardGap;

			if (animate) AnimateEntry(entry, targetPosition, index * 0.05f);
		}
	}

	private void AnimateEntry(DeckEntry entry, Vector2 targetPosition, double delay)
	{
		entry.View.PivotOffset = entry.View.Size / 2f;
		entry.View.Position = targetPosition + new Vector2(0f, 60f);
		entry.View.Scale = Vector2.One * 0.9f;
		entry.View.Modulate = new Color(1f, 1f, 1f, 0f);
		entry.Count.Modulate = new Color(1f, 1f, 1f, 0f);

		var tween = entry.View.CreateTween()
			.SetParallel(true)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);
		tween.TweenProperty(entry.View, "position", targetPosition, 0.28).SetDelay(delay);
		tween.TweenProperty(entry.View, "scale", Vector2.One, 0.28).SetDelay(delay);
		tween.TweenProperty(entry.View, "modulate:a", 1f, 0.22).SetDelay(delay);
		tween.TweenProperty(entry.Count, "modulate:a", 1f, 0.22).SetDelay(delay);
	}

	private Control? CreateDeckView(Deck deck, OverlayContext context)
	{
		var card = deck.CardIds
			.Select(id => _battle?.State.Get<GenericCard>(id))
			.FirstOrDefault(card => card is not null);

		if (card is null)
			return CreateEmptyDeckView(deck.Id);

		var displayId = card.GetDisplayStyle(_battle?.BattleView?.DefaultCardDisplay);
		if (displayId is not { } style)
			return CreateEmptyDeckView(deck.Id);

		var display = context.Registry.UserInterface.Instantiate<CardDisplay>(style);
		if (display is null) return CreateEmptyDeckView(deck.Id);

		display.SetData(card.Data, context.Registry);
		display.FlipCard(true);
		display.Scale = Vector2.One * CardScale;
		display.MouseFilter = MouseFilterEnum.Ignore;

		var view = CreateClickableFrame(deck.Id, display.Size * CardScale);
		AddBackFallback(view, card, context);

		display.Position = Vector2.Zero;
		view.AddChild(display);
		return view;
	}

	private Control CreateEmptyDeckView(EntityId deckId)
	{
		var view = CreateClickableFrame(deckId, new Vector2(250f, 350f));
		view.AddChild(new ColorRect
		{
			Color = new Color(0.03f, 0.04f, 0.07f),
			Size = view.Size
		});
		view.AddChild(new Label
		{
			Text = "EMPTY",
			Position = new Vector2(0f, view.Size.Y / 2f - 12f),
			Size = new Vector2(view.Size.X, 24f),
			HorizontalAlignment = HorizontalAlignment.Center
		});
		return view;
	}

	private Control CreateClickableFrame(EntityId deckId, Vector2 size)
	{
		var view = new Control
		{
			CustomMinimumSize = size,
			Size = size,
			ClipContents = true,
			MouseFilter = MouseFilterEnum.Stop,
			MouseDefaultCursorShape = CursorShape.PointingHand
		};
		view.GuiInput += @event => OnDeckGuiInput(@event, deckId);
		return view;
	}

	private void AddBackFallback(Control view, GenericCard card, OverlayContext context)
	{
		var texture = context.Registry.Resources.Instantiate<Texture2D>(card.BackTexture);
		if (texture is null) return;

		var back = new TextureRect
		{
			Texture = texture,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			MouseFilter = MouseFilterEnum.Ignore
		};
		back.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		view.AddChild(back);
	}

	private void OnDeckGuiInput(InputEvent @event, EntityId deckId)
	{
		if (_closed) return;
		if (@event is not InputEventMouseButton button
			|| !button.Pressed
			|| button.ButtonIndex != MouseButton.Left) return;

		_context?.SendInput?.Invoke(new SelectDeckInput(deckId));
		if (_closeOnSelect)
			_context?.Host.Close(_context.View);
	}

	private void OnCancelPressed()
	{
		if (_closed) return;

		_context?.SendInput?.Invoke(new CancelInput());
		_context?.Host.Close(_context.View);
	}

	private sealed record DeckEntry(Control View, Label Count, EntityId DeckId);
}
