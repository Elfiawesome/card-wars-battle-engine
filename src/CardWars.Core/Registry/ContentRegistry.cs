using System.Diagnostics.CodeAnalysis;
using CardWars.Core.Logging;

namespace CardWars.Core.Registry;

// Entries of one content kind, from C# or content files. The last registration for an id wins.
public sealed class ContentRegistry<T>(ResourceId kindId, Logger logger)
	where T : notnull
{
	private readonly Dictionary<ResourceId, Entry> _entries = [];

	// Origin describes where the entry came from (a C# type or a file path) for override logs.
	public void Register(ResourceId id, T value, string origin)
	{
		if (_entries.TryGetValue(id, out var previous))
			logger.Info($"{kindId} [{id}] from {origin} replaces {previous.Origin}");

		_entries[id] = new Entry(value, origin);
	}

	public bool TryGet(ResourceId id, [MaybeNullWhen(false)] out T value)
	{
		if (_entries.TryGetValue(id, out var entry))
		{
			value = entry.Value;
			return true;
		}

		value = default;
		return false;
	}

	private readonly record struct Entry(T Value, string Origin);
}
