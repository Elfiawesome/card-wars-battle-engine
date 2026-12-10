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
		ClientRegistry? clientRegistry = null,
		bool showVariables = false)
	{
		if (string.IsNullOrEmpty(text)) return text;

		var variableLabels = new Dictionary<string, string>();
		var nextVariable = 0;
		string FormatVariable(string key)
		{
			if (!variableLabels.TryGetValue(key, out var label))
			{
				label = VariableLabel(nextVariable++);
				variableLabels[key] = label;
			}
			return VariablePanel(label);
		}

		return TokenRegex.Replace(text, match =>
			ResolveToken(match.Groups[1].Value, values, clientRegistry, showVariables ? FormatVariable : null) ?? match.Value);
	}

	public IReadOnlyList<KeywordReference> GetReferences(string text)
	{
		List<KeywordReference> references = [];
		if (string.IsNullOrEmpty(text)) return references;

		foreach (Match match in TokenRegex.Matches(text))
		{
			var parts = match.Groups[1].Value.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (parts.Length == 0 || !parts[0].Contains(':')) continue;

			references.Add(new KeywordReference(
				ResourceId.Parse(parts[0]),
				ParseArguments(parts.Skip(1))));
		}

		return references;
	}

	private string? ResolveToken(
		string raw,
		IReadOnlyDictionary<string, DataTag>? values,
		ClientRegistry? clientRegistry,
		Func<string, string>? formatVariable)
	{
		var parts = raw.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
		if (parts.Length == 0) return null;

		var key = parts[0];
		var arguments = ParseArguments(parts.Skip(1));

		if (values is not null && values.TryGetValue(key, out var value))
			return FormatValue(value);

		if (!key.Contains(':'))
			return formatVariable?.Invoke(key);

		var id = ResourceId.Parse(key);
		if (Get(id) is { } definition)
			return RenderTemplate(definition.Template, arguments, values, formatVariable);

		var runtime = clientRegistry?.GetExtension<BattleClientRuntime>();
		if (runtime?.Definitions?.StatusEffectDefinitions.Get(id) is { } status)
		{
			var name = status.GetString("name");
			var color = status.GetString("color", "#ffffff");
			var texture = status.GetString("texture");
			var icon = string.IsNullOrWhiteSpace(texture) ? "" : $"[icon={texture}]";
			return $"[panel modulate={color}][margin=2] {icon} {name} [/margin][/panel]";
		}

		return null;
	}

	private static string RenderTemplate(
		string template,
		IReadOnlyDictionary<string, string> arguments,
		IReadOnlyDictionary<string, DataTag>? values,
		Func<string, string>? formatVariable)
	{
		return TokenRegex.Replace(template, match =>
		{
			var key = match.Groups[1].Value.Trim();
			if (arguments.TryGetValue(key, out var argument)) return argument;
			if (values is not null && values.TryGetValue(key, out var value)) return FormatValue(value);
			return formatVariable?.Invoke(key) ?? match.Value;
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

	private static string VariablePanel(string label)
		=> $"[panel modulate=#1f2937][margin=2] {label} [/margin][/panel]";

	private static string VariableLabel(int index)
		=> index switch
		{
			0 => "X",
			1 => "Y",
			2 => "Z",
			_ => $"V{index + 1}"
		};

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