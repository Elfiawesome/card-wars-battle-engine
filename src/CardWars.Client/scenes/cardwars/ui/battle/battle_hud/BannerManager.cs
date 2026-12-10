using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.Client.scripts.core;
using CardWars.Client.scripts.core.ui;
using CardWars.Vanilla.Shared;
using Godot;
using System;

namespace CardWars.Client.scenes.cardwars.ui.battle.battle_hud;

public partial class BannerManager : Control, IOverlayController
{
	private int _lastTurnIndex = -1;
	public void Open(OverlayContext context) { }
	public void Close(Action onClosed) { }


	public void UpdateBanners(GameState state, ClientRegistry registry)
	{
		var battleState = state.Ext.GetOrCreate<CardWarsBattleState>();
		var currentTurnIndex = battleState.Turn.TurnIndex;
		if (currentTurnIndex != _lastTurnIndex)
		{
			var node = registry.UserInterface.Instantiate<Control>(SharedIds.UI.EndOfTurnBanner);

			var mainText = "";
			var subText = "";
			if (battleState.Turn.TurnIndex > 0 && battleState.Turn.TurnIndex < battleState.Turn.TurnOrder.Count)
			{
				var currentPlayer = battleState.Turn.TurnOrder[battleState.Turn.TurnIndex];
				if (state.Require<Player>(currentPlayer) is { } player)
				{
					mainText = player.Name + "'s Turn";
					subText = battleState.Turn.Phase.ToString().ToUpper();
				}
			}

			node?.Call("set_data", new Godot.Collections.Dictionary()
			{
				{"main", mainText},
				{"sub", subText},
			});

			AddChild(node);


			_lastTurnIndex = currentTurnIndex;
		}
	}
}
