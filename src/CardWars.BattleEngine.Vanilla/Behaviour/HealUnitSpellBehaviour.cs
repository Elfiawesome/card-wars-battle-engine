using System;
using CardWars.BattleEngine.Behaviour;
using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.Rules;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Behaviour;

public class HealUnitSpellBehaviour : Behaviour<UseCardRequestEvent>
{
	public override int Priority => 0;

	protected override BehaviourResult Start(UseCardRequestEvent evnt, BehaviourContext context)
	{
		if (evnt.IsCancelled) return BehaviourResult.Complete;
		if (evnt.CardId != context.OwnerEntityId) return BehaviourResult.Complete;
		if (context.Owner is not GenericCard card || !card.IsSpell) return BehaviourResult.Complete;
		if (card.OwnerPlayerId is not { } ownerId) return BehaviourResult.Complete;

		var validator = new BattleActionValidator(context.Registry);
		if (!validator.CanPlayCard(context.State, ownerId, card, evnt.TargetEntityId, out var reason))
		{
			context.Logger.Warn($"Spell cast rejected: {reason}");
			return BehaviourResult.Complete;
		}

		if (evnt.TargetEntityId is not { } targetId) return BehaviourResult.Complete;
		if (context.State.Get<UnitSlot>(targetId) is not { HoldingCardId: { } targetCardId }) return BehaviourResult.Complete;
		if (context.State.Get<GenericCard>(targetCardId) is not { IsUnit: true } target) return BehaviourResult.Complete;
		if (context.State.GetParent<Player>(targetId)?.Id != ownerId)
		{
			context.Logger.Warn($"Spell [{card.Id}] cannot heal a unit owned by another player");
			return BehaviourResult.Complete;
		}

		var heal = card.Data.GetInt("heal");
		if (heal <= 0) return BehaviourResult.Complete;

		var hp = Math.Min(target.HpMax, target.Hp + heal);
		var batch = new BlockBatch([]);
		batch.Blocks.Add(new ModifyPlayerPtBlock(ownerId, -card.Pt));
		batch.Blocks.Add(new DetachCardFromPlayerBlock(ownerId, card.Id));
		batch.Blocks.Add(new SetCardDataBlock(target.Id, "hp", new IntTag(hp)));
		batch.Blocks.Add(new AttachCardToGraveyardBlock(ownerId, card.Id));
		context.StageBlocks(batch);

		return BehaviourResult.Complete;
	}
}
