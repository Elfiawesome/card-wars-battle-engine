using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class DetachStatusEffectBlock(
	[property: DataTag] EntityId CardId,
	[property: DataTag] EntityId StatusEffectId
) : IBlock;

public sealed class DetachStatusEffectBlockHandler : IBlockHandler<DetachStatusEffectBlock>
{
	public void Handle(GameState context, DetachStatusEffectBlock request)
	{
		if (context.Get<StatusEffect>(request.StatusEffectId) is not { } status) return;

		if (context.Get<GenericCard>(request.CardId) is { } card)
			card.StatusEffectIds.Remove(status.Id);
		if (status.OwnerCardId == request.CardId)
			status.OwnerCardId = EntityId.None;
	}
}