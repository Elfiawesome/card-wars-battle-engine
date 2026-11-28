using CardWars.Vanilla.Shared;
using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla.Targeting;
using CardWars.Core.Data.Tags;

namespace CardWars.Tests.Support;

internal static class TestTargetFilters
{
	public static IExpression CreateUnitTargetFilter()
	{
		var candidate = new VariableExpression(TargetBindings.Candidate);
		var card = new VariableExpression(TargetBindings.Card);
		var state = new VariableExpression(ScriptBindings.State);

		var isUnitSlot = new IsEntityTypeExpression(
			candidate,
			CardWarsIds.Vanilla("battle/entity/unit_slot"));

		var isEmpty = new EqualsExpression(
			new MemberExpression(candidate, "holding_card_id"),
			new LiteralExpression(new NullTag()));

		var ownerPlayer = new IndexExpression(
			state,
			new MemberExpression(card, "owner_player_id"));
		var ownerBattlefield = new IndexExpression(
			new MemberExpression(ownerPlayer, "battlefield_ids"),
			new LiteralExpression(new IntTag(0)));
		var sameOwner = new EqualsExpression(
			new MemberExpression(candidate, "owner_battlefield_id"),
			ownerBattlefield);

		return new AndExpression(new AndExpression(isUnitSlot, isEmpty), sameOwner);
	}

	public static IExpression CreateFriendlyUnitSpellTargetFilter()
	{
		var candidate = new VariableExpression(TargetBindings.Candidate);
		var player = new VariableExpression(TargetBindings.Player);

		var isUnitSlot = new IsEntityTypeExpression(
			candidate,
			CardWarsIds.Vanilla("battle/entity/unit_slot"));
		var isOccupied = new NotEqualsExpression(
			new MemberExpression(candidate, "holding_card_id"),
			new LiteralExpression(new NullTag()));
		var ownerBattlefield = new IndexExpression(
			new MemberExpression(player, "battlefield_ids"),
			new LiteralExpression(new IntTag(0)));
		var isFriendly = new EqualsExpression(
			new MemberExpression(candidate, "owner_battlefield_id"),
			ownerBattlefield);

		return new AndExpression(new AndExpression(isUnitSlot, isOccupied), isFriendly);
	}
}
