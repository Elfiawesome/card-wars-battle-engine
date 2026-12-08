using System.Globalization;
using System.Text;

namespace CardWars.BattleEngine.Vanilla.Cws;

public sealed class CwsLexer(string source, string sourceName)
{
	private readonly string _source = source.Replace("\r\n", "\n").Replace('\r', '\n');
	private int _position;
	private int _line = 1;
	private int _column = 1;

	public IReadOnlyList<CwsToken> Tokenize()
	{
		var tokens = new List<CwsToken>();

		while (true)
		{
			SkipTrivia();
			if (IsAtEnd)
			{
				tokens.Add(new CwsToken(CwsTokenKind.EndOfFile, "", _line, _column));
				return tokens;
			}

			var line = _line;
			var column = _column;
			var current = Current;

			if (char.IsLetter(current) || current == '_')
			{
				tokens.Add(ReadIdentifier(line, column));
				continue;
			}

			if (char.IsDigit(current))
			{
				tokens.Add(ReadNumber(line, column));
				continue;
			}

			if (current == '"')
			{
				tokens.Add(ReadString(line, column));
				continue;
			}

			if (current == '@')
			{
				tokens.Add(ReadResource(line, column));
				continue;
			}

			tokens.Add(ReadPunctuation(line, column));
		}
	}

	private CwsToken ReadIdentifier(int line, int column)
	{
		var start = _position;
		while (!IsAtEnd && (char.IsLetterOrDigit(Current) || Current == '_')) Advance();
		var text = _source[start.._position];
		return new CwsToken(Keyword(text), text, line, column);
	}

	private CwsToken ReadNumber(int line, int column)
	{
		var start = _position;
		while (!IsAtEnd && char.IsDigit(Current)) Advance();

		var isFloat = false;
		if (!IsAtEnd && Current == '.' && char.IsDigit(Peek(1)))
		{
			isFloat = true;
			Advance();
			while (!IsAtEnd && char.IsDigit(Current)) Advance();
		}

		var text = _source[start.._position];
		return new CwsToken(isFloat ? CwsTokenKind.Float : CwsTokenKind.Int, text, line, column);
	}

