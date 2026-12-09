using System.Globalization;
using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Behaviour.DataDriven.Instructions;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Instructions;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Cws;

internal sealed class CwsParser
{
	private static readonly IReadOnlyDictionary<string, ResourceId> BuiltinVariables =
		new Dictionary<string, ResourceId>
		{
			["self"] = ScriptBindings.Self,
			["owner"] = ScriptBindings.Owner,
			["event"] = ScriptBindings.Event,
			["event_args"] = ScriptBindings.EventArgs,
			["input"] = ScriptBindings.Input,
			["input_args"] = ScriptBindings.InputArgs,
			["input_player"] = ScriptBindings.InputPlayer,
			["state"] = ScriptBindings.State,
			["vars"] = ScriptBindings.Vars
		};

	private readonly IReadOnlyList<CwsToken> _tokens;
	private readonly string _sourceName;
	private readonly string _defaultNamespace;
	private int _index;

	public CwsParser(string source, string sourceName, string defaultNamespace)
	{
		_sourceName = sourceName;
		_defaultNamespace = defaultNamespace;
		_tokens = new CwsLexer(source, sourceName).Tokenize();
	}

	public IExpression ParseExpressionDocument()
	{
		var expression = ParseExpression();
		Match(CwsTokenKind.Semicolon);
		Expect(CwsTokenKind.EndOfFile, "Expected end of file");
		return expression;
	}

	public CwsFunctionDefinition ParseFunctionDocument()
	{
		if (!MatchIdentifier("fn"))
			throw Error("Expected 'fn'", Current);

		Expect(CwsTokenKind.LeftParen, "Expected '(' after 'fn'");
		var parameters = new List<ResourceId>();

		while (!Check(CwsTokenKind.RightParen))
		{
			var parameter = Expect(CwsTokenKind.Identifier, "Expected a parameter name");
			parameters.Add(ResolveNamespace(parameter.Text));
			if (!Match(CwsTokenKind.Comma)) break;
			if (Check(CwsTokenKind.RightParen)) break;
		}

		Expect(CwsTokenKind.RightParen, "Expected ')' after parameters");
		Expect(CwsTokenKind.Equals, "Expected '=' after function parameters");
		var body = ParseExpression();
		Match(CwsTokenKind.Semicolon);
		Expect(CwsTokenKind.EndOfFile, "Expected end of file");
		return new CwsFunctionDefinition(parameters, body);
	}

	public BehaviourDefinition ParseBehaviourDocument()
	{
		var eventHooks = new List<EventHook>();
		var inputHooks = new List<InputHook>();
		var priority = 0;

		while (!Check(CwsTokenKind.EndOfFile))
		{
			if (MatchIdentifier("priority"))
			{
				priority = ParsePriority();
				continue;
			}

			if (MatchIdentifier("on"))
			{
				var kind = Expect(CwsTokenKind.Identifier, "Expected 'event' or 'input'");
				var type = ParseResourceId();
				var instructions = ParseBlock();

				if (kind.Text == "event")
				{
					eventHooks.Add(new EventHook(type, instructions));
				}
				else if (kind.Text == "input")
				{
					inputHooks.Add(new InputHook(type, instructions));
				}
				else
				{
					throw Error($"Expected 'event' or 'input' after 'on', found '{kind.Text}'", kind);
				}

				continue;
			}

			throw Error($"Expected 'priority' or 'on', found '{Current.Text}'", Current);
		}

		return new BehaviourDefinition(
			eventHooks.Count == 0 ? null : eventHooks,
			inputHooks.Count == 0 ? null : inputHooks)
		{
			Priority = priority
		};
	}

	private int ParsePriority()
	{
		var value = Expect(CwsTokenKind.Int, "Expected an integer priority");
		Expect(CwsTokenKind.Semicolon, "Expected ';' after priority");
		return int.Parse(value.Text, CultureInfo.InvariantCulture);
	}

