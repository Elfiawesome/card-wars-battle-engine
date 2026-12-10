using CardWars.Vanilla.Shared;
using CardWars.BattleEngine.Behaviour;
using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Attacks;
using CardWars.BattleEngine.Vanilla.Behaviour;
using CardWars.BattleEngine.Vanilla.Cws;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Instructions;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.Rules;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.Core.Data;
using CardWars.Core.Data.Tags;
using CardWars.Core.Logging;
using CardWars.Core.Registry;
using CardWars.ModLoader;
using CardWars.BattleEngine.registry;
using CardWars.BattleEngine.Rules;

namespace CardWars.BattleEngine.Vanilla;

public class VanillaMod : IBattleEngineMod
{
	public string ModName => "Vanilla Mod";
	public string Version => "0.0.0";

	public void OnLoad(BattleEngineRegistry registry, IReadOnlyList<ModContentResult> modContents)
	{
		var definitions = registry.GetOrCreateExtension<CardWarsDefinitions>();
		registry.StateInitializer = new CardWarsStateInitializer();
		registry.GameOverPolicy = new CardWarsGameOverPolicy();
		registry.InputPolicy = new CardWarsInputPolicy();
		var behaviourProvider = new CardWarsBehaviourProvider(registry.DataTags);
		registry.EntityBehaviourProviders.Register(typeof(GenericCard), behaviourProvider);
		registry.EntityBehaviourProviders.Register(typeof(StatusEffect), behaviourProvider);

		// --- Input Handlers ---
		registry.InputHandlers.Register(new PlayerJoinedRequestInputHandler());
		registry.InputHandlers.Register(new PlayerLeftRequestInputHandler());
		registry.InputHandlers.Register(new EndTurnRequestInputHandler());
		registry.InputHandlers.Register(new DrawCardRequestInputHandler());
		registry.InputHandlers.Register(new UseCardRequestInputHandler());
		registry.InputHandlers.Register(new AttackRequestInputHandler());
		registry.InputHandlers.Register(new AttackHeroRequestInputHandler());

		// --- Event Handlers ---
		registry.EventHandlers.Register(new PlayerJoinedEventHandler());
		registry.EventHandlers.Register(new TurnEndedEventHandler());
		registry.EventHandlers.Register(new PhaseEndedEventHandler());
		registry.EventHandlers.Register(new EndOfTurnTickEventHandler());
		registry.EventHandlers.Register(new RoundEndedEventHandler());
		registry.EventHandlers.Register(new UnitDiedEventHandler());
		registry.EventHandlers.Register(new HeroDiedEventHandler());
		registry.EventHandlers.Register(new PlayerDefeatedEventHandler());
		registry.EventHandlers.Register(new WinConditionCheckEventHandler());
		registry.EventHandlers.Register(new GameEndedEventHandler());
		registry.EventHandlers.Register(new ChargeRefillEventHandler());
		registry.EventHandlers.Register(new PtReplenishEventHandler());
		registry.EventHandlers.Register(new EndTurnEventHandler());
		registry.EventHandlers.Register(new DrawCardRequestEventHandler());
		registry.EventHandlers.Register(new DrawCardEventHandler());
		registry.EventHandlers.Register(new UseCardRequestEventHandler());
		registry.EventHandlers.Register(new AttackRequestEventHandler());
		registry.EventHandlers.Register(new TargetUnitEventHandler());
		registry.EventHandlers.Register(new UnitAttackEventHandler());
		registry.EventHandlers.Register(new UnitTakeDamageEventHandler());
		registry.EventHandlers.Register(new AttackHeroRequestEventHandler());
		registry.EventHandlers.Register(new HeroAttackEventHandler());
		registry.EventHandlers.Register(new HeroTakeDamageEventHandler());


		// --- Block Handlers ---
		registry.BlockHandlers.Register(new AttachBattlefieldToPlayerBlockHandler());
		registry.BlockHandlers.Register(new AttachCardToDeckBlockHandler());
		registry.BlockHandlers.Register(new AttachCardToGraveyardBlockHandler());
		registry.BlockHandlers.Register(new AttachCardToUnitSlotBlockHandler());
		registry.BlockHandlers.Register(new AttachHeroCardToBattlefieldBlockHandler());
		registry.BlockHandlers.Register(new AttachCardToPlayerBlockHandler());
		registry.BlockHandlers.Register(new AttachDeckToPlayerBlockHandler());
		registry.BlockHandlers.Register(new AttachUnitSlotToBattlefieldBlockHandler());
		registry.BlockHandlers.Register(new DetachBattlefieldFromPlayerHandler());
		registry.BlockHandlers.Register(new DetachCardFromDeckBlockHandler());
		registry.BlockHandlers.Register(new DetachCardFromPlayerBlockHandler());
		registry.BlockHandlers.Register(new DetachCardFromUnitSlotBlockHandler());
		registry.BlockHandlers.Register(new DetachDeckFromPlayerBlockHandler());
		registry.BlockHandlers.Register(new DetachHeroCardFromBattlefieldBlockHandler());
		registry.BlockHandlers.Register(new DetachUnitSlotFromBattlefieldBlockHandler());
		registry.BlockHandlers.Register(new InstantiateBattlefieldBlockHandler());
		registry.BlockHandlers.Register(new InstantiateCardBlockHandler());
		registry.BlockHandlers.Register(new InstantiateDeckBlockHandler());
		registry.BlockHandlers.Register(new InstantiatePlayerBlockHandler());
		registry.BlockHandlers.Register(new InstantiateUnitSlotBlockHandler());
		registry.BlockHandlers.Register(new ModifyUnitSlotPositionBlockHandler());
		registry.BlockHandlers.Register(new MarkHeroDefeatedBlockHandler());
		registry.BlockHandlers.Register(new MarkPlayerDefeatedBlockHandler());
		registry.BlockHandlers.Register(new ModifyLayoutBlockHandler());		
		registry.BlockHandlers.Register(new ModifyPlayerNameBlockHandler());
		registry.BlockHandlers.Register(new ModifyPlayerPtBlockHandler());
		registry.BlockHandlers.Register(new ModifyPlayerTeamBlockHandler());
		registry.BlockHandlers.Register(new PromptBlockHandler());
		registry.BlockHandlers.Register(new RemoveEntityBlockHandler());
		registry.BlockHandlers.Register(new SetCardDataBlockHandler());
		registry.BlockHandlers.Register(new SetGameOutcomeBlockHandler());
		registry.BlockHandlers.Register(new SetGameRuleBlockHandler());
		registry.BlockHandlers.Register(new UpdateTurnStateBlockHandler());
		registry.BlockHandlers.Register(new InstantiateStatusEffectBlockHandler());
		registry.BlockHandlers.Register(new AttachStatusEffectBlockHandler());
		registry.BlockHandlers.Register(new DetachStatusEffectBlockHandler());
		registry.BlockHandlers.Register(new SetStatusEffectDataBlockHandler());
		registry.BlockHandlers.Register(new SetAbilityCooldownBlockHandler());
		registry.BlockHandlers.Register(new ModifyAbilityCooldownBlockHandler());

		// --- Behaviours ---
		registry.Behaviours.Register<SummonUnitCardToUnitSlotBehaviour>(CardWarsIds.Vanilla("summon_unit_card_to_unit_slot_behaviour"));
		registry.Behaviours.Register<TestAbility>(CardWarsIds.Vanilla("test_ability"));
		registry.Behaviours.Register<HealUnitSpellBehaviour>(CardWarsIds.Vanilla("heal_unit_spell_behaviour"));
		registry.Behaviours.Register<MultiStageUnitSpellBehaviour>(CardWarsIds.Vanilla("multi_stage_unit_spell_behaviour"));

		// --- Hero Lose Conditions ---
		registry.EntityConditions.Register<HeroHrtLoseCondition>(HeroHrtLoseCondition.Id);

		// --- Data-Driven Behaviours ---
		RegisterDataDriven(registry);
		RegisterBehaviourDefinitions(registry, modContents, registry.DataTags, registry.Logger);

		// --- Game Rules ---
		RegisterGameRules(definitions, modContents, registry.DataTags, registry.Logger);

		// --- Attack Definitions ---
		RegisterAttackDefinitions(definitions, modContents, registry.DataTags, registry.Logger);

		// --- Status Effect Definitions ---
		RegisterStatusEffectDefinitions(definitions, modContents, registry.DataTags, registry.Logger);

		// --- Condition Definitions ---
		RegisterConditionDefinitions(registry, modContents, registry.DataTags, registry.Logger);

		// --- Function Definitions ---
		RegisterFunctionDefinitions(registry, modContents, registry.Logger);

		// --- Register Ability Types ---
		RegisterAbilityTypes(definitions, modContents, registry.DataTags, registry.Logger);

		// --- Card Definitions ---
		RegisterCardDefinitions(definitions, modContents, registry.DataTags, registry.Logger);
	}

