using CardWars.BattleEngine;
using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Cws;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.BattleEngine.registry;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using CardWars.Tests.Support;
using CardWars.Vanilla.Shared;
using Xunit;

namespace CardWars.Tests.Vanilla;

public sealed class BatchBAbilityTests
{
	[Fact]
	public void Fastpass_AppliesBurnToItsAttackTarget()
	{
		var registry = TestSupport.CreateRegistry();
		RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/burn"), "status_effects/burn.json");
		var behaviour = CompileBehaviour(registry, "behaviours/units/southpark/fastpass.cws");

		var state = new GameState();
		var attacker = CreateUnit(state, EntityId.New());
		var target = CreateUnit(state, EntityId.New());
		var context = TestSupport.CreateBehaviourContext(registry, state, attacker.Id);

		behaviour.Start(new UnitHitEvent
		{
			AttackerId = attacker.Id,
			TargetId = target.Id
		}, context);
		context.CommitStagedBlocks();

		var status = Assert.Single(state.OfType<StatusEffect>());
		Assert.Equal(target.Id, status.OwnerCardId);
		Assert.Equal(CardWarsIds.Vanilla("status_effects/burn").ToString(), status.Data.GetString("definition_id"));
		Assert.Equal(attacker.Id.Value, status.Data.GetGuid("source_card_id"));
		Assert.Equal(6, status.Data.GetInt("amount"));
		Assert.Equal(2, status.Data.GetInt("turns"));

		behaviour.Start(new UnitHitEvent
		{
			AttackerId = attacker.Id,
			TargetId = target.Id
		}, context);
		context.CommitStagedBlocks();
		Assert.Single(state.OfType<StatusEffect>());

		var secondTarget = CreateUnit(state, EntityId.New());
		behaviour.Start(new UnitHitEvent
		{
			AttackerId = attacker.Id,
			TargetId = secondTarget.Id
		}, context);
		context.CommitStagedBlocks();
		Assert.Equal(2, state.OfType<StatusEffect>().Count());
	}

	[Fact]
	public void KernelPult_AppliesStunAndTicksItsCooldown()
	{
		var registry = TestSupport.CreateRegistry();
		RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/stun"), "status_effects/stun.json");
		var behaviour = CompileBehaviour(registry, "behaviours/units/plantvszombies/kernel_pult.cws");

		var state = new GameState();
		var attacker = CreateUnit(state, EntityId.New());
		attacker.OwnerPlayerId = null;
		var target = CreateUnit(state, EntityId.New());
		attacker.Data.Set("abilities", new ListTag().Add(
			new CompoundTag()
				.Set("behaviour", new CompoundTag().Set("resource", "cardwars:behaviours/units/plantvszombies/kernel_pult"))
				.Set("cooldown", 0)
				.Set("cooldown_max", 1)));
		var context = TestSupport.CreateBehaviourContext(registry, state, attacker.Id);
		var tick = new EndOfTurnTickEventHandler();
		var transaction = new Transaction(registry, state);
		var ability = Ability(attacker);

		behaviour.Start(new UnitAttackEvent
		{
			AttackerId = attacker.Id,
			TargetId = target.Id
		}, context);
		context.CommitStagedBlocks();

		Assert.Empty(state.OfType<StatusEffect>());
		Assert.Equal(0, ability.GetInt("cooldown"));

		tick.Handle(transaction, new EndOfTurnTickEvent { TurnState = new TurnState() });
		Assert.Equal(1, ability.GetInt("cooldown"));

		behaviour.Start(new UnitAttackEvent
		{
			AttackerId = attacker.Id,
			TargetId = target.Id
		}, context);
		context.CommitStagedBlocks();

		var status = Assert.Single(state.OfType<StatusEffect>());
		Assert.Equal(target.Id, status.OwnerCardId);
		Assert.Equal(-1, ability.GetInt("cooldown"));

		tick.Handle(transaction, new EndOfTurnTickEvent { TurnState = new TurnState() });
		Assert.Equal(0, ability.GetInt("cooldown"));
	}

	private static ScriptBehaviour CompileBehaviour(BattleEngineRegistry registry, string relativePath)
	{
		var definition = CwsCompiler.CompileBehaviour(ReadContent(relativePath), "cardwars", relativePath);
		return new ScriptBehaviour(definition, registry.DataDriven);
	}

	private static CompoundTag Ability(GenericCard card)
		=> card.Data.GetList("abilities")?.Items.OfType<CompoundTag>().Single()
			?? throw new InvalidOperationException("Card has no ability");

	private static GenericCard CreateUnit(GameState state, EntityId playerId)
	{
		var card = new GenericCard(EntityId.New())
		{
			Data = new CompoundTag()
				.Set("card_type", "unit")
				.Set("hp", 10)
				.Set("hp_max", 10)
				.Set("atk", 5)
				.Set("atk_max", 5)
		};
		card.OwnerPlayerId = playerId;
		card.OwnerUnitSlotId = EntityId.New();
		state.Add(card);
		return card;
	}

	private static void RegisterStatusDefinition(
		BattleEngineRegistry registry,
		ResourceId id,
		string relativePath)
	{
		var definition = TestBootstrap.DataTags.Deserialize<CompoundTag>(ReadContent(relativePath))
			?? throw new InvalidOperationException($"Could not parse status definition [{relativePath}]");
		TestSupport.Definitions(registry).StatusEffectDefinitions.Register(id, definition);
	}

	private static string ReadContent(string relativePath)
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "CardWars.sln")))
			directory = directory.Parent;

		if (directory is null)
			throw new InvalidOperationException("Could not find the repository root");

		return File.ReadAllText(Path.Combine(
			directory.FullName,
			"gamedata",
			"mods",
			"cardwars",
			"content",
			"battle",
			"cardwars",
			relativePath));
	}
}