using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla;
using CardWars.BattleEngine.registry;
using CardWars.Core.Storage;
using CardWars.ModLoader;
using CardWars.Tests.Support;
using CardWars.Vanilla.Shared;
using Xunit;

namespace CardWars.Tests.Scripting;

public sealed class CwsContentTests
{
	[Fact]
	public void ContentBehaviour_CompilesFromCws()
	{
		var provider = new MemoryFileProvider();
		provider.AddFile("behaviours/cws_test.cws", """
			priority 4;
			on event @cardwars:test/event {
				let hp = self.hp;
				wait;
			}
			""");

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("behaviours/cws_test"),
			FilePath = new StoragePath("behaviours/cws_test.cws", provider),
			Category = ["behaviours"],
			Namespace = "cardwars"
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		Assert.IsType<CardWars.BattleEngine.Behaviour.DataDriven.ScriptBehaviour>(
			registry.Behaviours.Create(content.Id));
	}

	[Fact]
	public void ContentFunction_CompilesFromCws()
	{
		var provider = new MemoryFileProvider();
		provider.AddFile("functions/add.cws", "fn(left, right) = left + right;");

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("functions/add"),
			FilePath = new StoragePath("functions/add.cws", provider),
			Category = ["functions"],
			Namespace = "cardwars"
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		var function = registry.DataDriven.Functions.Get(content.Id);
		Assert.NotNull(function);

		var context = new CardWars.BattleEngine.Behaviour.DataDriven.Runtime.ScriptContext(
			new GameState(),
			registry.DataDriven);
		var result = function.Invoke(context, new Dictionary<string, CardWars.Core.Data.Tags.DataTag>
		{
			["left"] = new CardWars.Core.Data.Tags.IntTag(2),
			["right"] = new CardWars.Core.Data.Tags.IntTag(3)
		});
		Assert.Equal(5, Assert.IsType<CardWars.Core.Data.Tags.IntTag>(result).Value);
	}
	[Fact]
	public void ContentCondition_CompilesFromCws()
	{
		var provider = new MemoryFileProvider();
		provider.AddFile("conditions/cws_test.cws", "self.hp >= 0");

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("conditions/cws_test"),
			FilePath = new StoragePath("conditions/cws_test.cws", provider),
			Category = ["conditions"],
			Namespace = "cardwars"
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		var state = new GameState();
		var entity = TestSupport.AddEntity(state, hp: 10);
		var condition = registry.EntityConditions.Create(content.Id);

		Assert.NotNull(condition);
		Assert.True(condition.IsMet(state, entity.Id));
	}
}