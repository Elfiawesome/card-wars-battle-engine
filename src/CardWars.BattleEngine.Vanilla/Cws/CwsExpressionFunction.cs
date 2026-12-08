using CardWars.BattleEngine.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Cws;

public sealed class CwsExpressionFunction(CwsFunctionDefinition definition) : IDataDrivenFunction
{
	public DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments)
	{
		context.PushScope();
		try
		{
			for (var i = 0; i < definition.Parameters.Count; i++)
			{
				var parameter = definition.Parameters[i];
				var value = arguments.TryGetValue(parameter.ToString(), out var named)
					? named
					: arguments.TryGetValue(parameter.Path, out named) ? named
					: arguments.TryGetValue($"arg{i}", out named) ? named
					: new NullTag();

				context.DeclareVariable(parameter, value);
			}

			return context.Evaluate(definition.Body);
		}
		finally
		{
			context.PopScope();
		}
	}
}