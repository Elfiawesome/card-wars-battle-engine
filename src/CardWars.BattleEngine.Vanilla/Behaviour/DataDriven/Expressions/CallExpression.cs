using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Expressions;

[DataTagType("script/expression/call")]
public record struct CallExpression(
	[property: DataTag] ResourceId Function,
	[property: DataTag] Dictionary<string, IExpression>? Arguments = null
) : IExpression;

public sealed class CallExpressionHandler : IExpressionHandler<CallExpression>
{
	public DataTag Handle(ScriptContext context, CallExpression request)
	{
		var function = context.DataDriven.Functions.Get(request.Function);
		if (function is null)
		{
			context.Logger.Error($"Unknown function [{request.Function}]");
			return new NullTag();
		}

		var arguments = new Dictionary<string, DataTag>();
		foreach (var (name, argument) in request.Arguments ?? [])
		{
			arguments[name] = context.Evaluate(argument);
		}

		return function.Invoke(context, arguments);
	}
}
