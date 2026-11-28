using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.Event;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Rules;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Features;

[DataTagType()]
public class PlayerJoinedEvent() : IEvent
{
	[DataTag] public EntityId PlayerId { get; set; }
	[DataTag] public PlayerBattleSetup? Setup { get; set; }
};

public class PlayerJoinedEventHandler : IEventHandler<PlayerJoinedEvent>
{
	public void Handle(Transaction context, PlayerJoinedEvent request)
	{
		// Make sure we don't re-create a player with the same id
		if (context.State.Require<Player>(request.PlayerId) is not { } player) return;

		// Get rules to set the default points
		var ruleId = context.State.Ext.GetOrCreate<CardWarsBattleState>().RuleId.IsEmpty ? GameRulesDefinition.DefaultId : context.State.Ext.GetOrCreate<CardWarsBattleState>().RuleId;
		var rules = GameRulesDefinition.Get(context.Registry, ruleId);
		if (rules is null) { context.Logger.Error($"Missing game rules [{ruleId}]"); return; }
		if (rules.PtSchedule.Count == 0 || rules.PtCap <= 0) { context.Logger.Error($"Game rules [{ruleId}] are missing a valid Pt schedule or cap"); return; }

		// get Definitiosn for loading cards into players
		var definitions = context.Registry.GetExtension<CardWarsDefinitions>();
		if (definitions is null) { context.Logger.Error("Card Wars definitions are not registered"); return; }
		if (request.Setup is not { } setup) { context.Logger.Error($"Missing battle setup for player [{request.PlayerId}]"); return; }

		var batch = new BlockBatch([]);
		if (context.State.Ext.GetOrCreate<CardWarsBattleState>().RuleId.IsEmpty)
			batch.Blocks.Add(new SetGameRuleBlock(ruleId));
		batch.Blocks.Add(new ModifyPlayerPtBlock(request.PlayerId, rules.GetPtForRound(context.State.Ext.GetOrCreate<CardWarsBattleState>().Turn.RoundNumber)));

		// Create and populate each deck
		foreach (var deckSetup in setup.Decks)
		{
			var deckId = EntityId.New();
			batch.Blocks.Add(new InstantiateDeckBlock(deckId, deckSetup.DeckType));
			batch.Blocks.Add(new AttachDeckToPlayerBlock(request.PlayerId, deckId));

			foreach (var defId in deckSetup.Cards)
			{
				var def = definitions.CardDefinitions.Get(defId)?.Clone();
				var cardId = EntityId.New();

				// Add other data in a card that may not exist
				if (def is not null)
				{
					switch (def.GetString("card_type"))
					{
						case "unit":
							if (!def.Has("hp_max")) def.Set("hp_max", def.GetInt("hp"));
							if (!def.Has("atk_max")) def.Set("atk_max", def.GetInt("atk"));
							if (!def.Has("pt_max")) def.Set("pt_max", def.GetInt("pt"));
							if (!def.Has("charge")) def.Set("charge", 1);
							if (!def.Has("charge_max")) def.Set("charge_max", def.GetInt("charge"));
							break;
						case "spell":
							break;
						case "hero":
							if (!def.Has("hrt")) def.Set("hrt", 0);
							if (!def.Has("hrt_max")) def.Set("hrt_max", def.GetInt("hrt"));
							break;
					}
				}

				batch.Blocks.Add(new InstantiateCardBlock(cardId, def));
				batch.Blocks.Add(new AttachCardToDeckBlock(deckId, cardId));
			}
		}

		// Create new Battlefield
		var battlefieldId = EntityId.New();
		batch.Blocks.Add(new InstantiateBattlefieldBlock(battlefieldId));
		batch.Blocks.Add(new AttachBattlefieldToPlayerBlock(request.PlayerId, battlefieldId));


		ListTag unitLists = new();
		var addUnitSlot = (BlockBatch b, EntityId bid, UnitSlotPos pos = default) =>
		{
			var usid = EntityId.New();
			b.Blocks.Add(new InstantiateUnitSlotBlock(usid));
			b.Blocks.Add(new ModifyUnitSlotPositionBlock(usid, pos));
			b.Blocks.Add(new AttachUnitSlotToBattlefieldBlock(bid, usid));
			unitLists.Add(new GuidTag(usid.Value));
		};
		foreach (var position in rules.UnitSlots)
			addUnitSlot(batch, battlefieldId, position);

		// Create Heroes
		foreach (var heroDefinitionId in setup.Heroes)
		{
			var heroDefinition = definitions.CardDefinitions.Get(heroDefinitionId)?.Clone();
			if (heroDefinition is null) continue;

			if (!heroDefinition.Has("hrt")) heroDefinition.Set("hrt", 0);
			if (!heroDefinition.Has("hrt_max")) heroDefinition.Set("hrt_max", heroDefinition.GetInt("hrt"));

			var heroId = EntityId.New();
			batch.Blocks.Add(new InstantiateCardBlock(heroId, heroDefinition));
			batch.Blocks.Add(new AttachHeroCardToBattlefieldBlock(battlefieldId, heroId));
		}

		batch.AnimationArgs.Set("unit_slots", unitLists);
		batch.AnimationId = rules.IntroductionAnimation;
		context.ApplyBlockBatch(batch);
	}
}