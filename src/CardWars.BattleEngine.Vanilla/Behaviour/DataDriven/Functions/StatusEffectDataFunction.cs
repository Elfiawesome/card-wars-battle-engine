using CardWars.BattleEngine.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.BattleEngine.registry;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Functions;

public sealed class StatusEffectDataFunction(BattleEngineRegistry registry) : IDataDrivenFunction
{
	public DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments)
	{
		var definitionId = arguments.Values.OfType<StringTag>().FirstOrDefault()?.Value;
		if (definitionId is null) return new NullTag();

		var id = ResourceId.Parse(definitionId);
		var preset = registry.GetExtension<CardWarsDefinitions>()?.StatusEffectDefinitions.Get(id)?.Clone();
		if (preset is null)
		{
			registry.Logger.Warn($"Unknown status effect definition [{id}]");
			return new NullTag();
		}

		preset.Set("definition_id", id.ToString());
		foreach (var (name, value) in arguments)
		{
			if (name is "arg0" or "id" or "definition_id") continue;
			preset.Set(name, value.Clone());
		}

		return preset;
	}
}