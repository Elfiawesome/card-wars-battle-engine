using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.Event;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Rules;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;
using CardWars.Vanilla.Shared;

namespace CardWars.BattleEngine.Vanilla.Features;

// --- 1. Turn Ended ---
// Process which phase ended and orchestrate the rest
[DataTagType()]
public class TurnEndedEvent : IEvent
{
	[DataTag] public EntityId PlayerId { get; set; }
	[DataTag] public TurnPhase Phase { get; set; }
	[DataTag] public int TurnNumber { get; set; }
}

public class TurnEndedEventHandler : IEventHandler<TurnEndedEvent>
{
	public void Handle(Transaction context, TurnEndedEvent request)
	{
		var state = context.State;
		var endedPhase = state.Ext.GetOrCreate<CardWarsBattleState>().Turn.Phase;
		var newTurnState = state.Ext.GetOrCreate<CardWarsBattleState>().Turn.Clone();
		newTurnState.TurnIndex += 1;

		var phaseChanged = false;
		if (newTurnState.TurnIndex >= newTurnState.TurnOrder.Count)
		{
			newTurnState.TurnIndex = 0;
			newTurnState.TurnNumber += 1;
			newTurnState.Phase = newTurnState.Phase == TurnPhase.Setup
				? TurnPhase.Attacking
				: TurnPhase.Setup;
			phaseChanged = true;
		}

		if (endedPhase == TurnPhase.Attacking && newTurnState.Phase == TurnPhase.Setup)
			newTurnState.RoundNumber += 1;

		var currentPlayerId = newTurnState.TurnOrder.ElementAtOrDefault(newTurnState.TurnIndex);
		if (currentPlayerId.IsNone)
		{
			context.Logger.Warn($"TurnOrder[{newTurnState.TurnIndex}] is null/empty, turn cannot advance");
			return;
		}

		newTurnState.AllowedPlayerInputs.Clear();
		newTurnState.AllowedPlayerInputs.Add(currentPlayerId);

		if (phaseChanged)
		{
			context.QueueEvent(new PhaseEndedEvent()
			{
				EndedPhase = endedPhase,
				NextPhase = newTurnState.Phase,
				TurnState = newTurnState
			});

			if (endedPhase == TurnPhase.Attacking && newTurnState.Phase == TurnPhase.Setup)
			{
				context.QueueEvent(new EndOfTurnTickEvent() { TurnState = newTurnState });
				return;
			}
		}

		context.QueueEvent(new EndTurnEvent() { TurnState = newTurnState, PhaseChanged = phaseChanged });
	}
}


// 2. --- Phase Ended --- 
// When ending a phase. Not used by handlers
[DataTagType()]
public class PhaseEndedEvent : IEvent
{
	[DataTag] public TurnPhase EndedPhase { get; set; }
	[DataTag] public TurnPhase NextPhase { get; set; }
	[DataTag] public required TurnState TurnState { get; set; }
}

public class PhaseEndedEventHandler : IEventHandler<PhaseEndedEvent>
{
	public void Handle(Transaction context, PhaseEndedEvent request)
	{
	}
}


// 3. --- End Turn TICK ---
// End of turn used for tick system (like status effects)
[DataTagType()]
public class EndOfTurnTickEvent : IEvent
{
	[DataTag] public required TurnState TurnState { get; set; }
}

