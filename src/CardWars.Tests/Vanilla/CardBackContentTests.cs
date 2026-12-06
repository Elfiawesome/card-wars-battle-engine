using CardWars.Core.Data.Tags;
using CardWars.Tests.Support;
using Xunit;

namespace CardWars.Tests.Vanilla;

public sealed class CardBackContentTests
{
	[Fact]
	public void EveryCardDefinition_HasItsTypeBack()
	{
		var root = FindRepositoryRoot();
		var cardsRoot = Path.Combine(root, "gamedata", "mods", "cardwars", "content", "battle", "cardwars", "cards");

		foreach (var path in Directory.EnumerateFiles(cardsRoot, "*.json", SearchOption.AllDirectories))
		{
			var relative = Path.GetRelativePath(cardsRoot, path).Replace('\\', '/');
			var expectedType = relative.StartsWith("heroes/", StringComparison.Ordinal)
				? "hero"
				: relative.StartsWith("spells/", StringComparison.Ordinal)
					? "spell"
					: "unit";

			var tag = TestBootstrap.DataTags.Deserialize<DataTag>(File.ReadAllText(path));
			var card = Assert.IsType<CompoundTag>(tag);
			var textures = Assert.IsType<CompoundTag>(card.Get("textures"));

			Assert.Equal(
				$"cardwars:texture/cards/card_backs/{expectedType}",
				textures.GetString("back"));
		}
	}

	[Fact]
	public void EveryCardBackAsset_Exists()
	{
		var root = FindRepositoryRoot();
		var backsRoot = Path.Combine(
			root,
			"gamedata",
			"mods",
			"cardwars",
			"content",
			"battle",
			"cardwars",
			"assets",
			"texture",
			"cards",
			"card_backs");

		foreach (var type in new[] { "hero", "spell", "unit" })
			Assert.True(File.Exists(Path.Combine(backsRoot, $"{type}.png")), $"Missing {type} card back.");
	}

	private static string FindRepositoryRoot()
	{
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "gamedata")))
			directory = directory.Parent;

		return directory?.FullName
			?? throw new InvalidOperationException("Could not locate the repository root.");
	}
}