	private CwsToken ReadString(int line, int column)
	{
		Advance();
		var builder = new StringBuilder();

		while (!IsAtEnd)
		{
			var current = Current;
			if (current == '"')
			{
				Advance();
				return new CwsToken(CwsTokenKind.String, builder.ToString(), line, column);
			}

			if (current == '\n')
				throw Error("Unterminated string literal", line, column);

			if (current == '\\')
			{
				Advance();
				if (IsAtEnd) throw Error("Unterminated escape sequence", line, column);

				switch (Current)
				{
					case '"': builder.Append('"'); break;
					case '\\': builder.Append('\\'); break;
					case '/': builder.Append('/'); break;
					case 'n': builder.Append('\n'); break;
					case 'r': builder.Append('\r'); break;
					case 't': builder.Append('\t'); break;
					case 'b': builder.Append('\b'); break;
					case 'f': builder.Append('\f'); break;
					case 'u':
						var hex = ReadHex(4, line, column);
						builder.Append((char)int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
						continue;
					default:
						throw Error($"Unknown escape sequence '\\{Current}'", _line, _column);
				}

				Advance();
				continue;
			}

			builder.Append(current);
			Advance();
		}

		throw Error("Unterminated string literal", line, column);
	}

	private string ReadHex(int length, int line, int column)
	{
		var start = _position;
		for (var i = 0; i < length; i++)
		{
			if (IsAtEnd || !IsHex(Current))
				throw Error("Invalid unicode escape sequence", line, column);
			Advance();
		}

		return _source[start.._position];
	}

	private CwsToken ReadResource(int line, int column)
	{
		Advance();
		var start = _position;
		while (!IsAtEnd && IsResourceCharacter(Current)) Advance();

		var text = _source[start.._position];
		if (text.Length == 0)
			throw Error("Expected a resource id after '@'", line, column);

		return new CwsToken(CwsTokenKind.Resource, text, line, column);
	}

	private CwsToken ReadPunctuation(int line, int column)
	{
		var current = Current;
		Advance();

		return current switch
		{
			'(' => new CwsToken(CwsTokenKind.LeftParen, "(", line, column),
			')' => new CwsToken(CwsTokenKind.RightParen, ")", line, column),
			'{' => new CwsToken(CwsTokenKind.LeftBrace, "{", line, column),
			'}' => new CwsToken(CwsTokenKind.RightBrace, "}", line, column),
			'[' => new CwsToken(CwsTokenKind.LeftBracket, "[", line, column),
			']' => new CwsToken(CwsTokenKind.RightBracket, "]", line, column),
			',' => new CwsToken(CwsTokenKind.Comma, ",", line, column),
			':' => new CwsToken(CwsTokenKind.Colon, ":", line, column),
			';' => new CwsToken(CwsTokenKind.Semicolon, ";", line, column),
			'.' => new CwsToken(CwsTokenKind.Dot, ".", line, column),
			'+' => new CwsToken(CwsTokenKind.Plus, "+", line, column),
			'-' => new CwsToken(CwsTokenKind.Minus, "-", line, column),
			'*' => new CwsToken(CwsTokenKind.Star, "*", line, column),
			'/' => new CwsToken(CwsTokenKind.Slash, "/", line, column),
			'%' => new CwsToken(CwsTokenKind.Percent, "%", line, column),
			'!' when Match('=') => new CwsToken(CwsTokenKind.BangEquals, "!=", line, column),
			'!' => new CwsToken(CwsTokenKind.Bang, "!", line, column),
			'=' when Match('=') => new CwsToken(CwsTokenKind.EqualsEquals, "==", line, column),
			'=' => new CwsToken(CwsTokenKind.Equals, "=", line, column),
			'<' when Match('=') => new CwsToken(CwsTokenKind.LessEqual, "<=", line, column),
			'<' => new CwsToken(CwsTokenKind.Less, "<", line, column),
			'>' when Match('=') => new CwsToken(CwsTokenKind.GreaterEqual, ">=", line, column),
			'>' => new CwsToken(CwsTokenKind.Greater, ">", line, column),
			'&' when Match('&') => new CwsToken(CwsTokenKind.AndAnd, "&&", line, column),
			'|' when Match('|') => new CwsToken(CwsTokenKind.OrOr, "||", line, column),
			'?' when Match('?') => new CwsToken(CwsTokenKind.QuestionQuestion, "??", line, column),
			'?' => new CwsToken(CwsTokenKind.Question, "?", line, column),
			_ => throw Error($"Unexpected character '{current}'", line, column)
		};
	}

	private void SkipTrivia()
	{
		while (!IsAtEnd)
		{
			if (char.IsWhiteSpace(Current))
			{
				Advance();
				continue;
			}

			if (Current == '/' && Peek(1) == '/')
			{
				while (!IsAtEnd && Current != '\n') Advance();
				continue;
			}

			if (Current == '/' && Peek(1) == '*')
			{
				var line = _line;
				var column = _column;
				Advance();
				Advance();

				while (!IsAtEnd && !(Current == '*' && Peek(1) == '/')) Advance();
				if (IsAtEnd) throw Error("Unterminated block comment", line, column);

				Advance();
				Advance();
				continue;
			}

			break;
		}
	}

	private static CwsTokenKind Keyword(string text) => text switch
	{
		"let" => CwsTokenKind.Let,
		"const" => CwsTokenKind.Const,
		"if" => CwsTokenKind.If,
		"else" => CwsTokenKind.Else,
		"while" => CwsTokenKind.While,
		"for" => CwsTokenKind.For,
		"in" => CwsTokenKind.In,
		"new" => CwsTokenKind.New,
		"is" => CwsTokenKind.Is,
		"stage" => CwsTokenKind.Stage,
		"stage_blocks" => CwsTokenKind.StageBlocks,
		"commit" => CwsTokenKind.Commit,
		"raise" => CwsTokenKind.Raise,
		"return" => CwsTokenKind.Return,
		"break" => CwsTokenKind.Break,
		"continue" => CwsTokenKind.Continue,
		"wait" => CwsTokenKind.Wait,
		"log" => CwsTokenKind.Log,
		"true" => CwsTokenKind.True,
		"false" => CwsTokenKind.False,
		"null" => CwsTokenKind.Null,
		_ => CwsTokenKind.Identifier
	};

	private static bool IsResourceCharacter(char value)
		=> char.IsLetterOrDigit(value) || value is '_' or '/' or ':' or '-' or '.';

	private static bool IsHex(char value)
		=> char.IsDigit(value) || value is >= 'a' and <= 'f' or >= 'A' and <= 'F';

	private bool Match(char expected)
	{
		if (IsAtEnd || Current != expected) return false;
		Advance();
		return true;
	}

	private char Current => _source[_position];
	private bool IsAtEnd => _position >= _source.Length;
	private char Peek(int offset) => _position + offset < _source.Length ? _source[_position + offset] : '\0';

	private void Advance()
	{
		if (IsAtEnd) return;

		if (_source[_position] == '\n')
		{
			_line++;
			_column = 1;
		}
		else
		{
			_column++;
		}

		_position++;
	}

	private CwsSyntaxException Error(string message, int line, int column)
		=> new(message, sourceName, line, column);
}