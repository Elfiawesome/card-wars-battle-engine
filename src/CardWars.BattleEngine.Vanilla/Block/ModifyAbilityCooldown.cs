using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class ModifyAbilityCooldownBlock(
	[property: DataTag] EntityId CardId,
	[property: DataTag] int AbilityIndex,
	[property: DataTag] int Amount
) : IBlock;

public sealed class ModifyAbilityCooldownBlockHandler : IBlockHandler<ModifyAbilityCooldownBlock>
{
	public void Handle(GameState context, ModifyAbilityCooldownBlock request)
	{
		if (context.Get<GenericCard>(request.CardId) is not { } card) return;
		if (card.Data.GetList("abilities")?.Items.ElementAtOrDefault(request.AbilityIndex) is not CompoundTag ability) return;

		var max = ability.GetInt("cooldown_max");
		ability.Set("cooldown", Math.Clamp(ability.GetInt("cooldown") + request.Amount, 0, max));
	}
}