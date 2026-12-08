using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Cws;

public sealed record CwsFunctionDefinition(
	IReadOnlyList<ResourceId> Parameters,
	IExpression Body);