using CardWars.BattleEngine.Behaviour.DataDriven.Functions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.BattleEngine.State;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Functions;

public sealed class NewEntityIdFunction : IDataDrivenFunction
{
	public DataTag Invoke(ScriptContext context, IReadOnlyDictionary<string, DataTag> arguments)
		=> new GuidTag(EntityId.New().Value);
}