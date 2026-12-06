using CardWars.Core.Data.Tags;
using CardWars.Core.Logging;
using CardWars.Core.Registry;
using CardWars.Tests.Support;
using Xunit;

namespace CardWars.Tests.Core;

public sealed class ContentKindTests
{
	private static readonly ResourceId KindId = new("test", "things");
	private static readonly ResourceId EntryId = new("test", "thing");
	private const string ValueKey = "value";

	[Fact]
	public void TryResolve_Resource_ReturnsRegisteredEntry()
	{
		var kind = CreateKind(new RecordingLogSink());
		kind.Entries.Register(EntryId, "registered", "C# Thing");

		Assert.True(kind.TryResolve(new ContentPointer(Resource: EntryId), out var value));
		Assert.Equal("registered", value);
	}

	[Fact]
	public void TryResolve_UnknownResource_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);

		Assert.False(kind.TryResolve(new ContentPointer(Resource: EntryId), out _));
		Assert.Contains(EntryId.ToString(), Assert.Single(sink.At(LogLevel.Error)).Message);
	}

	[Fact]
	public void TryResolve_Definition_ParsesOncePerTag()
	{
		var parses = 0;
		var kind = new ContentKind<string>(KindId, "things", new Logger(new NullLogSink()))
		{
			FromDefinition = tag =>
			{
				parses++;
				return tag.GetString(ValueKey);
			}
		};
		var pointer = new ContentPointer(Definition: new CompoundTag().Set(ValueKey, "inline"));

		Assert.True(kind.TryResolve(pointer, out var first));
		Assert.True(kind.TryResolve(pointer, out var second));

		Assert.Equal("inline", first);
		Assert.Equal("inline", second);
		Assert.Equal(1, parses);
	}

	[Fact]
	public void TryResolve_Script_CompilesOncePerSource()
	{
		var compiles = 0;
		var kind = new ContentKind<string>(KindId, "things", new Logger(new NullLogSink()))
		{
			FromScript = source =>
			{
				compiles++;
				Assert.Null(source.ContentId);
				return source.Text.ToUpperInvariant();
			}
		};

		Assert.True(kind.TryResolve(new ContentPointer(Script: "a and b"), out var first));
		Assert.True(kind.TryResolve(new ContentPointer(Script: "a and b"), out var second));

		Assert.Equal("A AND B", first);
		Assert.Equal("A AND B", second);
		Assert.Equal(1, compiles);
	}

	[Fact]
	public void TryResolve_KindWithoutDefinitionForm_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = new ContentKind<string>(KindId, "things", new Logger(sink));

		Assert.False(kind.TryResolve(new ContentPointer(Definition: new CompoundTag()), out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Fact]
	public void TryResolve_KindWithoutScriptForm_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);

		Assert.False(kind.TryResolve(new ContentPointer(Script: "a"), out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Fact]
	public void TryResolve_ParserThrows_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = new ContentKind<string>(KindId, "things", new Logger(sink))
		{
			FromDefinition = _ => throw new InvalidOperationException("bad definition")
		};

		Assert.False(kind.TryResolve(new ContentPointer(Definition: new CompoundTag()), out _));
		Assert.Contains("bad definition", Assert.Single(sink.At(LogLevel.Error)).Message);
	}

	[Fact]
	public void TryResolve_NoFieldSet_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);

		Assert.False(kind.TryResolve(new ContentPointer(), out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Fact]
	public void TryResolve_MoreThanOneFieldSet_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);
		kind.Entries.Register(EntryId, "registered", "C# Thing");

		Assert.False(kind.TryResolve(new ContentPointer(Resource: EntryId, Definition: new CompoundTag()), out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	private static ContentKind<string> CreateKind(RecordingLogSink sink)
		=> new(KindId, "things", new Logger(sink))
		{
			FromDefinition = tag => tag.GetString(ValueKey)
		};
}
