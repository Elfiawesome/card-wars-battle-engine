using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Input;

[DataTagType()]
public readonly record struct CancelInput : IInput;
