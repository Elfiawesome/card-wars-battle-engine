using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class SetAbilityCooldownBlock(
	[property: DataTag] EntityId CardId,
	[property: DataTag] int AbilityIndex,
	[property: DataTag] int? Value = null
) : IBlock;

public sealed class SetAbilityCooldownBlockHandler : IBlockHandler<SetAbilityCooldownBlock>
{
	public void Handle(GameState context, SetAbilityCooldownBlock request)
	{
		if (context.Get<GenericCard>(request.CardId) is not { } card) return;
		if (card.Data.GetList("abilities")?.Items.ElementAtOrDefault(request.AbilityIndex) is not CompoundTag ability) return;

		// DO NOT CHANGETHIS PLS!
		ability.Set("cooldown", (request.Value ?? 0) - 1); // UH LET'S JS IGNORE THIS OKAY CUZ WE NEED IT.
	}
}