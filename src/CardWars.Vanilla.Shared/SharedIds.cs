using CardWars.Core.Registry;

namespace CardWars.Vanilla.Shared;

public static class CardWarsIds
{
	public const string DefaultNamespace = "cardwars";

	public static ResourceId Vanilla(string path) => new(DefaultNamespace, path);
}

public static class SharedIds
{
	// Instances
	public static class Instances
	{
		public static readonly ResourceId World = CardWarsIds.Vanilla("world");
		public static readonly ResourceId Battle = CardWarsIds.Vanilla("battle");
	}

	// UI
	public static class UI
	{
		// Built in UIs
		public static readonly ResourceId StandardCardDisplay = CardWarsIds.Vanilla("standard_card_display");
		public static readonly ResourceId StandardCardInspectionPanel = CardWarsIds.Vanilla("standard_card_inspection_panel");
		public static readonly ResourceId LineArrow = CardWarsIds.Vanilla("line_arrow");
		public static readonly ResourceId TargetHighlight = CardWarsIds.Vanilla("target_highlight");

		// Banner UIs
		public static readonly ResourceId BattleGameOver = CardWarsIds.Vanilla("battle_game_over");
		public static readonly ResourceId EndOfTurnBanner = CardWarsIds.Vanilla("end_of_turn_banner");

		// Overlay Managers
		public static readonly ResourceId BattleHandManager = CardWarsIds.Vanilla("battle_hand_manager");
		public static readonly ResourceId BattleInspectionPanelManager = CardWarsIds.Vanilla("battle_inspection_panel_manager");
		public static readonly ResourceId BannerManager = CardWarsIds.Vanilla("banner_manager");
		public static readonly ResourceId BattleMouseControl = CardWarsIds.Vanilla("battle_mouse_control");
	}

	// Battle Entity Objects
	public static class Entities
	{
		public static readonly ResourceId Battlefield = CardWarsIds.Vanilla("battle/entity/battlefield");
		public static readonly ResourceId UnitSlot = CardWarsIds.Vanilla("battle/entity/unit_slot");
		public static readonly ResourceId Card = CardWarsIds.Vanilla("battle/entity/card");
		public static readonly ResourceId StatusEffect = CardWarsIds.Vanilla("battle/entity/status_effect");
		public static readonly ResourceId Player = CardWarsIds.Vanilla("battle/entity/player");
		public static readonly ResourceId Deck = CardWarsIds.Vanilla("battle/entity/deck");
	}

	public static class PlayerData
	{
		public static readonly ResourceId Profile = CardWarsIds.Vanilla("player_data/profile");
	}

	public static class DeckTypes
	{
		public static readonly ResourceId Unit = CardWarsIds.Vanilla("deck_types/unit");
		public static readonly ResourceId Spell = CardWarsIds.Vanilla("deck_types/spell");
	}

	public static class Prompts
	{
		public static readonly ResourceId EntityTarget = CardWarsIds.Vanilla("prompts/entity_target");
		public static readonly ResourceId SelectHandCards = CardWarsIds.Vanilla("prompts/select_hand_cards");
		public static readonly ResourceId SelectOption = CardWarsIds.Vanilla("prompts/select_option");
		public static readonly ResourceId DeckSelection = CardWarsIds.Vanilla("prompts/deck_selection");
	}

	public static class Animations
	{
		public static readonly ResourceId PlayerIntroduction = CardWarsIds.Vanilla("battle/animation/player_introduction_animation");
		public static readonly ResourceId PlayCard = CardWarsIds.Vanilla("battle/animation/play_card_animation");
		public static readonly ResourceId Attack = CardWarsIds.Vanilla("battle/animation/attack_animation");
		public static readonly ResourceId TakeDamage = CardWarsIds.Vanilla("battle/animation/take_damage_animation");
		public static readonly ResourceId Death = CardWarsIds.Vanilla("battle/animation/death_animation");

		public static class Args
		{
			public const string Attacker = "attacker";
			public const string Target = "target";
			public const string CardId = "card_id";
			public const string SlotId = "slot_id";
			public const string Units = "units";
		}
	}
}
