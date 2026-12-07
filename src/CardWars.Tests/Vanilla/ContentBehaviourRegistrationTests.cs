using CardWars.BattleEngine.Behaviour.DataDriven;
using CardWars.BattleEngine.registry;
using CardWars.BattleEngine.Vanilla;
using CardWars.Core.Data.Tags;
using CardWars.ModLoader;
using CardWars.Vanilla.Shared;
using CardWars.Tests.Support;
using Xunit;

namespace CardWars.Tests.Vanilla;

public sealed class ContentBehaviourRegistrationTests
{
	[Fact]
	public void ContentBehaviour_RegistersThroughExistingBehaviourRegistry()
	{
		var provider = new MemoryFileProvider();
		var definition = new BehaviourDefinition();
		var json = TestBootstrap.DataTags.Serialize(TestBootstrap.DataTags.ToTag(definition));
		provider.AddFile("behaviours/test.json", json);

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("behaviours/test"),
			FilePath = new CardWars.Core.Storage.StoragePath("behaviours/test.json", provider),
			Category = ["behaviours"],
			SourceModId = "test",
			LoadOrder = 1
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		Assert.IsType<ScriptBehaviour>(registry.Behaviours.Create(content.Id));
	}

	[Fact]
	public void ContentBehaviour_OverridesEarlierCSharpBehaviourByRegistrationOrder()
	{
		var provider = new MemoryFileProvider();
		var definition = new BehaviourDefinition();
		var json = TestBootstrap.DataTags.Serialize(TestBootstrap.DataTags.ToTag(definition));
		provider.AddFile("behaviours/test_ability.json", json);

		var content = new ModContentResult
		{
			Id = CardWarsIds.Vanilla("test_ability"),
			FilePath = new CardWars.Core.Storage.StoragePath("behaviours/test_ability.json", provider),
			Category = ["behaviours"],
			SourceModId = "test",
			LoadOrder = 1
		};

		var registry = new BattleEngineRegistry(TestBootstrap.DataTags, TestBootstrap.Logger);
		new VanillaMod().OnLoad(registry, [content]);

		Assert.IsType<ScriptBehaviour>(registry.Behaviours.Create(content.Id));
	}
}