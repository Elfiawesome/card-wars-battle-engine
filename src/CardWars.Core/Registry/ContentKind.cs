using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using CardWars.Core.Data.Tags;
using CardWars.Core.Logging;

namespace CardWars.Core.Registry;

// A named category of content with its own registry and the parsers for its inline and file sources.
public sealed class ContentKind<T>(ResourceId id, string folder, Logger logger)
	where T : notnull
{
	private readonly ConditionalWeakTable<CompoundTag, CachedValue> _definitionCache = new();
	private readonly Dictionary<string, T> _scriptCache = [];

	public ResourceId Id { get; } = id;
	public string Folder { get; } = folder;
	public ContentRegistry<T> Entries { get; } = new(id, logger);

	// Parses inline "definition" pointers and .json files. Null means the kind has no data form.
	public Func<CompoundTag, T>? FromDefinition { get; init; }

	// Compiles inline "script" pointers and .cws files. Null means the kind has no script form.
	public Func<ScriptSource, T>? FromScript { get; init; }

	public bool TryResolve(ContentPointer pointer, [MaybeNullWhen(false)] out T value)
	{
		switch (pointer)
		{
			case { Resource: { } resourceId, Definition: null, Script: null }:
				if (Entries.TryGet(resourceId, out value)) return true;
				logger.Error($"Unknown {Id} [{resourceId}]");
				return false;

			case { Resource: null, Definition: { } definition, Script: null }:
				return TryResolveDefinition(definition, out value);

			case { Resource: null, Definition: null, Script: { } script }:
				return TryResolveScript(script, out value);

			default:
				logger.Error($"{Id} pointer must set exactly one of resource, definition or script");
				value = default;
				return false;
		}
	}

	private bool TryResolveDefinition(CompoundTag definition, [MaybeNullWhen(false)] out T value)
	{
		if (_definitionCache.TryGetValue(definition, out var cached))
		{
			value = cached.Value;
			return true;
		}

		if (FromDefinition is not { } parse)
		{
			logger.Error($"{Id} does not support inline definitions");
			value = default;
			return false;
		}

		try
		{
			value = parse(definition);
		}
		catch (Exception ex)
		{
			logger.Error($"Could not parse {Id} definition: {ex.Message}");
			value = default;
			return false;
		}

		_definitionCache.AddOrUpdate(definition, new CachedValue(value));
		return true;
	}

	private bool TryResolveScript(string script, [MaybeNullWhen(false)] out T value)
	{
		if (_scriptCache.TryGetValue(script, out value)) return true;

		if (FromScript is not { } compile)
		{
			logger.Error($"{Id} does not support scripts");
			value = default;
			return false;
		}

		try
		{
			value = compile(new ScriptSource(null, script));
		}
		catch (Exception ex)
		{
			logger.Error($"Could not compile {Id} script: {ex.Message}");
			value = default;
			return false;
		}

		_scriptCache[script] = value;
		return true;
	}

	// ConditionalWeakTable needs a reference type value.
	private sealed class CachedValue(T value)
	{
		public T Value { get; } = value;
	}
}
