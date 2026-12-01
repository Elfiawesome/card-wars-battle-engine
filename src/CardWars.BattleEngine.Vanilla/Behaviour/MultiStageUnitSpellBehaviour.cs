using System;
using System.Collections.Generic;
using CardWars.BattleEngine.Behaviour;
using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Block;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.Rules;
using CardWars.Core.Data.Tags;
using CardWars.Vanilla.Shared;

namespace CardWars.BattleEngine.Vanilla.Behaviour;

public class MultiStageUnitSpellBehaviour : Behaviour<UseCardRequestEvent>
{
	private EntityId _playerId;
	private EntityId _cardId;
	private readonly List<EntityId> _allySlotIds = [];
	private EntityId _enemySlotId;
	private int _stage;

	public override int Priority => 0;

	protected override BehaviourResult Start(UseCardRequestEvent evnt, BehaviourContext context)
	{
		if (evnt.IsCancelled) return BehaviourResult.Complete;
		if (evnt.CardId != context.OwnerEntityId) return BehaviourResult.Complete;
		if (context.Owner is not GenericCard card || !card.IsSpell) return BehaviourResult.Complete;
		if (card.OwnerPlayerId is not { } ownerId) return BehaviourResult.Complete;

		var validator = new BattleActionValidator(context.Registry);
		if (!validator.CanStartPlayCard(context.State, ownerId, card, out var reason))
		{
			context.Logger.Warn($"Multi-stage spell rejected: {reason}");
			return BehaviourResult.Complete;
		}

		_playerId = ownerId;
		_cardId = card.Id;
		_stage = 0;

		return RequestPrompt(context);
	}

	public override BehaviourResult Resume(EntityId playerId, IInput input, BehaviourContext context)
	{
		if (input is CancelInput) return BehaviourResult.Complete;
		if (playerId != _playerId) return BehaviourResult.WaitForInput;

		if (_stage == 0)
		{
			if (input is not SelectEntityTargetInput selections || selections.TargetIds.Count != 2)
				return BehaviourResult.WaitForInput;

			if (!TrySelectAllies(context.State, selections.TargetIds, out var allySlotIds))
				return BehaviourResult.WaitForInput;

			_allySlotIds.AddRange(allySlotIds);
			_stage = 1;
			return RequestPrompt(context);
		}

		if (input is not SelectEntityTargetInput selection || selection.TargetIds.Count != 1)
			return BehaviourResult.WaitForInput;

		var targetId = selection.TargetIds[0];
		if (!TryGetUnitSlot(context.State, targetId, out var slot) || slot is null)
		{
			context.Logger.Warn($"Multi-stage spell target [{targetId}] is not an occupied unit slot");
			return BehaviourResult.WaitForInput;
		}

		var owner = context.State.GetParent<Player>(slot.Id);
		if (owner?.Id == _playerId)
		{
			context.Logger.Warn("Multi-stage spell expected an enemy unit");
			return BehaviourResult.WaitForInput;
		}

		_enemySlotId = slot.Id;
		Resolve(context);
		return BehaviourResult.Complete;
	}

	private BehaviourResult RequestPrompt(BehaviourContext context)
	{
		var prompt = new PromptBlock(
			SharedIds.Prompts.EntityTarget,
			new CompoundTag()
				.Set("stage", new IntTag(_stage))
				.Set("count", new IntTag(_stage == 0 ? 2 : 1))
				.Set("candidates", BuildCandidates(context.State, _stage == 0)));

		context.StageBlock(prompt, _playerId);
		context.CommitStagedBlocks();

		return BehaviourResult.WaitForInput;
	}

	private bool TrySelectAllies(GameState state, IReadOnlyList<EntityId> targetIds, out List<EntityId> allySlotIds)
	{
		allySlotIds = [];
		var seen = new HashSet<EntityId>();
		foreach (var targetId in targetIds)
		{
			if (!seen.Add(targetId)) return false;
			if (!TryGetUnitSlot(state, targetId, out var slot) || slot is null) return false;
			if (state.GetParent<Player>(slot.Id)?.Id != _playerId) return false;
			allySlotIds.Add(slot.Id);
		}

		return true;
	}

	private void Resolve(BehaviourContext context)
	{
		var spell = context.State.Get<GenericCard>(_cardId);
		if (spell is null) return;

		var blocks = new List<IBlock>();
		foreach (var allySlotId in _allySlotIds)
		{
			if (context.State.Get<UnitSlot>(allySlotId) is not { HoldingCardId: { } allyCardId }) continue;
			if (context.State.Get<GenericCard>(allyCardId) is not { } ally) continue;
			blocks.Add(new SetCardDataBlock(ally.Id, "hp", new IntTag(Math.Max(0, ally.Hp - 5))));
		}

		if (context.State.Get<UnitSlot>(_enemySlotId) is { HoldingCardId: { } enemyCardId })
			if (context.State.Get<GenericCard>(enemyCardId) is { } enemy)
				blocks.Add(new SetCardDataBlock(enemy.Id, "hp", new IntTag(Math.Max(0, enemy.Hp - 20))));

		blocks.Add(new ModifyPlayerPtBlock(_playerId, -spell.Pt));
		blocks.Add(new DetachCardFromPlayerBlock(_playerId, spell.Id));
		blocks.Add(new AttachCardToGraveyardBlock(_playerId, spell.Id));
		context.StageBlocks(new BlockBatch(blocks));
	}

	private ListTag BuildCandidates(GameState state, bool allies)
	{
		var result = new ListTag();
		foreach (var slot in state.OfType<UnitSlot>())
		{
			if (slot.HoldingCardId is null) continue;
			var owner = state.GetParent<Player>(slot.Id);
			var isAlly = owner?.Id == _playerId;
			if (isAlly != allies) continue;
			result.Add(new GuidTag(slot.Id.Value));
		}

		return result;
	}

	private static bool TryGetUnitSlot(GameState state, EntityId targetId, out UnitSlot? slot)
	{
		slot = state.Get<UnitSlot>(targetId);
		if (slot is null) return false;
		if (slot.HoldingCardId is not { } cardId) return false;
		return state.Get<GenericCard>(cardId) is not null;
	}
}
