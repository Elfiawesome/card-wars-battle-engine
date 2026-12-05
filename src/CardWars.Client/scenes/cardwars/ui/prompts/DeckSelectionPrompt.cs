using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scenes.cardwars.ui.card_display;
using CardWars.Client.scripts.core.ui;
using CardWars.Core.Data.Tags;
using CardWars.Vanilla.Shared;
using Godot;
using System;

namespace CardWars.Client.scenes.cardwars.ui.prompts;

public partial class DeckSelectionPrompt : Control, IOverlayController
{
	public void Open(OverlayContext context)
	{
		if (context.GetInstance<BattleInstance>() is not BattleInstance battle) return;
		if (context.Payload.GetList("deck") is not { Count: > 0 } deckList) return;


		foreach (var deck in deckList)
		{
			if (deck is ObjectRefTag deckRef && deckRef.Value is GenericCard card)
			{
				if (card.GetDisplayStyle(battle.BattleView?.DefaultCardDisplay) is not { } displayId) continue;
				var cardDisplay = context.Registry.UserInterface.Instantiate<CardDisplay>(displayId);
				if (cardDisplay is null) continue;

				AddChild(cardDisplay);
				cardDisplay.Scale = Vector2.One * 0.25f;
				cardDisplay.Position = new Vector2(
					-cardDisplay.Size.X / 2 + Size.X / 2,
					-cardDisplay.Size.Y / 2 + Size.Y / 2
				);
				context.Logger.Info($"{cardDisplay.Position}");
				// cardDisplay.FlipCard(true);

				context.Logger.Info($"Card instantiated: {cardDisplay}");
				context.Logger.Info(card.Data);
			}
		}
	}

	public void Close(Action onClosed)
	{
	}
}
