using System;
using CardWars.Client.scripts.core.ui;
using Godot;

namespace CardWars.Client.scenes.cardwars.ui.battle;

public partial class BattleGameOverOverlay : Control, IOverlayController
{
	[Export] public Label? ResultLabel;

	public void Open(OverlayContext context)
		=> SetText(context.Payload.GetString("text", "Game Over"));

	public void Close(Action onClosed)
		=> onClosed();

	public void SetText(string text)
	{
		if (ResultLabel is not null) ResultLabel.Text = text;
	}
}
