using CardWars.BattleEngine.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Functions;

public sealed class HasStatusFromFunction : IDataDrivenFunction
{
	public DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments)
	{
		var values = arguments.Values.ToList();
		if (values.Count < 3) return new BoolTag(false);

		var targetId = ToEntityId(values[0]);
		var definitionId = values[1] is StringTag definition ? definition.Value : "";
		var sourceId = ToEntityId(values[2]);
		if (targetId.IsNone || sourceId.IsNone || string.IsNullOrWhiteSpace(definitionId)) return new BoolTag(false);
		if (context.State.Get<GenericCard>(targetId) is not { } card) return new BoolTag(false);

		foreach (var statusId in card.StatusEffectIds)
		{
			if (context.State.Get<StatusEffect>(statusId) is not { } status) continue;
			if (status.Data.GetString("definition_id") != definitionId) continue;
			if (status.Data.GetGuid("source_card_id") == sourceId.Value) return new BoolTag(true);
		}

		return new BoolTag(false);
	}

	private static EntityId ToEntityId(DataTag value) => value switch
	{
		GuidTag guid => new EntityId(guid.Value),
		StringTag text when Guid.TryParse(text.Value, out var guid) => new EntityId(guid),
		_ => EntityId.None
	};
}