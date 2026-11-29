using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Vanilla.Features;

[DataTagType()]
public readonly record struct SelectEntityTargetInput(
	[property: DataTag] List<EntityId> TargetIds
) : IInput;