	private List<IInstruction> ParseBlock()
	{
		Expect(CwsTokenKind.LeftBrace, "Expected '{'");
		var instructions = new List<IInstruction>();

		while (!Check(CwsTokenKind.RightBrace) && !Check(CwsTokenKind.EndOfFile))
		{
			instructions.Add(ParseStatement());
		}

		Expect(CwsTokenKind.RightBrace, "Expected '}'");
		return instructions;
	}

	private IInstruction ParseStatement()
	{
		return Current.Kind switch
		{
			CwsTokenKind.Let => ParseDeclaration(isConstant: false, consumeSemicolon: true),
			CwsTokenKind.Const => ParseDeclaration(isConstant: true, consumeSemicolon: true),
			CwsTokenKind.If => ParseIf(),
			CwsTokenKind.While => ParseWhile(),
			CwsTokenKind.For => ParseFor(),
			CwsTokenKind.Stage => ParseStage(),
			CwsTokenKind.StageBlocks => ParseStageBlocks(),
			CwsTokenKind.Commit => ParseSimpleCommand(CwsTokenKind.Commit, new CommitInstruction()),
			CwsTokenKind.Raise => ParseRaise(),
			CwsTokenKind.Return => ParseReturn(),
			CwsTokenKind.Break => ParseSimpleCommand(CwsTokenKind.Break, new BreakInstruction()),
			CwsTokenKind.Continue => ParseSimpleCommand(CwsTokenKind.Continue, new ContinueInstruction()),
			CwsTokenKind.Wait => ParseSimpleCommand(CwsTokenKind.Wait, new WaitInstruction()),
			CwsTokenKind.Log => ParseLog(),
			_ => ParseAssignmentStatement()
		};
	}

	private IInstruction ParseDeclaration(bool isConstant, bool consumeSemicolon)
	{
		Advance();
		var name = ParseDeclarationName();
		Expect(CwsTokenKind.Equals, "Expected '=' after variable name");
		var value = ParseExpression();

		if (consumeSemicolon) Expect(CwsTokenKind.Semicolon, "Expected ';' after declaration");
		return new DeclarationInstruction(name, value, isConstant);
	}

	private IInstruction ParseAssignmentStatement()
	{
		var expression = ParseExpression();

		if (!Match(CwsTokenKind.Equals))
			throw Error("Expected a statement", Current);

		var value = ParseExpression();
		Expect(CwsTokenKind.Semicolon, "Expected ';' after assignment");

		return expression switch
		{
			VariableExpression variable => new SetInstruction(variable.Name, value),
			MemberExpression member => new SetMemberInstruction(member.Target, member.Member, value),
			_ => throw Error("Only variables and members can be assigned", Current)
		};
	}

	private IInstruction ParseIf()
	{
		Advance();
		var condition = ParseExpression();
		var then = ParseBlock();
		List<IInstruction>? otherwise = null;

		if (Match(CwsTokenKind.Else))
		{
			otherwise = Check(CwsTokenKind.If) ? [ParseIf()] : ParseBlock();
		}

		return new IfInstruction(condition, then, otherwise);
	}

	private IInstruction ParseWhile()
	{
		Advance();
		var condition = ParseExpression();
		var body = ParseBlock();
		return new WhileInstruction(condition, body);
	}

	private IInstruction ParseFor()
	{
		Advance();

		if (Match(CwsTokenKind.LeftParen))
		{
			IInstruction? init = null;
			IExpression? condition = null;
			IInstruction? step = null;

			if (!Check(CwsTokenKind.Semicolon))
				init = ParseSimpleInstruction();
			Expect(CwsTokenKind.Semicolon, "Expected ';' after for initializer");

			if (!Check(CwsTokenKind.Semicolon))
				condition = ParseExpression();
			Expect(CwsTokenKind.Semicolon, "Expected ';' after for condition");

			if (!Check(CwsTokenKind.RightParen))
				step = ParseSimpleInstruction();
			Expect(CwsTokenKind.RightParen, "Expected ')' after for step");

			return new ForInstruction(init, condition, step, ParseBlock());
		}

		var variable = ParseDeclarationName();
		Expect(CwsTokenKind.In, "Expected 'in'");
		var collection = ParseExpression();
		var body = ParseBlock();
		return new ForEachInstruction(variable, collection, body);
	}

