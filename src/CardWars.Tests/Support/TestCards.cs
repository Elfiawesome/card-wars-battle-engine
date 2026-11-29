using CardWars.Vanilla.Shared;
using CardWars.BattleEngine.registry;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.Tests.Support;

internal static class TestCards
{
	public static readonly ResourceId CobCannon = CardWarsIds.Vanilla("cards/units/plantvszombies/cob_cannon");
	public static readonly ResourceId ApocalypseTank = CardWarsIds.Vanilla("cards/units/redalert3/apocalypse_tank");
	public static readonly ResourceId AssaultDestroyer = CardWarsIds.Vanilla("cards/units/redalert3/assault_destroyer");
	public static readonly ResourceId Fastpass = CardWarsIds.Vanilla("cards/units/southpark/fastpass");
	public static readonly ResourceId Auditor = CardWarsIds.Vanilla("cards/units/madnesscombat/auditor");
	public static readonly ResourceId CaptainHero = CardWarsIds.Vanilla("cards/heroes/captain");
	public static readonly ResourceId BandageSpell = CardWarsIds.Vanilla("cards/spells/bandage");
	public static readonly ResourceId MultiStageSpell = CardWarsIds.Vanilla("cards/spells/multi_stage_test");

	public static void RegisterStarterDeck(
		BattleEngineRegistry registry,
		Action<ResourceId, CompoundTag>? configure = null)
	{
		Register(registry, CobCannon, Unit("Cob Cannon", hp: 6, atk: 4, pt: 2, charge: 1), configure);
		Register(registry, ApocalypseTank, Unit("Apocalypse Tank", hp: 10, atk: 5, pt: 3, charge: 2), configure);
		Register(registry, AssaultDestroyer, Unit("Assault Destroyer", hp: 4, atk: 3, pt: 1, charge: 1), configure);
		Register(registry, Fastpass, Unit("Fastpass", hp: 6, atk: 4, pt: 2, charge: 1), configure);
		Register(registry, Auditor, Unit("Auditor", hp: 6, atk: 4, pt: 2, charge: 1), configure);
		Register(registry, CaptainHero, Hero("Captain", hrt: 10), configure);
		Register(registry, BandageSpell, Spell("Bandage", pt: 1, heal: 20), configure);
		Register(registry, MultiStageSpell, MultiStageSpellDefinition(), configure);
	}

	public static void Register(
		BattleEngineRegistry registry,
		ResourceId id,
		CompoundTag definition,
		Action<ResourceId, CompoundTag>? configure = null)
	{
		configure?.Invoke(id, definition);
		TestSupport.Definitions(registry).CardDefinitions.Register(id, definition);
	}

	public static CompoundTag Spell(string name, int pt, int heal)
		=> new CompoundTag()
			.Set("name", name)
			.Set("pt", pt)
			.Set("heal", heal)
			.Set("card_type", "spell")
			.Set("target_filter", TestBootstrap.DataTags.ToTag(TestTargetFilters.CreateFriendlyUnitSpellTargetFilter()))
			.Set("intrinsic_behaviours", new ListTag().Add(
				new CompoundTag().Set("resource", "cardwars:heal_unit_spell_behaviour")));

	public static CompoundTag MultiStageSpellDefinition()
		=> new CompoundTag()
			.Set("name", "Multi-Stage Test")
			.Set("pt", 0)
			.Set("card_type", "spell")
			.Set("intrinsic_behaviours", new ListTag().Add(
				new CompoundTag().Set("resource", "cardwars:multi_stage_unit_spell_behaviour")));

	public static CompoundTag Hero(string name, int hrt)
		=> new CompoundTag()
			.Set("name", name)
			.Set("hrt", hrt)
			.Set("card_type", "hero");

	public static CompoundTag Unit(string name, int hp, int atk, int pt, int charge)
		=> new CompoundTag()
			.Set("name", name)
			.Set("hp", hp)
			.Set("atk", atk)
			.Set("pt", pt)
			.Set("charge", charge)
			.Set("card_type", "unit")
			.Set("target_filter", TestBootstrap.DataTags.ToTag(TestTargetFilters.CreateUnitTargetFilter()))
			.Set("intrinsic_behaviours", new ListTag().Add(
				new CompoundTag().Set("resource", "cardwars:summon_unit_card_to_unit_slot_behaviour")));
}
