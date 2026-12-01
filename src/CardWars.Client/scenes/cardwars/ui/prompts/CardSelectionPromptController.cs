using System;
using System.Collections.Generic;

using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Data.Tags;
using Godot;

namespace CardWars.Client.scenes.cardwars.ui.prompts;

public partial class CardSelectionPromptController : Control, IOverlayController
{
	private readonly HashSet<EntityId> _selected = [];
	private readonly List<EntityId> _candidates = [];
	private readonly List<PanelContainer> _slots = [];

	private OverlayContext? _context;
	private BattleInstance? _battle;
	private int _required = 1;
	private bool _closed;

	public override void _Ready()
	{
		for (var index = 1; index <= 5; index++)
			_slots.Add(GetNode<PanelContainer>($"Center/Modal/VBox/Margin/Content/CardScroll/CardGrid/Card{index}"));

		GetNode<Button>("Center/Modal/VBox/Margin/Content/Header/CloseButton").Pressed += OnCancelPressed;
		GetNode<Button>("Center/Modal/VBox/Margin/Content/Footer/CancelButton").Pressed += OnCancelPressed;
		GetNode<Button>("Center/Modal/VBox/Margin/Content/Footer/ConfirmButton").Pressed += OnConfirmPressed;
	}

	public void Open(OverlayContext context)
	{
		_context = context;
		_battle = context.Instance as BattleInstance;
		_required = Math.Max(1, context.Payload.GetInt("count", 1));

		var candidates = context.Payload.GetList("candidates");
		if (candidates is not null)
		{
			foreach (var item in candidates.Items)
			{
				if (item is GuidTag guid) _candidates.Add(new EntityId(guid.Value));
			}
		}

		GetNode<Label>("Center/Modal/VBox/Margin/Content/Header/TitleBlock/Title").Text = context.Payload.GetString(
			"title",
			"SELECT CARDS");
		GetNode<Label>("Center/Modal/VBox/Margin/Content/Header/TitleBlock/Description").Text = context.Payload.GetString(
			"description",
			"Choose the cards required by the spell.");

		for (var index = 0; index < _slots.Count; index++)
		{
			var slot = _slots[index];
			if (index >= _candidates.Count)
			{
				slot.Visible = false;
				continue;
			}

			var cardId = _candidates[index];
			slot.Visible = true;
			slot.MouseFilter = MouseFilterEnum.Stop;
			slot.GetNode<Label>("Center/Label").Text = _battle?.State.Get<GenericCard>(cardId)?.Data.GetString("name", "CARD")
				?? "CARD";
			slot.GuiInput += @event => OnSlotInput(@event, cardId, slot);
		}

		UpdateSelection();
	}

	public void Close(Action onClosed)
	{
		_closed = true;
		_context = null;
		_battle = null;
		onClosed();
	}

	private void OnSlotInput(InputEvent @event, EntityId cardId, PanelContainer slot)
	{
		if (_closed) return;
		if (@event is not InputEventMouseButton button
			|| !button.Pressed
			|| button.ButtonIndex != MouseButton.Left) return;

		if (!_selected.Remove(cardId)) _selected.Add(cardId);
		slot.Modulate = _selected.Contains(cardId)
			? new Color(0.65f, 0.85f, 1f)
			: Colors.White;
		UpdateSelection();
	}

	private void OnConfirmPressed()
	{
		if (_closed || _selected.Count != _required) return;

		_context?.SendInput?.Invoke(new SelectCardsInput([.. _selected]));
		Finish();
	}

	private void OnCancelPressed()
	{
		if (_closed) return;

		_context?.SendInput?.Invoke(new CancelInput());
		Finish();
	}

	private void Finish()
	{
		if (_closed) return;
		_context?.Host.Close(_context.View);
	}

	private void UpdateSelection()
	{
		GetNode<Label>("Center/Modal/VBox/Margin/Content/Header/SelectedCount").Text = $"{_selected.Count} / {_required}";
		GetNode<Button>("Center/Modal/VBox/Margin/Content/Footer/ConfirmButton").Disabled = _selected.Count != _required;
	}
}
