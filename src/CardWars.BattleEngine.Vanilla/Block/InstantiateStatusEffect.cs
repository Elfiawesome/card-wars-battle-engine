using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class InstantiateStatusEffectBlock(
	[property: DataTag] EntityId Id,
	[property: DataTag] CompoundTag Data
) : IBlock;

public sealed class InstantiateStatusEffectBlockHandler : IBlockHandler<InstantiateStatusEffectBlock>
{
	public void Handle(GameState context, InstantiateStatusEffectBlock request)
	{
		if (context.Get(request.Id) is not null) return;

		context.Add(new StatusEffect(request.Id)
		{
			Data = request.Data.Clone()
		});
	}
}