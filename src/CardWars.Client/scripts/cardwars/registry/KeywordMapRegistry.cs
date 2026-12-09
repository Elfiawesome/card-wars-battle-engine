using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CardWars.Client.scripts.core;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.Client.scripts.cardwars.registry;

public class KeywordMapRegistry : Registry<ResourceId, KeywordDefinition>
{
	private static readonly Regex TokenRegex = new(@"\{([^{}]+)\}", RegexOptions.Compiled);

	public string Parse(
		string text,
		IReadOnlyDictionary<string, DataTag>? values = null,
		ClientRegistry? clientRegistry = null)
	{
		if (string.IsNullOrEmpty(text)) return text;

		return TokenRegex.Replace(text, match =>
			ResolveToken(match.Groups[1].Value, values, clientRegistry) ?? match.Value);
	}

	private string? ResolveToken(
		string raw,
		IReadOnlyDictionary<string, DataTag>? values,
		ClientRegistry? clientRegistry)
	{
		var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 0) return null;

		var key = parts[0];
		var arguments = ParseArguments(parts.Skip(1));

		if (values is not null && values.TryGetValue(key, out var value))
			return FormatValue(value);

		if (!key.Contains(':')) return null;

		var id = ResourceId.Parse(key);
		if (Get(id) is { } definition)
			return RenderTemplate(definition.Template, arguments, values);

		var runtime = clientRegistry?.GetExtension<BattleClientRuntime>();
		if (runtime?.Definitions?.StatusEffectDefinitions.Get(id) is { } status)
		{
			var name = status.GetString("name");
			var color = status.GetString("color", "#ffffff");
			return $"[panel modulate={color}][margin=2] {name} [/margin][/panel]";
		}

		return null;
	}

	private static string RenderTemplate(
		string template,
		IReadOnlyDictionary<string, string> arguments,
		IReadOnlyDictionary<string, DataTag>? values)
	{
		return TokenRegex.Replace(template, match =>
		{
			var key = match.Groups[1].Value.Trim();
			if (arguments.TryGetValue(key, out var argument)) return argument;
			if (values is not null && values.TryGetValue(key, out var value)) return FormatValue(value);
			return match.Value;
		});
	}

	private static Dictionary<string, string> ParseArguments(IEnumerable<string> parts)
	{
		var result = new Dictionary<string, string>();
		foreach (var part in parts)
		{
			var separator = part.IndexOf('=');
			if (separator <= 0) continue;
			result[part[..separator]] = part[(separator + 1)..];
		}
		return result;
	}

	private static string FormatValue(DataTag value) => value switch
	{
		IntTag intTag => intTag.Value.ToString(),
		FloatTag floatTag => floatTag.Value.ToString(),
		StringTag stringTag => stringTag.Value,
		BoolTag boolTag => boolTag.Value.ToString(),
		GuidTag guidTag => guidTag.Value.ToString(),
		NullTag => "",
		_ => value.ToString() ?? ""
	};
}