	private IInstruction ParseSimpleInstruction()
	{
		if (Check(CwsTokenKind.Let))
			return ParseDeclaration(isConstant: false, consumeSemicolon: false);
		if (Check(CwsTokenKind.Const))
			return ParseDeclaration(isConstant: true, consumeSemicolon: false);

		var expression = ParseExpression();
		if (!Match(CwsTokenKind.Equals))
			throw Error("Expected an assignment", Current);

		if (expression is not VariableExpression variable)
			throw Error("Only variables can be assigned", Current);

		return new SetInstruction(variable.Name, ParseExpression());
	}

	private IInstruction ParseStage()
	{
		Advance();
		var value = ParseExpression();
		Expect(CwsTokenKind.Semicolon, "Expected ';' after stage");
		return new StageBlockInstruction(value);
	}

	private IInstruction ParseStageBlocks()
	{
		Advance();
		var value = ParseExpression();
		Expect(CwsTokenKind.Semicolon, "Expected ';' after stage_blocks");
		return new StageBlocksInstruction(value);
	}

	private IInstruction ParseRaise()
	{
		Advance();
		var value = ParseExpression();
		Expect(CwsTokenKind.Semicolon, "Expected ';' after raise");
		return new RaiseInstruction(value);
	}

	private IInstruction ParseReturn()
	{
		Advance();
		IExpression? value = null;
		if (!Check(CwsTokenKind.Semicolon)) value = ParseExpression();
		Expect(CwsTokenKind.Semicolon, "Expected ';' after return");
		return new ReturnInstruction(value);
	}

	private IInstruction ParseLog()
	{
		Advance();
		var value = ParseExpression();
		Expect(CwsTokenKind.Semicolon, "Expected ';' after log");
		return new LogInstruction(value);
	}

	private IInstruction ParseSimpleCommand(CwsTokenKind kind, IInstruction instruction)
	{
		Expect(kind, $"Expected '{Current.Text}'");
		Expect(CwsTokenKind.Semicolon, "Expected ';'");
		return instruction;
	}

	private IExpression ParseExpression() => ParseConditional();

	private IExpression ParseConditional()
	{
		var condition = ParseCoalesce();
		if (!Match(CwsTokenKind.Question)) return condition;

		var then = ParseExpression();
		Expect(CwsTokenKind.Colon, "Expected ':' in conditional expression");
		var otherwise = ParseExpression();
		return new ConditionalExpression(condition, then, otherwise);
	}

	private IExpression ParseCoalesce()
	{
		var left = ParseOr();
		while (Match(CwsTokenKind.QuestionQuestion))
			left = new CoalesceExpression(left, ParseOr());
		return left;
	}

	private IExpression ParseOr()
	{
		var left = ParseAnd();
		while (Match(CwsTokenKind.OrOr))
			left = new OrExpression(left, ParseAnd());
		return left;
	}

	private IExpression ParseAnd()
	{
		var left = ParseEquality();
		while (Match(CwsTokenKind.AndAnd))
			left = new AndExpression(left, ParseEquality());
		return left;
	}

	private IExpression ParseEquality()
	{
		var left = ParseRelational();

		while (true)
		{
			if (Match(CwsTokenKind.EqualsEquals))
			{
				left = new EqualsExpression(left, ParseRelational());
				continue;
			}

			if (Match(CwsTokenKind.BangEquals))
			{
				left = new NotEqualsExpression(left, ParseRelational());
				continue;
			}

			return left;
		}
	}

