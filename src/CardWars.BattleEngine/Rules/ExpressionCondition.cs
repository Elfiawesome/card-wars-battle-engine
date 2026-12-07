using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.BattleEngine.State;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Rules;

public sealed class ExpressionCondition(
	IExpression expression,
	DataDrivenRegistry dataDriven) : IEntityCondition
{
	public bool IsMet(GameState state, EntityId entityId)
	{
		if (state.Get(entityId) is not { } entity) return false;

		var context = new ScriptContext(state, dataDriven);
		context.PushScope();
		try
		{
			context.DeclareVariable(ScriptBindings.Self, new ObjectRefTag(entity));
			context.DeclareVariable(ScriptBindings.Owner, new ObjectRefTag(entity));
			context.DeclareVariable(ScriptBindings.State, new ObjectRefTag(state));
			context.DeclareVariable(ScriptBindings.Vars, new ObjectRefTag(context));
			return context.Evaluate(expression).IsTruthy;
		}
		finally
		{
			context.PopScope();
		}
	}
}