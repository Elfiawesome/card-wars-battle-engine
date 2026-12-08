using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.registry;
using CardWars.BattleEngine.Vanilla;
using CardWars.BattleEngine.Vanilla.Cws;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Instructions;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using CardWars.Tests.Support;
using CardWars.Vanilla.Shared;
using Xunit;

namespace CardWars.Tests.Scripting;

public sealed class CwsCompilerTests
{
	[Fact]
	public void Expression_RespectsArithmeticPrecedence()
	{
		var registry = TestSupport.CreateRegistry();
		var expression = CwsCompiler.CompileExpression("1 + 2 * 3", "cardwars");
		var result = Evaluate(registry, expression);

		Assert.Equal(7, Assert.IsType<IntTag>(result).Value);
	}

	[Fact]
	public void Expression_ReadsMembersAndBuiltins()
	{
		var registry = TestSupport.CreateRegistry();
		var state = new GameState();
		var entity = TestSupport.AddEntity(state, hp: 12);
		var context = new ScriptContext(state, registry.DataDriven);
		context.PushScope();
		context.DeclareVariable(ScriptBindings.Self, new ObjectRefTag(entity));

		var expression = CwsCompiler.CompileExpression("self.hp + 1", "cardwars");
		var result = context.Evaluate(expression);

		Assert.Equal(13, Assert.IsType<IntTag>(result).Value);
	}

	[Fact]
	public void Expression_InvokesRegisteredFunction()
	{
		var registry = TestSupport.CreateRegistry();
		registry.DataDriven.Functions.Register(CardWarsIds.Vanilla("test/sum"), new SumFunction());

		var expression = CwsCompiler.CompileExpression("@cardwars:test/sum(2, 3)", "cardwars");
		var result = Evaluate(registry, expression);

		Assert.Equal(5, Assert.IsType<IntTag>(result).Value);
	}

	[Fact]
	public void Expression_SupportsConditionalListsAndObjects()
	{
		var registry = TestSupport.CreateRegistry();
		var expression = CwsCompiler.CompileExpression(
			"true ? [1, 2, 3] : { value: 9 }",
			"cardwars");
		var result = Evaluate(registry, expression);

		Assert.Equal(3, Assert.IsType<ListTag>(result).Items.Count);
	}

	[Fact]
	public void Function_CompilesAndInvokesWithParameters()
	{
		var registry = TestSupport.CreateRegistry();
		var definition = CwsCompiler.CompileFunction("fn(left, right) = left + right;", "cardwars");
		registry.DataDriven.Functions.Register(
			CardWarsIds.Vanilla("test/add"),
			new CwsExpressionFunction(definition));

		var expression = CwsCompiler.CompileExpression("@cardwars:test/add(2, 3)", "cardwars");
		var result = Evaluate(registry, expression);

		Assert.Equal(5, Assert.IsType<IntTag>(result).Value);
	}
	[Fact]
	public void Expression_JsonRoundTripMatchesCwsAst()
	{
		var registry = TestSupport.CreateRegistry();
		var cwsExpression = CwsCompiler.CompileExpression("self.hp + 2 * 3", "cardwars");
		var json = TestBootstrap.DataTags.Serialize(TestBootstrap.DataTags.ToTag(cwsExpression));
		var jsonTag = TestBootstrap.DataTags.Deserialize<CompoundTag>(json)
			?? throw new InvalidOperationException("Could not deserialize expression");
		var jsonExpression = TestBootstrap.DataTags.FromTag<IExpression>(jsonTag);

		var state = new GameState();
		var entity = TestSupport.AddEntity(state, hp: 10);
		var context = new ScriptContext(state, registry.DataDriven);
		context.PushScope();
		context.DeclareVariable(ScriptBindings.Self, new ObjectRefTag(entity));

		Assert.Equal(
			Assert.IsType<IntTag>(context.Evaluate(cwsExpression)).Value,
			Assert.IsType<IntTag>(context.Evaluate(jsonExpression)).Value);
	}
	[Fact]
	public void Behaviour_CompilesPriorityHooksAndInstructions()
	{
		var source = """
			priority 7;

			on event @cardwars:test/event {
				let hp = self.hp;
				if hp <= 0 {
					wait;
				} else {
					log "ok";
				}
			}

			on input @cardwars:test/input {
				commit;
			}
			""";

		var definition = CwsCompiler.CompileBehaviour(source, "cardwars", "test.cws");

		Assert.Equal(7, definition.Priority);
		var eventHook = Assert.Single(definition.OnEvent ?? []);
		Assert.Equal(CardWarsIds.Vanilla("test/event"), eventHook.EventType);
		Assert.Equal(2, eventHook.Instructions?.Count);
		Assert.IsType<DeclarationInstruction>(eventHook.Instructions?[0]);
		var ifInstruction = Assert.IsType<IfInstruction>(eventHook.Instructions?[1]);
		Assert.IsType<WaitInstruction>(Assert.Single(ifInstruction.Then ?? []));
		Assert.IsType<LogInstruction>(Assert.Single(ifInstruction.Else ?? []));

		var inputHook = Assert.Single(definition.OnInput ?? []);
		Assert.Equal(CardWarsIds.Vanilla("test/input"), inputHook.InputType);
		Assert.IsType<CommitInstruction>(Assert.Single(inputHook.Instructions ?? []));
	}


	[Fact]
	public void Function_MatchesNamedArgumentsByParameterName()
	{
		var registry = TestSupport.CreateRegistry();
		var definition = CwsCompiler.CompileFunction("fn(left, right) = left - right;", "cardwars");
		registry.DataDriven.Functions.Register(
			CardWarsIds.Vanilla("test/subtract"),
			new CwsExpressionFunction(definition));

		var expression = CwsCompiler.CompileExpression("@cardwars:test/subtract(right: 2, left: 9)", "cardwars");
		var result = Evaluate(registry, expression);

		Assert.Equal(7, Assert.IsType<IntTag>(result).Value);
	}
	[Fact]
	public void Behaviour_CompilesLoopsAndStagedConstructs()
	{
		var source = """
			on event @cardwars:test/event {
				for (let i = 0; i < 3; i = i + 1) {
					log i;
				}
				for item in [1, 2] {
					stage new @cardwars:test_block { value: item };
				}
				wait;
			}
			""";

		var definition = CwsCompiler.CompileBehaviour(source, "cardwars", "test.cws");
		var instructions = Assert.Single(definition.OnEvent ?? []).Instructions ?? [];

		Assert.IsType<ForInstruction>(instructions[0]);
		Assert.IsType<ForEachInstruction>(instructions[1]);
		Assert.IsType<WaitInstruction>(instructions[2]);
	}
	[Fact]
	public void SyntaxError_ReportsFileLineAndColumn()
	{
		var error = Assert.Throws<CwsSyntaxException>(() =>
			CwsCompiler.CompileExpression("1 +", "cardwars", "bad.cws"));

		Assert.Equal("bad.cws", error.SourceName);
		Assert.Equal(1, error.Line);
		Assert.True(error.Column > 0);
	}

	private static DataTag Evaluate(BattleEngineRegistry registry, IExpression expression)
	{
		var state = new GameState();
		var context = new ScriptContext(state, registry.DataDriven);
		return context.Evaluate(expression);
	}

	private sealed class SumFunction : IDataDrivenFunction
	{
		public DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments)
			=> new IntTag(arguments.Values.OfType<IntTag>().Sum(tag => tag.Value));
	}
}