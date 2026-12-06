using System.Diagnostics.CodeAnalysis;
using CardWars.Core.Data.Tags;
using CardWars.Core.Logging;

namespace CardWars.Core.Registry;

// A named category of content with its own registry and the parsers for its inline and file sources.
public sealed class ContentKind<T>(ResourceId id, string folder, Logger logger)
	where T : notnull
{
	// Keyed by source text, so equal text always compiles to an equal result.
	private readonly Dictionary<string, T> _scriptCache = [];

	public ResourceId Id { get; } = id;
	public string Folder { get; } = folder;
	public ContentRegistry<T> Entries { get; } = new(id, logger);

	// Parses inline "definition" pointers and .json files. Null means the kind has no data form.
	public Func<CompoundTag, T>? FromDefinition { get; init; }

	// Compiles inline "script" pointers and .cws files. Null means the kind has no script form.
	public Func<ScriptSource, T>? FromScript { get; init; }

	// Owner describes where the pointer lives (e.g. "card [id] target_filter") for error messages.
	public bool TryResolve(ContentPointer pointer, string owner, [MaybeNullWhen(false)] out T value)
	{
		switch (pointer)
		{
			case { Resource: { } resourceId, Definition: null, Script: null }:
				if (Entries.TryGet(resourceId, out value)) return true;
				logger.Error($"{owner}: unknown {Id} [{resourceId}]");
				return false;

			case { Resource: null, Definition: { } definition, Script: null }:
				return TryResolveDefinition(definition, owner, out value);

			case { Resource: null, Definition: null, Script: { } script }:
				return TryResolveScript(new ScriptSource(owner, script), out value);

			default:
				logger.Error($"{owner}: {Id} pointer must set exactly one of resource, definition or script");
				value = default;
				return false;
		}
	}

	private bool TryResolveDefinition(CompoundTag definition, string owner, [MaybeNullWhen(false)] out T value)
	{
		if (FromDefinition is not { } parse)
		{
			logger.Error($"{owner}: {Id} does not support inline definitions");
			value = default;
			return false;
		}

		try
		{
			value = parse(definition);
			return true;
		}
		catch (Exception ex)
		{
			logger.Error($"{owner}: could not parse {Id} definition: {ex.Message}");
			value = default;
			return false;
		}
	}

	private bool TryResolveScript(ScriptSource source, [MaybeNullWhen(false)] out T value)
	{
		if (_scriptCache.TryGetValue(source.Text, out value)) return true;

		if (FromScript is not { } compile)
		{
			logger.Error($"{source.Origin}: {Id} does not support scripts");
			value = default;
			return false;
		}

		try
		{
			value = compile(source);
		}
		catch (Exception ex)
		{
			logger.Error($"{source.Origin}: could not compile {Id} script: {ex.Message}");
			value = default;
			return false;
		}

		_scriptCache[source.Text] = value;
		return true;
	}
}
