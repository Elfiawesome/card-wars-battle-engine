using System;
using System.Collections.Generic;

using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Data.Tags;
using Godot;

namespace CardWars.Client.scenes.cardwars.ui.prompts;

public partial class EntityTargetPromptController : Control, IOverlayController
{
	private readonly HashSet<EntityId> _selected = [];
	private readonly HashSet<EntityId> _candidates = [];

	private OverlayContext? _context;
	private BattleInstance? _battle;
	private int _required = 1;
	private bool _closed;
	private bool _submitted;

	public override void _Ready()
	{
		GetNode<Button>("BottomBar/CancelButton").Pressed += OnCancelPressed;
	}

	public void Open(OverlayContext context)
	{
		_context = context;
		_battle = context.Instance as BattleInstance;
		if (_battle is null)
		{
			context.Host.Close(context.View);
			return;
		}

		var cardId = new EntityId(context.Payload.GetGuid("card_id"));
		if (cardId.IsNone || _battle.HandManager is not { } hand)
		{
			context.Host.Close(context.View);
			return;
		}

		_required = Math.Max(1, context.Payload.GetInt("count", 1));
		var stage = context.Payload.GetInt("stage", 0);
		var candidates = context.Payload.GetList("candidates");
		if (candidates is not null)
		{
			foreach (var item in candidates.Items)
			{
				if (item is GuidTag guid) _candidates.Add(new EntityId(guid.Value));
			}
		}

		GetNode<Label>("TopBar/HBox/Margin/Content/TitleRow/Title").Text = context.Payload.GetString(
			"title",
			stage == 0 ? "SELECT ALLIED UNITS" : "SELECT ENEMY UNIT");
		GetNode<Label>("TopBar/HBox/Margin/Content/Description").Text = context.Payload.GetString(
			"description",
			stage == 0 ? "Choose allied units on the battlefield." : "Choose an enemy unit on the battlefield.");
		UpdateCount();

		if (!hand.SelectCard(cardId, _candidates, exclusive: true))
		{
			context.Host.Close(context.View);
			return;
		}

		_battle.OnHovered3DTargetClicked += OnTargetClicked;
	}

	public void Close(Action onClosed)
	{
		if (_closed) { onClosed(); return; }
		_closed = true;

		if (_battle is not null)
		{
			_battle.OnHovered3DTargetClicked -= OnTargetClicked;
			if (!_submitted) _battle.HandManager?.ClearSelection();
		}

		_context = null;
		_battle = null;
		onClosed();
	}

	private void OnTargetClicked(EntityNode3D? node)
	{
		if (_closed || node is null) return;
		if (!_candidates.Contains(node.EntityId)) return;

		if (!_selected.Remove(node.EntityId))
			_selected.Add(node.EntityId);

		UpdateCount();

		if (_selected.Count >= _required)
			Submit();
	}

	private void Submit()
	{
		if (_closed) return;

		_submitted = true;
		_context?.SendInput?.Invoke(new SelectEntityTargetInput([.. _selected]));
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

	private void UpdateCount()
		=> GetNode<Label>("TopBar/HBox/Margin/Content/TitleRow/Count").Text = $"{_selected.Count} / {_required}";
}
