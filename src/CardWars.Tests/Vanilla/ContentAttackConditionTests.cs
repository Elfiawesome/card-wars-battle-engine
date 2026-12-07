using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Attacks;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.registry;
using CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Vanilla;
using CardWars.Core.Data.Tags;
using CardWars.Core.Storage;
using CardWars.ModLoader;
using CardWars.Tests.Support;
using CardWars.Vanilla.Shared;
using Xunit;

namespace CardWars.Tests.Vanilla;

public sealed class ContentAttackConditionTests
{
	[Fact]
	public void ContentAttack_RegistersTypedDefinitionAndResolvesPointer()
	{
		var provider = new MemoryFileProvider();
		var definition = new AttackDefinition(
		[
			new AttackPattern(
				AttackPatternType.Cell,
				new UnitSlotPos(1, 0),
				new AttackDamageSpec(1f, 4))
		], CardWarsIds.Vanilla("texture/icon/attacks/content"), "Content Attack", 2, true);
		var json = TestBootstrap.DataTags.Serialize(TestBootstrap.DataTags.ToTag(definition));
		provider.AddFile("attacks/content.json", json);

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("attacks/content"),
			FilePath = new StoragePath("attacks/content.json", provider),
			Category = ["attacks"]
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		var registered = TestSupport.Definitions(registry).AttackDefinitions.Get(content.Id);
		Assert.NotNull(registered);
		Assert.Equal("Content Attack", registered.Name);

		var card = new GenericCard(EntityId.New())
		{
			Data = new CompoundTag().Set("sp_atks", new ListTag()
				.Add(TestSupport.AttackPointer(content.Id)))
		};

		var attack = new AttackResolver(registry).Resolve(card);
		Assert.True(attack.IsSpAtk);
		Assert.Equal("Content Attack", attack.Definition.Name);
		Assert.Equal(2, attack.Definition.ChargeCost);
	}

	[Fact]
	public void ContentCondition_RegistersThroughExistingEntityConditionRegistry()
	{
		var provider = new MemoryFileProvider();
		var json = TestBootstrap.DataTags.Serialize(TestBootstrap.DataTags.ToTag(
			new LiteralExpression(new BoolTag(true))));
		provider.AddFile("conditions/always_true.json", json);

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("conditions/always_true"),
			FilePath = new StoragePath("conditions/always_true.json", provider),
			Category = ["conditions"]
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		var state = new GameState();
		var entity = TestSupport.AddEntity(state);
		var condition = registry.EntityConditions.Create(content.Id);

		Assert.NotNull(condition);
		Assert.True(condition.IsMet(state, entity.Id));
	}
}