	private IExpression ParseRelational()
	{
		var left = ParseAdditive();

		while (true)
		{
			if (Match(CwsTokenKind.Less))
			{
				left = new LessThanExpression(left, ParseAdditive());
				continue;
			}

			if (Match(CwsTokenKind.LessEqual))
			{
				left = new LessThanOrEqualExpression(left, ParseAdditive());
				continue;
			}

			if (Match(CwsTokenKind.Greater))
			{
				left = new GreaterThanExpression(left, ParseAdditive());
				continue;
			}

			if (Match(CwsTokenKind.GreaterEqual))
			{
				left = new GreaterThanOrEqualExpression(left, ParseAdditive());
				continue;
			}

			if (Match(CwsTokenKind.Is))
			{
				left = new IsEntityTypeExpression(left, ParseResourceId());
				continue;
			}

			return left;
		}
	}

	private IExpression ParseAdditive()
	{
		var left = ParseMultiplicative();

		while (true)
		{
			if (Match(CwsTokenKind.Plus))
			{
				left = new AddExpression(left, ParseMultiplicative());
				continue;
			}

			if (Match(CwsTokenKind.Minus))
			{
				left = new SubtractExpression(left, ParseMultiplicative());
				continue;
			}

			return left;
		}
	}

	private IExpression ParseMultiplicative()
	{
		var left = ParseUnary();

		while (true)
		{
			if (Match(CwsTokenKind.Star))
			{
				left = new MultiplyExpression(left, ParseUnary());
				continue;
			}

			if (Match(CwsTokenKind.Slash))
			{
				left = new DivideExpression(left, ParseUnary());
				continue;
			}

			if (Match(CwsTokenKind.Percent))
			{
				left = new ModuloExpression(left, ParseUnary());
				continue;
			}

			return left;
		}
	}

	private IExpression ParseUnary()
	{
		if (Match(CwsTokenKind.Bang))
			return new NotExpression(ParseUnary());

		if (Match(CwsTokenKind.Minus))
			return new NegateExpression(ParseUnary());

		return ParsePostfix();
	}

	private IExpression ParsePostfix()
	{
		var expression = ParsePrimary();

		while (true)
		{
			if (Match(CwsTokenKind.Dot))
			{
				var member = Expect(CwsTokenKind.Identifier, "Expected a member name");
				expression = new MemberExpression(expression, member.Text);
				continue;
			}

			if (Match(CwsTokenKind.LeftBracket))
			{
				var index = ParseExpression();
				Expect(CwsTokenKind.RightBracket, "Expected ']'");
				expression = new IndexExpression(expression, index);
				continue;
			}

			return expression;
		}
	}

	private IExpression ParsePrimary()
	{
		if (Match(CwsTokenKind.New)) return ParseConstruct();

		var token = Current;
		switch (token.Kind)
		{
			case CwsTokenKind.Int:
				Advance();
				return new LiteralExpression(new IntTag(int.Parse(token.Text, CultureInfo.InvariantCulture)));
			case CwsTokenKind.Float:
				Advance();
				return new LiteralExpression(new FloatTag(float.Parse(token.Text, CultureInfo.InvariantCulture)));
			case CwsTokenKind.String:
				Advance();
				return new LiteralExpression(new StringTag(token.Text));
			case CwsTokenKind.True:
				Advance();
				return new LiteralExpression(new BoolTag(true));
			case CwsTokenKind.False:
				Advance();
				return new LiteralExpression(new BoolTag(false));
			case CwsTokenKind.Null:
				Advance();
				return new LiteralExpression(new NullTag());
			case CwsTokenKind.LeftParen:
				Advance();
				var grouped = ParseExpression();
				Expect(CwsTokenKind.RightParen, "Expected ')'");
				return grouped;
			case CwsTokenKind.LeftBracket:
				return ParseList();
			case CwsTokenKind.LeftBrace:
				return new ObjectExpression(ParseObjectEntries());
			case CwsTokenKind.Resource:
				Advance();
				if (Check(CwsTokenKind.LeftParen))
					return ParseCall(ResourceId.Parse(token.Text));
				throw Error("Resource ids are only valid as types, hooks, functions, or constructors", token);
			case CwsTokenKind.Identifier:
				Advance();
				if (Check(CwsTokenKind.LeftParen))
					return ParseCall(ResolveNamespace(token.Text));
				return new VariableExpression(ResolveVariable(token.Text));
			default:
				throw Error($"Expected an expression, found '{token.Text}'", token);
		}
	}

