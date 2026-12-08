namespace CardWars.BattleEngine.Vanilla.Cws;

public sealed class CwsSyntaxException(
	string message,
	string sourceName,
	int line,
	int column) : Exception($"{sourceName}:{line}:{column}: {message}")
{
	public string SourceName { get; } = sourceName;
	public int Line { get; } = line;
	public int Column { get; } = column;
}