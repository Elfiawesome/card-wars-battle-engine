using System.Collections.Generic;
using CardWars.Client.scripts.cardwars.animation;
using CardWars.Client.scripts.cardwars.entity_view;
using CardWars.Client.scripts.cardwars.layout;
using CardWars.Client.scripts.cardwars.packet;
using CardWars.Client.scripts.cardwars.registry;
using CardWars.Client.scripts.core;
using CardWars.Client.scripts.core.ui;
using CardWars.ModLoader;
using CardWars.Vanilla.Shared;

namespace CardWars.Client.scripts.cardwars;

public class VanillaMod : IClientMod
{
	public string ModName => "Card Wars Vanilla Client";
	public string Version => "0.0.0";

	public BattleViewRegistry BattleViewRegistry { get; } = new();

	public void OnLoad(ClientRegistry registry, IReadOnlyList<ModContentResult> modContents)
	{
		registry.PacketHandlers.Register(new S2C_PlayerJoinedRequestPacketHandler());
		registry.PacketHandlers.Register(new S2C_ConnectionConfirmedPacketHandler());
		registry.PacketHandlers.Register(new S2C_EnterInstancePacketHandler());
		registry.PacketHandlers.Register(new S2C_EnterInstanceRejectedPacketHandler());
		registry.PacketHandlers.Register(new S2C_LeaveInstancePacketHandler());

		// Instances
		registry.Instances.Register(SharedIds.Instances.World, "res://scenes/cardwars/instance/world/world_instance.tscn");
		registry.Instances.Register(SharedIds.Instances.Battle, "res://scenes/cardwars/instance/battle/battle_instance.tscn");

		// UI
		// TODO: By right this shouldve been auto registered, not hard coded 
		registry.UserInterface.Register(SharedIds.UI.StandardCardDisplay, "res://scenes/cardwars/ui/card_display/standard/standard_card_display.tscn");
		registry.UserInterface.Register(SharedIds.UI.StandardCardInspectionPanel, "res://scenes/cardwars/ui/card_inspection_panel/standard/standard_card_inspection_panel.tscn");

		registry.UserInterface.Register(SharedIds.UI.LineArrow, "res://scenes/cardwars/ui/battle/annotation/line_arrow.tscn");
		registry.UserInterface.Register(SharedIds.UI.TargetHighlight, "res://scenes/cardwars/ui/battle/annotation/target_highlight.tscn");
		registry.UserInterface.Register(SharedIds.UI.BattleHandManager, "res://scenes/cardwars/ui/battle/battle_hud/hand_manager.tscn");
		registry.UserInterface.Register(SharedIds.UI.BattleInspectionPanelManager, "res://scenes/cardwars/ui/battle/battle_hud/inspection_panel_manager.tscn");
		registry.UserInterface.Register(SharedIds.UI.BattleMouseControl, "res://scenes/cardwars/ui/battle/battle_hud/mouse_control.tscn");
		registry.UserInterface.Register(SharedIds.UI.BannerManager, "res://scenes/cardwars/ui/battle/battle_hud/banner_manager.tscn");
		
		registry.UserInterface.Register(SharedIds.UI.BattleGameOver, "res://scenes/cardwars/ui/battle/battle_game_over.tscn");
		registry.UserInterface.Register(SharedIds.UI.EndOfTurnBanner, "res://scenes/cardwars/ui/battle/end_of_turn_banner.tscn");
		registry.UserInterface.Register(SharedIds.Prompts.EntityTarget, "res://scenes/cardwars/ui/prompts/entity_target_prompt.tscn");
		registry.UserInterface.Register(SharedIds.Prompts.SelectHandCards, "res://scenes/cardwars/ui/prompts/card_selection_prompt.tscn");
		registry.UserInterface.Register(SharedIds.Prompts.SelectOption, "res://scenes/cardwars/ui/prompts/option_prompt.tscn");
		registry.UserInterface.Register(SharedIds.Prompts.DeckSelection, "res://scenes/cardwars/ui/prompts/deck_selection_prompt.tscn");

		registry.PromptOverlays.Register(SharedIds.Prompts.EntityTarget, OverlayKind.Hud);
		registry.PromptOverlays.Register(SharedIds.Prompts.SelectHandCards, OverlayKind.Modal);
		registry.PromptOverlays.Register(SharedIds.Prompts.SelectOption, OverlayKind.Modal);
		registry.PromptOverlays.Register(SharedIds.Prompts.DeckSelection, OverlayKind.Modal);

		// Lowk dunno how else to do this...
		registry.KeywordsMap.Register(CardWarsIds.Vanilla("keyword/atk"), new KeywordDefinition(
			"[panel modulate=#f87171][margin=2] ATK [img height=1em]res://assets/cardwars/texture/icon/stat/atk.svg[/img] [/margin][/panel]",
			"#f87171"));
		registry.KeywordsMap.Register(CardWarsIds.Vanilla("keyword/hp"), new KeywordDefinition(
			"[panel modulate=#4ade80][margin=2] HP [img height=1em]res://assets/cardwars/texture/icon/stat/hp.svg[/img] [/margin][/panel]",
			"#4ade80"));
		registry.KeywordsMap.Register(CardWarsIds.Vanilla("keyword/pt"), new KeywordDefinition(
			"[panel modulate=#8b5cf6][margin=2] Pt [img height=1em]res://assets/cardwars/texture/icon/stat/pt.svg[/img] [/margin][/panel]",
			"#8b5cf6"));
		registry.KeywordsMap.Register(CardWarsIds.Vanilla("keyword/hrt"), new KeywordDefinition(
			"[panel modulate=#059669][margin=2] HRT [img height=1em]res://assets/cardwars/texture/icon/stat/hrt.svg[/img] [/margin][/panel]",
			"#059669"));
		registry.KeywordsMap.Register(CardWarsIds.Vanilla("keyword/heal"), new KeywordDefinition(
			"[panel modulate=#4ade80][margin=2] HEAL [/margin][/panel]",
			"#4ade80"));
		registry.KeywordsMap.Register(CardWarsIds.Vanilla("keyword/cooldown"), new KeywordDefinition(
			"[panel modulate=#facc15][margin=2][color=#000000] CD {amount} [/color][/margin][/panel]",
			"#facc15"));

		// Set display
		BattleViewRegistry.DefaultCardDisplay = SharedIds.UI.StandardCardDisplay;
		BattleViewRegistry.DefaultCardInspectionPanel = SharedIds.UI.StandardCardInspectionPanel;

		// --- Battle ---
		// Entities
		BattleViewRegistry.EntityScene.Register(SharedIds.Entities.Battlefield, "res://scenes/cardwars/instance/battle/entities/battlefield_node.tscn");
		BattleViewRegistry.EntityScene.Register(SharedIds.Entities.UnitSlot, "res://scenes/cardwars/instance/battle/entities/unit_slot_node.tscn");
		BattleViewRegistry.EntityScene.Register(SharedIds.Entities.Card, "res://scenes/cardwars/instance/battle/entities/card_3d.tscn");
		BattleViewRegistry.EntityScene.Register(SharedIds.Entities.StatusEffect, "res://scenes/cardwars/instance/battle/entities/status_effect_node_3d.tscn");

		// Entity View Handlers: How the node structure/heritance is like
		BattleViewRegistry.EntityViewHandlers.Register(new BattlefieldViewHandler());
		BattleViewRegistry.EntityViewHandlers.Register(new UnitSlotViewHandler());
		BattleViewRegistry.EntityViewHandlers.Register(new CardViewHandler());
		BattleViewRegistry.EntityViewHandlers.Register(new StatusEffectViewHandler());

		// Layout Handler: Sets default positions, no animation
		BattleViewRegistry.DefaultLayoutId = CardWarsIds.Vanilla("default");
		BattleViewRegistry.LayoutHandler.Register(CardWarsIds.Vanilla("default"), new DefaultLayout());
		BattleViewRegistry.LayoutHandler.Register(CardWarsIds.Vanilla("line"), new LineLayout());

		// Battle Animation
		BattleViewRegistry.Animations.Register<PlayerIntroductionAnimation>(SharedIds.Animations.PlayerIntroduction);
		BattleViewRegistry.Animations.Register<PlayCardAnimation>(SharedIds.Animations.PlayCard);
		BattleViewRegistry.Animations.Register<AttackAnimation>(SharedIds.Animations.Attack);
		BattleViewRegistry.Animations.Register<TakeDamageAnimation>(SharedIds.Animations.TakeDamage);
		BattleViewRegistry.Animations.Register<DeathAnimation>(SharedIds.Animations.Death);

		// See later if i want to use it
		registry.RegisterExtension(BattleViewRegistry);
	}
}
