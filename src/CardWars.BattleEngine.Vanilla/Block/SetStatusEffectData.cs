using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class SetStatusEffectDataBlock(
	[property: DataTag] EntityId StatusEffectId,
	[property: DataTag] string Path,
	[property: DataTag] DataTag Value
) : IBlock;

public sealed class SetStatusEffectDataBlockHandler : IBlockHandler<SetStatusEffectDataBlock>
{
	public void Handle(GameState context, SetStatusEffectDataBlock request)
	{
		if (context.Get<StatusEffect>(request.StatusEffectId) is not { } status) return;
		status.Data.SetByPath(request.Path, request.Value);
	}
}