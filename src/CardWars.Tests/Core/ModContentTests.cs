using CardWars.Core.Storage;
using CardWars.Tests.Support;
using Xunit;

namespace CardWars.Tests.Core;

public sealed class ModContentTests
{
	[Fact]
	public void GetContent_ReturnsDataAndAssetsForRequestedRoots()
	{
		var provider = new MemoryFileProvider();
		provider.AddFile("mods/test/mod.json", """{"id":"test"}""");
		provider.AddFile("mods/test/content/server/test/worlds/city.json", "{}");
		provider.AddFile("mods/test/content/client/test/config.json", "{}");
		provider.AddFile("mods/test/content/battle/test/cards/units/hero.json", "{}");
		provider.AddFile("mods/test/content/battle/test/assets/texture/cards/hero.png", "image");

		var loader = new CardWars.ModLoader.ModRepository([new StoragePath("mods/test", provider)], TestBootstrap.DataTags, TestBootstrap.Logger);
		loader.Setup();

		var server = loader.GetContent("server");
		Assert.Equal("test:worlds/city", Assert.Single(server.Data).Id.ToString());

		var client = loader.GetContent("client");
		Assert.Equal("test:config", Assert.Single(client.Data).Id.ToString());

		var battle = loader.GetContent("battle", "assets");
		var battleData = Assert.Single(battle.Data);
		Assert.Equal("test:cards/units/hero", battleData.Id.ToString());
		Assert.Equal("test", battleData.Namespace);
		Assert.Equal("test", battleData.SourceModId);
		Assert.Equal(["cards", "units"], battleData.Category);

		var battleAsset = Assert.Single(battle.Assets);
		Assert.Equal("test:texture/cards/hero", battleAsset.Id.ToString());
	}

	[Fact]
	public void GetContent_ThrowsForDuplicateIdWithinOneMod()
	{
		var provider = new MemoryFileProvider();
		provider.AddFile("mods/test/mod.json", """{"id":"test","content_paths":["content","content2"]}""");
		provider.AddFile("mods/test/content/server/test/worlds/city.json", "{}");
		provider.AddFile("mods/test/content2/server/test/worlds/city.json", "{}");

		var loader = new CardWars.ModLoader.ModRepository([new StoragePath("mods/test", provider)], TestBootstrap.DataTags, TestBootstrap.Logger);
		loader.Setup();

		Assert.Throws<InvalidOperationException>(() => loader.GetContent("server"));
	}

	[Fact]
	public void GetContent_UsesLoadOrderForOverrides()
	{
		var provider = new MemoryFileProvider();
		provider.AddFile("mods/base/mod.json", """{"id":"base"}""");
		provider.AddFile("mods/dependent/mod.json", """{"id":"dependent","load_after":["base"]}""");
		provider.AddFile("mods/base/content/server/test/worlds/city.json", "{}");
		provider.AddFile("mods/dependent/content/server/test/worlds/city.json", "{}");

		var loader = new CardWars.ModLoader.ModRepository(
		[
			new StoragePath("mods/base", provider),
			new StoragePath("mods/dependent", provider)
		], TestBootstrap.DataTags, TestBootstrap.Logger);
		loader.Setup();

		var server = loader.GetContent("server");
		Assert.Collection(
			server.Data,
			entry => Assert.Equal("base", entry.SourceModId),
			entry => Assert.Equal("dependent", entry.SourceModId));
		Assert.All(server.Data, entry => Assert.Equal("test:worlds/city", entry.Id.ToString()));
	}
}
