using CardWars.BattleEngine;
using CardWars.BattleEngine.Behaviour;
using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.registry;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Cws;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using CardWars.Tests.Support;
using CardWars.Vanilla.Shared;
using Xunit;

namespace CardWars.Tests.Vanilla;

public sealed class BatchAAbilityTests
{
	[Fact]
	public void WallNut_ReceivesDefWhenPlayedThroughTheBattleEngine()
	{
		var registrySetup = false;
		var battle = BattleTestHarness.Create(
			configureCards: (id, definition) =>
			{
				if (id != TestCards.CobCannon) return;
				definition.Set("abilities", new ListTag().Add(
					new CompoundTag().Set("behaviour", new CompoundTag().Set(
						"resource",
						"cardwars:behaviours/units/plantvszombies/wallnut"))));
			},
			configureRegistry: registry =>
			{
				RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/def"), "status_effects/def.json");
				RegisterBehaviour(
					registry,
					CardWarsIds.Vanilla("behaviours/units/plantvszombies/wallnut"),
					"behaviours/units/plantvszombies/wallnut.cws");
				registrySetup = true;
			});

		Assert.True(registrySetup);
		var card = battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(0, 0));

		var status = Assert.Single(battle.State.OfType<StatusEffect>());
		Assert.Equal(card.Id, status.OwnerCardId);
		Assert.Equal(CardWarsIds.Vanilla("status_effects/def").ToString(), status.Data.GetString("definition_id"));
		Assert.Equal(10, status.Data.GetInt("amount"));
		Assert.Contains(status.Id, card.StatusEffectIds);
	}

	[Fact]
	public void Auditor_BuffsSelfWhenAllyDies()
	{
		var registry = TestSupport.CreateRegistry();
		var behaviour = RegisterBehaviour(
			registry,
			"cardwars:behaviours/units/madnesscombat/auditor",
			"behaviours/units/madnesscombat/auditor.cws");

		var state = new GameState();
		var playerId = EntityId.New();
		var auditor = CreateUnit(state, hp: 10, atk: 5, playerId: playerId);
		var context = TestSupport.CreateBehaviourContext(registry, state, auditor.Id);

		var result = behaviour.Start(new UnitDiedEvent
		{
			CardId = EntityId.New(),
			PlayerId = playerId
		}, context);
		context.CommitStagedBlocks();

		Assert.Equal(BehaviourResult.Complete, result);
		Assert.Equal(13, auditor.Atk);
		Assert.Equal(13, auditor.AtkMax);
		Assert.Equal(22, auditor.Hp);
		Assert.Equal(22, auditor.HpMax);
	}

	[Fact]
	public void Auditor_IgnoresOwnDeathAndEnemyDeaths()
	{
		var registry = TestSupport.CreateRegistry();
		var behaviour = RegisterBehaviour(
			registry,
			"cardwars:behaviours/units/madnesscombat/auditor",
			"behaviours/units/madnesscombat/auditor.cws");

		var state = new GameState();
		var playerId = EntityId.New();
		var auditor = CreateUnit(state, hp: 10, atk: 5, playerId: playerId);
		var context = TestSupport.CreateBehaviourContext(registry, state, auditor.Id);

		behaviour.Start(new UnitDiedEvent
		{
			CardId = auditor.Id,
			PlayerId = playerId
		}, context);
		context.CommitStagedBlocks();

		behaviour.Start(new UnitDiedEvent
		{
			CardId = EntityId.New(),
			PlayerId = EntityId.New()
		}, context);
		context.CommitStagedBlocks();

		Assert.Equal(5, auditor.Atk);
		Assert.Equal(10, auditor.Hp);
	}

	[Fact]
	public void DoubledMint_DoublesStatsAtRoundEnd()
	{
		var registry = TestSupport.CreateRegistry();
		var behaviour = RegisterBehaviour(
			registry,
			"cardwars:behaviours/units/plantvszombies/doubled_mint",
			"behaviours/units/plantvszombies/doubled_mint.cws");

		var state = new GameState();
		var card = CreateUnit(state, hp: 2, atk: 1, playerId: EntityId.New());
		var context = TestSupport.CreateBehaviourContext(registry, state, card.Id);

		behaviour.Start(new RoundEndedEvent { TurnState = new TurnState() }, context);
		context.CommitStagedBlocks();

		Assert.Equal(2, card.Atk);
		Assert.Equal(2, card.AtkMax);
		Assert.Equal(4, card.Hp);
		Assert.Equal(4, card.HpMax);
	}

	[Fact]
	public void Burn_AppliesStatusAndExpiresAfterItsTurns()
	{
		var registry = TestSupport.CreateRegistry();
		RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/burn"), "status_effects/burn.json");
		RegisterBehaviour(
			registry,
			CardWarsIds.Vanilla("behaviours/status_effects/burn"),
			"behaviours/status_effects/burn.cws");

		var state = new GameState();
		var card = CreateUnit(state, hp: 20, atk: 0, playerId: EntityId.New());
		var status = AttachStatus(
			registry,
			state,
			card.Id,
			CardWarsIds.Vanilla("status_effects/burn"),
			new CompoundTag().Set("amount", 6).Set("turns", 2));

		Assert.Equal(6, status.Data.GetInt("amount"));
		Assert.Equal(2, status.Data.GetInt("turns"));
		Assert.Contains(status.Id, card.StatusEffectIds);

		var burn = new ScriptBehaviour(
			CwsCompiler.CompileBehaviour(ReadContent("behaviours/status_effects/burn.cws"), "cardwars"),
			registry.DataDriven);
		var context = TestSupport.CreateBehaviourContext(registry, state, status.Id);

		var tick = new EndOfTurnTickEventHandler();
		var transaction = new Transaction(registry, state);

		burn.Start(new EndOfTurnTickEvent { TurnState = new TurnState() }, context);
		context.CommitStagedBlocks();
		tick.Handle(transaction, new EndOfTurnTickEvent { TurnState = new TurnState() });
		Assert.Equal(1, status.Data.GetInt("turns"));
		Assert.NotNull(state.Get<StatusEffect>(status.Id));

		burn.Start(new EndOfTurnTickEvent { TurnState = new TurnState() }, context);
		context.CommitStagedBlocks();
		tick.Handle(transaction, new EndOfTurnTickEvent { TurnState = new TurnState() });
		Assert.Null(state.Get<StatusEffect>(status.Id));
		Assert.Empty(card.StatusEffectIds);
	}
	[Fact]
	public void Taunt_StatusRedirectsEnemyAttacksToItsOwner()
	{
		var registry = TestSupport.CreateRegistry();
		RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/taunt"), "status_effects/taunt.json");
		RegisterBehaviour(
			registry,
			CardWarsIds.Vanilla("behaviours/status_effects/taunt"),
			"behaviours/status_effects/taunt.cws");

		var state = new GameState();
		var ownerPlayerId = EntityId.New();
		var tauntCard = CreateUnit(state, hp: 20, atk: 0, playerId: ownerPlayerId);
		var attacker = CreateUnit(state, hp: 20, atk: 10, playerId: EntityId.New());
		var status = AttachStatus(
			registry,
			state,
			tauntCard.Id,
			CardWarsIds.Vanilla("status_effects/taunt"));

		var taunt = new ScriptBehaviour(
			CwsCompiler.CompileBehaviour(ReadContent("behaviours/status_effects/taunt.cws"), "cardwars"),
			registry.DataDriven);
		var context = TestSupport.CreateBehaviourContext(registry, state, status.Id);
		var attack = new AttackRequestEvent
		{
			AttackerId = attacker.Id,
			TargetId = EntityId.New()
		};

		taunt.Start(attack, context);

		Assert.Equal(tauntCard.Id, attack.TargetId);
	}
	[Fact]
	public void FatalCard_CleansUpItsStatusEffects()
	{
		var battle = BattleTestHarness.Create(configureRegistry: registry =>
			RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/def"), "status_effects/def.json"));

		var card = battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(0, 0));
		var status = AttachStatus(
			battle.Engine.Registry,
			battle.State,
			card.Id,
			CardWarsIds.Vanilla("status_effects/def"));
		card.Data.Set("hp", 0);

		battle.AdvanceToAttackingPhase();
		battle.EndTurn(battle.Player1Id);
		battle.EndTurn(battle.Player2Id);

		Assert.Empty(card.StatusEffectIds);
		Assert.Null(battle.State.Get<StatusEffect>(status.Id));
	}
	[Fact]
	public void Burn_TicksDuringRoundCleanup()
	{
		var battle = BattleTestHarness.Create(configureRegistry: registry =>
		{
			RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/burn"), "status_effects/burn.json");
			RegisterBehaviour(
				registry,
				CardWarsIds.Vanilla("behaviours/status_effects/burn"),
				"behaviours/status_effects/burn.cws");
		});

		var card = battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(0, 0));
		var initialHp = card.Hp;
		var status = AttachStatus(
			battle.Engine.Registry,
			battle.State,
			card.Id,
			CardWarsIds.Vanilla("status_effects/burn"),
			new CompoundTag().Set("amount", 1).Set("turns", 2));

		battle.AdvanceToAttackingPhase();
		battle.EndTurn(battle.Player1Id);
		battle.EndTurn(battle.Player2Id);

		Assert.Equal(1, status.Data.GetInt("turns"));
		Assert.Equal(initialHp - 1, card.Hp);
	}
	[Fact]
	public void Stun_StatusCancelsTheOwnersAttack()
	{
		var registry = TestSupport.CreateRegistry();
		RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/stun"), "status_effects/stun.json");
		RegisterBehaviour(
			registry,
			CardWarsIds.Vanilla("behaviours/status_effects/stun"),
			"behaviours/status_effects/stun.cws");

		var state = new GameState();
		var card = CreateUnit(state, hp: 20, atk: 10, playerId: EntityId.New());
		var status = AttachStatus(
			registry,
			state,
			card.Id,
			CardWarsIds.Vanilla("status_effects/stun"));

		var stun = new ScriptBehaviour(
			CwsCompiler.CompileBehaviour(ReadContent("behaviours/status_effects/stun.cws"), "cardwars"),
			registry.DataDriven);
		var context = TestSupport.CreateBehaviourContext(registry, state, status.Id);
		var attack = new UnitAttackEvent
		{
			AttackerId = card.Id,
			TargetId = EntityId.New()
		};

		stun.Start(attack, context);

		Assert.True(attack.IsCancelled);
	}
	[Fact]
	public void WallNut_AppliesDefStatusThatReducesDamage()
	{
		var registry = TestSupport.CreateRegistry();
		RegisterStatusDefinition(registry, CardWarsIds.Vanilla("status_effects/def"), "status_effects/def.json");
		var wallNut = RegisterBehaviour(
			registry,
			"cardwars:behaviours/units/plantvszombies/wallnut",
			"behaviours/units/plantvszombies/wallnut.cws");
		var def = RegisterBehaviour(
			registry,
			"cardwars:behaviours/status_effects/def",
			"behaviours/status_effects/def.cws");

		var state = new GameState();
		var playerId = EntityId.New();
		var card = CreateUnit(state, hp: 20, atk: 0, playerId: playerId);
		var context = TestSupport.CreateBehaviourContext(registry, state, card.Id);

		wallNut.Start(new UnitPlayedEvent
		{
			CardId = card.Id,
			PlayerId = playerId,
			UnitSlotId = EntityId.New()
		}, context);
		context.CommitStagedBlocks();

		var status = Assert.Single(state.OfType<StatusEffect>());
		Assert.Contains(status.Id, card.StatusEffectIds);
		Assert.Equal(10, status.Data.GetInt("amount"));

		var damage = new UnitTakeDamageEvent
		{
			DamagedUnitId = card.Id,
			Amt = 15
		};
		var statusContext = TestSupport.CreateBehaviourContext(registry, state, status.Id);
		def.Start(damage, statusContext);

		Assert.Equal(5, damage.Amt);
		new UnitTakeDamageEventHandler().Handle(new Transaction(registry, state), damage);
		Assert.Equal(15, card.Hp);

		var absorbed = new UnitTakeDamageEvent
		{
			DamagedUnitId = card.Id,
			Amt = 6
		};
		def.Start(absorbed, statusContext);
		Assert.True(absorbed.Amt <= 0);
		new UnitTakeDamageEventHandler().Handle(new Transaction(registry, state), absorbed);
		Assert.Equal(15, card.Hp);
	}

	private static ScriptBehaviour RegisterBehaviour(
		BattleEngineRegistry registry,
		ResourceId id,
		string relativePath)
	{
		var source = ReadContent(relativePath);
		var definition = CwsCompiler.CompileBehaviour(source, "cardwars", relativePath);
		registry.Behaviours.Register(id, () => new ScriptBehaviour(definition, registry.DataDriven));
		return new ScriptBehaviour(definition, registry.DataDriven);
	}

	private static StatusEffect AttachStatus(
		BattleEngineRegistry registry,
		GameState state,
		EntityId cardId,
		ResourceId definitionId,
		CompoundTag? stackData = null)
	{
		var data = TestSupport.Definitions(registry).StatusEffectDefinitions.Get(definitionId)?.Clone()
			?? throw new InvalidOperationException($"Missing status definition [{definitionId}]");
		data.Set("definition_id", definitionId.ToString());
		if (stackData is not null) data.Merge(stackData);

		var statusId = EntityId.New();
		new InstantiateStatusEffectBlockHandler().Handle(state, new InstantiateStatusEffectBlock(statusId, data));
		new AttachStatusEffectBlockHandler().Handle(state, new AttachStatusEffectBlock(cardId, statusId));
		return state.Require<StatusEffect>(statusId)
			?? throw new InvalidOperationException($"Status effect [{statusId}] was not instantiated");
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

	private static GenericCard CreateUnit(GameState state, int hp, int atk, EntityId playerId)
	{
		var card = new GenericCard(EntityId.New())
		{
			Data = new CompoundTag()
				.Set("card_type", "unit")
				.Set("hp", hp)
				.Set("hp_max", hp)
				.Set("atk", atk)
				.Set("atk_max", atk)
		};
		card.OwnerPlayerId = playerId;
		card.OwnerUnitSlotId = EntityId.New();
		state.Add(card);
		return card;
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