	private static void RegisterBehaviourDefinitions(
		BattleEngineRegistry registry,
		IReadOnlyList<ModContentResult> modContents,
		DataTagContext dataTags,
		Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 0 || content.Category[0] != "behaviours") continue;

			BehaviourDefinition definition;
			try
			{
				definition = content.Extension.ToLowerInvariant() switch
				{
					".json" => content.ReadAsObject<BehaviourDefinition>(dataTags),
					".cws" => CwsCompiler.CompileBehaviour(content.ReadAllText(), content.Id.Namespace, content.Id.ToString()),
					_ => throw new NotSupportedException($"Unsupported behaviour content extension [{content.Extension}]")
				};
			}
			catch (Exception ex) when (ex is CwsSyntaxException or NotSupportedException)
			{
				logger.Error(ex.Message);
				continue;
			}

			registry.Behaviours.Register(content.Id, () => new ScriptBehaviour(definition, registry.DataDriven));
			logger.Info($"Registered Behaviour Definition: {content.Id}");
		}
	}

	private static void RegisterDataDriven(BattleEngineRegistry registry)
	{
		var dataDriven = registry.DataDriven;
		dataDriven.Functions.Register(CardWarsIds.Vanilla("new_entity_id"), new NewEntityIdFunction());
		dataDriven.Functions.Register(CardWarsIds.Vanilla("status_effect_data"), new StatusEffectDataFunction(registry));
		dataDriven.Functions.Register(CardWarsIds.Vanilla("has_status_from"), new HasStatusFromFunction());
		dataDriven.Functions.Register(CardWarsIds.Vanilla("ability_ready"), new AbilityReadyFunction());

		dataDriven.ExpressionHandlers.Register(new LiteralExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new VariableExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new MemberExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new IndexExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new AddExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new SubtractExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new MultiplyExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new DivideExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new ModuloExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new EqualsExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new NotEqualsExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new LessThanExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new LessThanOrEqualExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new GreaterThanExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new GreaterThanOrEqualExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new AndExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new OrExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new NotExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new NegateExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new CoalesceExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new ConditionalExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new ListExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new ObjectExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new ConstructExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new CallExpressionHandler());
		dataDriven.ExpressionHandlers.Register(new IsEntityTypeExpressionHandler());

		dataDriven.InstructionHandlers.Register(new DeclarationInstructionHandler());
		dataDriven.InstructionHandlers.Register(new SetInstructionHandler());
		dataDriven.InstructionHandlers.Register(new SetMemberInstructionHandler());
		dataDriven.InstructionHandlers.Register(new IfInstructionHandler());
		dataDriven.InstructionHandlers.Register(new WhileInstructionHandler());
		dataDriven.InstructionHandlers.Register(new ForInstructionHandler());
		dataDriven.InstructionHandlers.Register(new ForEachInstructionHandler());
		dataDriven.InstructionHandlers.Register(new StageBlockInstructionHandler());
		dataDriven.InstructionHandlers.Register(new StageBlocksInstructionHandler());
		dataDriven.InstructionHandlers.Register(new CommitInstructionHandler());
		dataDriven.InstructionHandlers.Register(new RaiseInstructionHandler());
		dataDriven.InstructionHandlers.Register(new ReturnInstructionHandler());
		dataDriven.InstructionHandlers.Register(new BreakInstructionHandler());
		dataDriven.InstructionHandlers.Register(new ContinueInstructionHandler());
		dataDriven.InstructionHandlers.Register(new WaitInstructionHandler());
		dataDriven.InstructionHandlers.Register(new LogInstructionHandler());
	}


	private static void RegisterGameRules(CardWarsDefinitions definitions, IReadOnlyList<ModContentResult> modContents, DataTagContext dataTags, Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 0 || content.Category[0] != "rules") continue;

			var rules = content.ReadAs<CompoundTag>(dataTags);
			if (rules is null) continue;

			definitions.RuleDefinitions.Register(content.Id, rules);
			if (content.Id == GameRulesDefinition.DefaultId)
			{
				try
				{
					definitions.DefaultUnitTargetFilter = dataTags.FromTag<GameRulesDefinition>(rules).UnitTargetFilter;
				}
				catch (Exception ex)
				{
					logger.Warn($"Could not parse default unit target filter from [{content.Id}]: {ex.Message}");
				}
			}

			logger.Info($"Registered Game Rules: {content.Id}");
		}
	}

	private static void RegisterAttackDefinitions(CardWarsDefinitions definitions, IReadOnlyList<ModContentResult> modContents, DataTagContext dataTags, Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 0 || content.Category[0] is not ("attacks" or "sp_atks")) continue;

			var attack = content.ReadAsObject<AttackDefinition>(dataTags);
			definitions.AttackDefinitions.Register(content.Id, attack);
			logger.Info($"Registered Attack: {content.Id}");
		}
	}

	private static void RegisterStatusEffectDefinitions(
		CardWarsDefinitions definitions,
		IReadOnlyList<ModContentResult> modContents,
		DataTagContext dataTags,
		Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 0 || content.Category[0] != "status_effects") continue;
			if (!content.Extension.Equals(".json", StringComparison.OrdinalIgnoreCase)) continue;

			var status = content.ReadAs<CompoundTag>(dataTags);
			if (status is null) continue;

			definitions.StatusEffectDefinitions.Register(content.Id, status);
			logger.Info($"Registered Status Effect: {content.Id}");
		}
	}

	private static void RegisterConditionDefinitions(
		BattleEngineRegistry registry,
		IReadOnlyList<ModContentResult> modContents,
		DataTagContext dataTags,
		Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 0 || content.Category[0] != "conditions") continue;

			IExpression expression;
			try
			{
				expression = content.Extension.ToLowerInvariant() switch
				{
					".json" => content.ReadAsObject<IExpression>(dataTags),
					".cws" => CwsCompiler.CompileExpression(content.ReadAllText(), content.Id.Namespace, content.Id.ToString()),
					_ => throw new NotSupportedException($"Unsupported condition content extension [{content.Extension}]")
				};
			}
			catch (Exception ex) when (ex is CwsSyntaxException or NotSupportedException)
			{
				logger.Error(ex.Message);
				continue;
			}

			registry.EntityConditions.Register(
				content.Id,
				() => new ExpressionCondition(expression, registry.DataDriven));
			logger.Info($"Registered Condition: {content.Id}");
		}
	}

	private static void RegisterFunctionDefinitions(
		BattleEngineRegistry registry,
		IReadOnlyList<ModContentResult> modContents,
		Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 0 || content.Category[0] != "functions") continue;

			if (!content.Extension.Equals(".cws", StringComparison.OrdinalIgnoreCase))
			{
				logger.Warn($"Unsupported function content extension [{content.Extension}] for [{content.Id}]");
				continue;
			}

			try
			{
				var definition = CwsCompiler.CompileFunction(
					content.ReadAllText(),
					content.Id.Namespace,
					content.Id.ToString());
				registry.DataDriven.Functions.Register(content.Id, new CwsExpressionFunction(definition));
				logger.Info($"Registered Function Definition: {content.Id}");
			}
			catch (CwsSyntaxException ex)
			{
				logger.Error(ex.Message);
			}
		}
	}

	public static void RegisterAbilityTypes(CardWarsDefinitions definitions, IReadOnlyList<ModContentResult> modContents, DataTagContext dataTags, Logger logger)
	{
		foreach (var content in modContents)
		{
			if (content.Category.Length == 1 && content.Category[0] == "ability_types")
			{
				var abilityType = content.ReadAs<CompoundTag>(dataTags);
				if (abilityType is null) continue;
				definitions.AbilityTypeDefinitions.Register(content.Id, abilityType);
				logger.Info($"Registered Ability Type: {content.Id}");
			}
		}
	}

	private static void RegisterCardDefinitions(CardWarsDefinitions definitions, IReadOnlyList<ModContentResult> modContents, DataTagContext dataTags, Logger logger)
	{
		static void InitializeAbilities(CompoundTag card)
		{
			if (card.GetList("abilities") is not { } abilities) return;

			foreach (var ability in abilities.Items.OfType<CompoundTag>())
			{
				if (!ability.Has("cooldown")) ability.Set("cooldown", 0);
				if (!ability.Has("cooldown_max")) ability.Set("cooldown_max", 0);
				if (!ability.Has("cooldown_fresh")) ability.Set("cooldown_fresh", false);
			}
		}

		foreach (var content in modContents)
		{
			switch (content.Category)
			{
				case ["cards", "units", ..]:
					var unitDataTag = content.ReadAs<CompoundTag>(dataTags);
					if (unitDataTag is null) continue;

					unitDataTag.Set("card_type", "unit");
					InitializeAbilities(unitDataTag);
					// Set unit card's intrinsic behaviour
					unitDataTag.Set("intrinsic_behaviours", new ListTag().Add(new CompoundTag().Set("resource", "cardwars:summon_unit_card_to_unit_slot_behaviour")));
					// Set unit card's default unit targeting
					if (!unitDataTag.Has("target_filter") && definitions.DefaultUnitTargetFilter is { } targetFilter)
						unitDataTag.Set("target_filter", dataTags.ToTag(targetFilter));

					definitions.CardDefinitions.Register(content.Id, unitDataTag);
					logger.Info($"Registered Unit Card: {content.Id}");
					break;
				case ["cards", "spells", ..]:
					var spellDataTag = content.ReadAs<CompoundTag>(dataTags);
					if (spellDataTag is null) continue;

					spellDataTag.Set("card_type", "spell");
					InitializeAbilities(spellDataTag);
					definitions.CardDefinitions.Register(content.Id, spellDataTag);
					logger.Info($"Registered Spell Card: {content.Id}");
					break;
				case ["cards", "heroes", ..]:
					var heroDataTag = content.ReadAs<CompoundTag>(dataTags);
					if (heroDataTag is null) continue;

					heroDataTag.Set("card_type", "hero");
					InitializeAbilities(heroDataTag);
					if (!heroDataTag.Has("lose_condition"))
						heroDataTag.Set("lose_condition", dataTags.ToTag(new ContentPointer(Resource: HeroHrtLoseCondition.Id)));

					definitions.CardDefinitions.Register(content.Id, heroDataTag);
					logger.Info($"Registered Hero Card: {content.Id}");
					break;
			}
		}
	}
}
