using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class AttachStatusEffectBlock(
	[property: DataTag] EntityId CardId,
	[property: DataTag] EntityId StatusEffectId,
	[property: DataTag] EntityId? SourceCardId = null
) : IBlock;

public sealed class AttachStatusEffectBlockHandler : IBlockHandler<AttachStatusEffectBlock>
{
	public void Handle(GameState context, AttachStatusEffectBlock request)
	{
		if (context.Require<GenericCard>(request.CardId) is not { } card) return;
		if (context.Get<StatusEffect>(request.StatusEffectId) is not { } status) return;

		status.OwnerCardId = card.Id;
		status.Data.Set("owner_card_id", new GuidTag(card.Id.Value));
		if (request.SourceCardId is { } sourceCardId && sourceCardId != EntityId.None)
			status.Data.Set("source_card_id", new GuidTag(sourceCardId.Value));
		if (card.OwnerPlayerId is { } ownerPlayerId)
			status.Data.Set("owner_player_id", new GuidTag(ownerPlayerId.Value));

		if (!card.StatusEffectIds.Contains(status.Id))
			card.StatusEffectIds.Add(status.Id);
	}
}