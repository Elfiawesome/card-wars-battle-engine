using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.State;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Block;

[DataTagType]
public record class PromptBlock(
	[property: DataTag] ResourceId PromptType,
	[property: DataTag] CompoundTag Payload
) : IBlock;

public class PromptBlockHandler : IBlockHandler<PromptBlock>
{
	public void Handle(GameState context, PromptBlock request)
	{
	}
}