using CardWars.BattleEngine.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Functions;

public sealed class AbilityReadyFunction : IDataDrivenFunction
{
	public DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments)
	{
		var values = arguments.Values.ToList();
		if (values.Count < 2) return new BoolTag(false);

		var cardId = ToEntityId(values[0]);
		var index = values[1] is IntTag intTag ? intTag.Value : -1;
		if (cardId.IsNone || index < 0) return new BoolTag(false);
		if (context.State.Get<GenericCard>(cardId) is not { } card) return new BoolTag(false);
		if (card.Data.GetList("abilities")?.Items.ElementAtOrDefault(index) is not CompoundTag ability) return new BoolTag(false);

		return new BoolTag(ability.GetInt("cooldown") >= ability.GetInt("cooldown_max"));
	}

	private static EntityId ToEntityId(DataTag value) => value switch
	{
		GuidTag guid => new EntityId(guid.Value),
		StringTag text when Guid.TryParse(text.Value, out var guid) => new EntityId(guid),
		_ => EntityId.None
	};
}