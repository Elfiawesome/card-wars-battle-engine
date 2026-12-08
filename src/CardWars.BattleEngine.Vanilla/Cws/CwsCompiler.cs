using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;

namespace CardWars.BattleEngine.Vanilla.Cws;

public static class CwsCompiler
{
	public static IExpression CompileExpression(
		string source,
		string defaultNamespace,
		string sourceName = "<cws>")
		=> new CwsParser(source, sourceName, defaultNamespace).ParseExpressionDocument();

	public static CwsFunctionDefinition CompileFunction(
		string source,
		string defaultNamespace,
		string sourceName = "<cws>")
		=> new CwsParser(source, sourceName, defaultNamespace).ParseFunctionDocument();

	public static BehaviourDefinition CompileBehaviour(
		string source,
		string defaultNamespace,
		string sourceName = "<cws>")
		=> new CwsParser(source, sourceName, defaultNamespace).ParseBehaviourDocument();
}