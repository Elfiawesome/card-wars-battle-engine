using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType()]
public record class ModifyPlayerNameBlock(
	[property: DataTag] EntityId PlayerId,
	[property: DataTag] string Name
) : IBlock;

public class ModifyPlayerNameBlockHandler : IBlockHandler<ModifyPlayerNameBlock>
{
	public void Handle(GameState context, ModifyPlayerNameBlock request)
	{
		if (context.Require<Player>(request.PlayerId) is not { } player) return;
		player.Name = request.Name;
	}
}