public class EndOfTurnTickEventHandler : IEventHandler<EndOfTurnTickEvent>
{
	public void Handle(Transaction context, EndOfTurnTickEvent request)
	{
		var cooldownBlocks = new List<IBlock>();

		// Handle Ability Ticking
		foreach (var card in context.State.OfType<GenericCard>())
		{
			if (!card.IsPlayed) continue;
			if (card.Data.GetList("abilities") is not { } abilities) continue;

			for (var index = 0; index < abilities.Items.Count; index++)
			{
				if (abilities.Items[index] is not CompoundTag ability) continue;

				var cooldown = ability.GetInt("cooldown");
				var max = ability.GetInt("cooldown_max");
				if (cooldown >= max) continue;

				cooldownBlocks.Add(new ModifyAbilityCooldownBlock(card.Id, index, 1));
			}
		}

		// Tick status effects 
		foreach (var status in context.State.OfType<StatusEffect>())
		{
			if (!status.Data.Has("turns")) continue;

			var turns = status.Data.GetInt("turns");
			if (turns <= 0) continue;

			cooldownBlocks.Add(new SetStatusEffectDataBlock(
				status.Id,
				"turns",
				new IntTag(turns - 1)));

			if (turns <= 1)
			{
				if (!status.OwnerCardId.IsNone)
					cooldownBlocks.Add(new DetachStatusEffectBlock(status.OwnerCardId, status.Id));
				cooldownBlocks.Add(new RemoveEntityBlock(status.Id));
			}
		}

		if (cooldownBlocks.Count > 0)
			context.ApplyBlockBatch(new BlockBatch(cooldownBlocks));

		context.QueueEvent(new RoundEndedEvent() { TurnState = request.TurnState });
	}
}


// 4. --- Round End ---
// Hnadling CLEANUP!
[DataTagType()]
public class RoundEndedEvent : IEvent
{
	[DataTag] public required TurnState TurnState { get; set; }
}

