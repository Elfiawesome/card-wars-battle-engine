using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Vanilla.Features;

[DataTagType()]
public readonly record struct SelectDeckInput(
	[property: DataTag] EntityId DeckId
) : IInput;
