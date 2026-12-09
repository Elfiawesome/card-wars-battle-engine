using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Attacks;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla;

public sealed class CardWarsDefinitions
{
	public IExpression? DefaultUnitTargetFilter { get; set; }

	public Registry<ResourceId, CompoundTag> CardDefinitions { get; } = new();
	public Registry<ResourceId, AttackDefinition> AttackDefinitions { get; } = new();
	public Registry<ResourceId, CompoundTag> RuleDefinitions { get; } = new();
	public Registry<ResourceId, CompoundTag> AbilityTypeDefinitions { get; } = new();
	public Registry<ResourceId, CompoundTag> StatusEffectDefinitions { get; } = new();
}
