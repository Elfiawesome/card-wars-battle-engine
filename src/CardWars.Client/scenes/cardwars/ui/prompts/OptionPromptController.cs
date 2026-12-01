using System;
using System.Collections.Generic;
using System.Linq;

using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Data.Tags;
using Godot;

namespace CardWars.Client.scenes.cardwars.ui.prompts;

public partial class OptionPromptController : Control, IOverlayController
{
	private readonly List<Button> _buttons = [];
	private OverlayContext? _context;
	private bool _closed;

	public override void _Ready()
	{
		var container = GetNode<VBoxContainer>("Center/Modal/VBox/Margin/Content/Options");
		_buttons.AddRange(container.GetChildren().OfType<Button>());
		GetNode<Button>("Center/Modal/VBox/Margin/Content/Footer/CancelButton").Pressed += OnCancelPressed;
	}

	public void Open(OverlayContext context)
	{
		_context = context;

		GetNode<Label>("Center/Modal/VBox/Margin/Content/Title").Text = context.Payload.GetString(
			"title",
			"CHOOSE AN OPTION");
		GetNode<Label>("Center/Modal/VBox/Margin/Content/Description").Text = context.Payload.GetString(
			"description",
			"Select one option to continue.");

		var options = context.Payload.GetList("options");
		for (var index = 0; index < _buttons.Count; index++)
		{
			var optionIndex = index;
			var button = _buttons[index];
			var label = options?.Get<StringTag>(index)?.Value;
			button.Visible = options is null || index < options.Count;
			if (label is not null) button.Text = label;
			button.Pressed += () => Submit(optionIndex);
		}
	}

	public void Close(Action onClosed)
	{
		_closed = true;
		_context = null;
		onClosed();
	}

	private void Submit(int index)
	{
		if (_closed) return;

		_context?.SendInput?.Invoke(new SelectOptionInput(index));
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
}
