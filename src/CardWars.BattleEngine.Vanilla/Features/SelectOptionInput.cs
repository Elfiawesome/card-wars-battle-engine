using CardWars.BattleEngine.Input;
using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Vanilla.Features;

[DataTagType()]
public readonly record struct SelectOptionInput(
	[property: DataTag] int Index
) : IInput;
