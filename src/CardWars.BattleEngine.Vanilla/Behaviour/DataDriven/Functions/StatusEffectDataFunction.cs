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
		var id = arguments.Values.OfType<StringTag>().FirstOrDefault()?.Value;
		if (id is null) return new NullTag();

		var definitionId = ResourceId.Parse(id);
		var preset = registry.GetExtension<CardWarsDefinitions>()?.StatusEffectDefinitions.Get(definitionId)?.Clone();
		if (preset is null)
		{
			registry.Logger.Warn($"Unknown status effect definition [{definitionId}]");
			return new NullTag();
		}

		if (preset.GetCompound("data") is { } defaults)
		{
			preset.Remove("data");
			preset.Merge(defaults);
		}

		preset.Set("definition_id", definitionId.ToString());
		return preset;
	}
}