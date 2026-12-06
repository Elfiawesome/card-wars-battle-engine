using CardWars.Core.Logging;

namespace CardWars.Tests.Support;

internal sealed class RecordingLogSink : ILogSink
{
	public List<LogEntry> Entries { get; } = [];

	public void Write(LogEntry entry) => Entries.Add(entry);

	public IEnumerable<LogEntry> At(LogLevel level) => Entries.Where(entry => entry.Level == level);
}
