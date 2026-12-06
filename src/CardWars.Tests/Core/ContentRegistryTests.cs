using CardWars.Core.Logging;
using CardWars.Core.Registry;
using CardWars.Tests.Support;
using Xunit;

namespace CardWars.Tests.Core;

public sealed class ContentRegistryTests
{
	private static readonly ResourceId KindId = new("test", "things");
	private static readonly ResourceId EntryId = new("test", "thing");

	[Fact]
	public void TryGet_RegisteredId_ReturnsValue()
	{
		var registry = new ContentRegistry<string>(KindId, new Logger(new NullLogSink()));
		registry.Register(EntryId, "value", "C# Thing");

		Assert.True(registry.TryGet(EntryId, out var value));
		Assert.Equal("value", value);
	}

	[Fact]
	public void TryGet_UnknownId_ReturnsFalse()
	{
		var registry = new ContentRegistry<string>(KindId, new Logger(new NullLogSink()));

		Assert.False(registry.TryGet(EntryId, out _));
	}

	[Fact]
	public void Register_NewId_DoesNotLog()
	{
		var sink = new RecordingLogSink();
		var registry = new ContentRegistry<string>(KindId, new Logger(sink));

		registry.Register(EntryId, "value", "C# Thing");

		Assert.Empty(sink.Entries);
	}

	[Fact]
	public void Register_SameIdTwice_LastWinsAndLogsBothOrigins()
	{
		var sink = new RecordingLogSink();
		var registry = new ContentRegistry<string>(KindId, new Logger(sink));

		registry.Register(EntryId, "first", "C# Thing");
		registry.Register(EntryId, "second", "mods/a/thing.json");

		Assert.True(registry.TryGet(EntryId, out var value));
		Assert.Equal("second", value);
		var replacement = Assert.Single(sink.At(LogLevel.Info));
		Assert.Contains("C# Thing", replacement.Message);
		Assert.Contains("mods/a/thing.json", replacement.Message);
	}
}
