using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.registry;
using CardWars.BattleEngine.Rules;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Rules;

public sealed class HeroLoseConditionEvaluator(BattleEngineRegistry registry)
{
	public bool IsDefeated(GameState state, GenericCard hero)
	{
		var pointer = GetPointer(hero);
		IEntityCondition? entityCondition = null;

		// C#
		if (pointer.Resource is { } resourceId)
		{
			entityCondition = registry.EntityConditions.Create(resourceId);
		}

		// Data driven
		if (pointer.Definition is { } definition)
		{
			IExpression conditionExpression;
			try
			{
				conditionExpression = registry.DataTags.FromTag<IExpression>(definition);
				entityCondition = new ExpressionCondition(conditionExpression, registry.DataDriven);
			}
			catch (Exception ex)
			{
				registry.Logger.Warn($"Could not parse lose_condition for hero [{hero.Id}]: {ex.Message}");
			}
		}

		if (entityCondition is not null)
			return entityCondition.IsMet(state, hero.Id);
		else
			return UseDefault(state, hero);
	}

	private bool UseDefault(GameState state, GenericCard hero)
	{
		var condition = registry.EntityConditions.Create(HeroHrtLoseCondition.Id);
		return condition?.IsMet(state, hero.Id) ?? hero.Hrt <= 0;
	}

	private ContentPointer GetPointer(GenericCard hero)
	{
		if (hero.Data.Get("lose_condition") is not CompoundTag pointerTag)
			return new ContentPointer(Resource: HeroHrtLoseCondition.Id);

		try
		{
			return registry.DataTags.FromTag<ContentPointer>(pointerTag);
		}
		catch (Exception ex)
		{
			registry.Logger.Warn($"Could not parse lose_condition for hero [{hero.Id}]: {ex.Message}");
			return new ContentPointer(Resource: HeroHrtLoseCondition.Id);
		}
	}
}