	private IExpression ParseConstruct()
	{
		var type = ParseResourceId();
		Dictionary<string, IExpression>? arguments = null;
		if (Check(CwsTokenKind.LeftBrace)) arguments = ParseObjectEntries();
		return new ConstructExpression(type, arguments);
	}

	private IExpression ParseList()
	{
		Expect(CwsTokenKind.LeftBracket, "Expected '['");
		var items = new List<IExpression>();

		while (!Check(CwsTokenKind.RightBracket))
		{
			items.Add(ParseExpression());
			if (!Match(CwsTokenKind.Comma)) break;
			if (Check(CwsTokenKind.RightBracket)) break;
		}

		Expect(CwsTokenKind.RightBracket, "Expected ']'");
		return new ListExpression(items);
	}

	private IExpression ParseCall(ResourceId function)
	{
		Expect(CwsTokenKind.LeftParen, "Expected '('");
		var arguments = new Dictionary<string, IExpression>();
		var index = 0;

		while (!Check(CwsTokenKind.RightParen))
		{
			var name = $"arg{index}";
			if (Check(CwsTokenKind.Identifier) && CheckAt(1, CwsTokenKind.Colon))
			{
				name = Current.Text;
				Advance();
				Advance();
			}

			arguments[name] = ParseExpression();
			index++;

			if (!Match(CwsTokenKind.Comma)) break;
			if (Check(CwsTokenKind.RightParen)) break;
		}

		Expect(CwsTokenKind.RightParen, "Expected ')'");
		return new CallExpression(function, arguments);
	}

	private Dictionary<string, IExpression> ParseObjectEntries()
	{
		Expect(CwsTokenKind.LeftBrace, "Expected '{'");
		var entries = new Dictionary<string, IExpression>();

		while (!Check(CwsTokenKind.RightBrace))
		{
			var key = Current;
			if (key.Kind is not (CwsTokenKind.Identifier or CwsTokenKind.String))
				throw Error("Expected an object key", key);

			Advance();
			Expect(CwsTokenKind.Colon, "Expected ':' after object key");
			entries[key.Text] = ParseExpression();

			if (!Match(CwsTokenKind.Comma)) break;
			if (Check(CwsTokenKind.RightBrace)) break;
		}

		Expect(CwsTokenKind.RightBrace, "Expected '}'");
		return entries;
	}

	private ResourceId ParseResourceId()
	{
		var token = Expect(CwsTokenKind.Resource, "Expected a resource id");
		return ResourceId.Parse(token.Text);
	}

	private ResourceId ParseDeclarationName()
	{
		var token = Expect(CwsTokenKind.Identifier, "Expected a variable name");
		return ResolveNamespace(token.Text);
	}

	private ResourceId ResolveVariable(string name)
		=> BuiltinVariables.TryGetValue(name, out var builtin) ? builtin : ResolveNamespace(name);

	private ResourceId ResolveNamespace(string name)
		=> new(_defaultNamespace, name);

	private bool Match(CwsTokenKind kind)
	{
		if (!Check(kind)) return false;
		Advance();
		return true;
	}

	private bool MatchIdentifier(string text)
	{
		if (Current.Kind != CwsTokenKind.Identifier || Current.Text != text) return false;
		Advance();
		return true;
	}

	private CwsToken Expect(CwsTokenKind kind, string message)
	{
		if (!Check(kind)) throw Error(message, Current);
		var token = Current;
		Advance();
		return token;
	}

	private bool Check(CwsTokenKind kind) => Current.Kind == kind;
	private bool CheckAt(int offset, CwsTokenKind kind) => Peek(offset).Kind == kind;
	private CwsToken Peek(int offset) => _tokens[Math.Min(_index + offset, _tokens.Count - 1)];
	private CwsToken Current => _tokens[_index];

	private void Advance()
	{
		if (_index < _tokens.Count - 1) _index++;
	}

	private CwsSyntaxException Error(string message, CwsToken token)
		=> new(message, _sourceName, token.Line, token.Column);
}