public class RoundEndedEventHandler : IEventHandler<RoundEndedEvent>
{
	public void Handle(Transaction context, RoundEndedEvent request)
	{
		// Handle Fatal & Death units
		var fatalUnits = new List<(EntityId CardId, EntityId PlayerId, EntityId BattlefieldId, EntityId UnitSlotId)>();
		var fatalUnitsListTag = new ListTag();
		var discardBatch = new BlockBatch([]);

		foreach (var card in context.State.OfType<GenericCard>())
		{
			if (!card.IsUnit || !card.IsFatal || card.OwnerUnitSlotId is not { } unitSlotId) continue;
			if (context.State.GetParent<Battlefield>(unitSlotId) is not { } battlefield) continue;
			if (context.State.GetParent<Player>(battlefield) is not { } player) continue;

			foreach (var statusId in card.StatusEffectIds)
			{
				discardBatch.Blocks.Add(new DetachStatusEffectBlock(card.Id, statusId));
				discardBatch.Blocks.Add(new RemoveEntityBlock(statusId));
			}
			discardBatch.Blocks.Add(new DetachCardFromUnitSlotBlock(unitSlotId, card.Id));
			discardBatch.Blocks.Add(new AttachCardToGraveyardBlock(player.Id, card.Id));
			fatalUnits.Add((card.Id, player.Id, battlefield.Id, unitSlotId));
			fatalUnitsListTag.Add(card.Id.Value);
		}

		if (fatalUnits.Count > 0)
		{
			discardBatch.AnimationId = SharedIds.Animations.Death.ToString();
			discardBatch.AnimationArgs.Set(SharedIds.Animations.Args.Units, fatalUnitsListTag);
			context.ApplyBlockBatch(discardBatch);
		}

		foreach (var fatalUnit in fatalUnits)
		{
			context.QueueEvent(new UnitDiedEvent()
			{
				CardId = fatalUnit.CardId,
				PlayerId = fatalUnit.PlayerId,
				BattlefieldId = fatalUnit.BattlefieldId,
				UnitSlotId = fatalUnit.UnitSlotId
			});
		}

		// Handle hero defeat and player loss
		var heroEvaluator = new HeroLoseConditionEvaluator(context.Registry);
		var defeatedHeroes = new List<(EntityId HeroCardId, EntityId PlayerId, EntityId BattlefieldId, int Hrt)>();
		var defeatedPlayers = new List<(EntityId PlayerId, int Team)>();
		var defeatBatch = new BlockBatch([]);

		foreach (var player in context.State.OfType<Player>())
		{
			if (player.IsDefeated) continue;

			var heroes = GetPlayerHeroes(context.State, player);
			var defeatedHeroIds = new HashSet<EntityId>(player.DefeatedHeroIds);

			foreach (var (hero, battlefieldId) in heroes)
			{
				if (defeatedHeroIds.Contains(hero.Id)) continue;
				if (!heroEvaluator.IsDefeated(context.State, hero)) continue;

				defeatedHeroIds.Add(hero.Id);
				defeatBatch.Blocks.Add(new MarkHeroDefeatedBlock(player.Id, hero.Id));
				defeatedHeroes.Add((hero.Id, player.Id, battlefieldId, hero.Hrt));
			}

			if (heroes.Any(hero => !defeatedHeroIds.Contains(hero.Hero.Id))) continue;

			defeatedPlayers.Add((player.Id, player.Team));
			defeatBatch.Blocks.Add(new MarkPlayerDefeatedBlock(player.Id));
		}

		if (defeatBatch.Blocks.Count > 0) context.ApplyBlockBatch(defeatBatch);

		foreach (var defeatedHero in defeatedHeroes)
		{
			context.QueueEvent(new HeroDiedEvent()
			{
				HeroCardId = defeatedHero.HeroCardId,
				PlayerId = defeatedHero.PlayerId,
				BattlefieldId = defeatedHero.BattlefieldId,
				Hrt = defeatedHero.Hrt
			});
		}

		foreach (var defeatedPlayer in defeatedPlayers)
		{
			context.QueueEvent(new PlayerDefeatedEvent()
			{
				PlayerId = defeatedPlayer.PlayerId,
				Team = defeatedPlayer.Team
			});
		}

		context.QueueEvent(new WinConditionCheckEvent() { TurnState = request.TurnState });

		foreach (var card in context.State.OfType<GenericCard>())
		{
			if (!card.IsUnit || card.OwnerUnitSlotId is null) continue;

			context.QueueEvent(new ChargeRefillEvent()
			{
				CardId = card.Id,
				Amount = card.ChargeMax
			});
		}

		var nextTurnState = request.TurnState.Clone();
		nextTurnState.TurnOrder.RemoveAll(playerId => context.State.Get<Player>(playerId) is { IsDefeated: true });
		nextTurnState.TurnIndex = 0;
		nextTurnState.AllowedPlayerInputs.Clear();
		if (nextTurnState.TurnOrder.Count > 0)
			nextTurnState.AllowedPlayerInputs.Add(nextTurnState.TurnOrder[0]);

		context.QueueEvent(new EndTurnEvent() { TurnState = nextTurnState, PhaseChanged = true });

		var ruleId = context.State.Ext.GetOrCreate<CardWarsBattleState>().RuleId.IsEmpty ? GameRulesDefinition.DefaultId : context.State.Ext.GetOrCreate<CardWarsBattleState>().RuleId;
		var rules = GameRulesDefinition.Get(context.Registry, ruleId) ?? new GameRulesDefinition();
		var targetPt = rules.GetPtForRound(nextTurnState.RoundNumber);
		foreach (var player in context.State.OfType<Player>())
		{
			if (player.IsDefeated) continue;

			context.QueueEvent(new PtReplenishEvent()
			{
				PlayerId = player.Id,
				TargetPt = targetPt
			});
		}
	}

	private static List<(GenericCard Hero, EntityId BattlefieldId)> GetPlayerHeroes(GameState state, Player player)
	{
		var heroes = new List<(GenericCard Hero, EntityId BattlefieldId)>();

		foreach (var battlefieldId in player.BattlefieldIds)
		{
			if (state.Get<Battlefield>(battlefieldId) is not { } battlefield) continue;

			foreach (var heroId in battlefield.HeroCardIds)
			{
				if (state.Get<GenericCard>(heroId) is { IsHero: true } hero)
					heroes.Add((hero, battlefield.Id));
			}
		}

		return heroes;
	}

}

// 5. --- End Turn Event ---
// Finished end of turn event. Not used by handlers
[DataTagType()]
public class EndTurnEvent : IEvent
{
	[DataTag] public required TurnState TurnState { get; set; }
	[DataTag] public bool PhaseChanged { get; set; }
}

public class EndTurnEventHandler : IEventHandler<EndTurnEvent>
{
	public void Handle(Transaction context, EndTurnEvent request)
	{
		context.ApplyBlockBatch(new BlockBatch([
			new UpdateTurnStateBlock(request.TurnState)
		]));
	}
}
