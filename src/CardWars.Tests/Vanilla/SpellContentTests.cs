using System;
using System.IO;
using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.Core.Data.Tags;
using CardWars.Tests.Support;
using Xunit;

namespace CardWars.Tests.Vanilla;

public sealed class SpellContentTests
{
	[Fact]
	public void BandageDefinition_ParsesTargetFilter()
	{
		var root = FindRepositoryRoot();
		var path = Path.Combine(root, "gamedata", "mods", "cardwars", "content", "battle", "cards", "spells", "bandage.json");
		var tag = TestBootstrap.DataTags.Deserialize<DataTag>(File.ReadAllText(path));

		var compound = Assert.IsType<CompoundTag>(tag);
		Assert.Equal("Bandage", compound.GetString("name"));
		Assert.True(compound.Has("target_filter"));

		var filter = Assert.IsType<CompoundTag>(compound.Get("target_filter"));
		Assert.NotNull(TestBootstrap.DataTags.FromTag<IExpression>(filter));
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
