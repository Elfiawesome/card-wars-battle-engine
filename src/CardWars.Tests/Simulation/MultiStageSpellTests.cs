using System;
using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.Tests.Support;
using CardWars.Vanilla.Shared;
using Xunit;

namespace CardWars.Tests.Simulation;

public sealed class MultiStageSpellTests
{
	[Fact]
	public void MultiStageSpell_ResolvesAfterAllTargetInputs()
	{
		var battle = BattleTestHarness.Create();
		var allyA = battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(-1, 0));
		var allyB = battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(0, 0));
		var enemy = battle.DrawAndPlay(battle.Player2Id, new UnitSlotPos(-1, 0));
		battle.DrawCard(battle.Player1Id, SharedIds.DeckTypes.Spell);
		var spell = battle.DrawCard(battle.Player1Id, SharedIds.DeckTypes.Spell);
		var allyASlot = battle.SlotOf(battle.Player1Id, new UnitSlotPos(-1, 0));
		var allyBSlot = battle.SlotOf(battle.Player1Id, new UnitSlotPos(0, 0));
		var enemySlot = battle.SlotOf(battle.Player2Id, new UnitSlotPos(-1, 0));

		battle.CastSpell(battle.Player1Id, spell);

		battle.Engine.HandleInput(battle.Player1Id, new SelectEntityTargetInput([allyASlot.Id, allyBSlot.Id]));
		battle.Engine.HandleInput(battle.Player1Id, new SelectEntityTargetInput([enemySlot.Id]));

		Assert.Equal(Math.Max(0, allyA.HpMax - 5), allyA.Hp);
		Assert.Equal(Math.Max(0, allyB.HpMax - 5), allyB.Hp);
		Assert.Equal(0, enemy.Hp);
		Assert.Contains(spell.Id, battle.Player1.GraveyardCardIds);
		Assert.DoesNotContain(spell.Id, battle.Player1.HandCardIds);
	}

	[Fact]
	public void MultiStageSpell_CancelLeavesSpellInHand()
	{
		var battle = BattleTestHarness.Create();
		var allyA = battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(-1, 0));
		battle.DrawCard(battle.Player1Id, SharedIds.DeckTypes.Spell);
		var spell = battle.DrawCard(battle.Player1Id, SharedIds.DeckTypes.Spell);

		battle.CastSpell(battle.Player1Id, spell);
		battle.Engine.HandleInput(battle.Player1Id, new CancelInput());

		Assert.Contains(spell.Id, battle.Player1.HandCardIds);
		Assert.DoesNotContain(spell.Id, battle.Player1.GraveyardCardIds);
		Assert.Equal(allyA.HpMax, allyA.Hp);
	}

	[Fact]
	public void MultiStageSpell_InvalidTargetDoesNotAdvance()
	{
		var battle = BattleTestHarness.Create();
		battle.DrawAndPlay(battle.Player1Id, new UnitSlotPos(-1, 0));
		battle.DrawCard(battle.Player1Id, SharedIds.DeckTypes.Spell);
		var spell = battle.DrawCard(battle.Player1Id, SharedIds.DeckTypes.Spell);
		var enemySlot = battle.SlotOf(battle.Player2Id, new UnitSlotPos(-1, 0));

		battle.CastSpell(battle.Player1Id, spell);
		battle.Engine.HandleInput(battle.Player1Id, new SelectEntityTargetInput([enemySlot.Id]));
		battle.Engine.HandleInput(battle.Player1Id, new CancelInput());

		Assert.Contains(spell.Id, battle.Player1.HandCardIds);
	}
}
