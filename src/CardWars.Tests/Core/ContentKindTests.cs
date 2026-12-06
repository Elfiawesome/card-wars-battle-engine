using CardWars.Core.Data;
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
	private const string Folder = "things";
	private const string Owner = "card [test] slot";
	private const string ValueKey = "value";

	[Fact]
	public void TryResolve_Resource_ReturnsRegisteredEntry()
	{
		var kind = CreateKind(new RecordingLogSink());
		kind.Entries.Register(EntryId, "registered", "C# Thing");

		Assert.True(kind.TryResolve(new ContentPointer(Resource: EntryId), Owner, out var value));
		Assert.Equal("registered", value);
	}

	[Fact]
	public void TryResolve_Resource_SeesLaterRegistration()
	{
		var kind = CreateKind(new RecordingLogSink());
		var pointer = new ContentPointer(Resource: EntryId);
		kind.Entries.Register(EntryId, "first", "C# Thing");
		kind.TryResolve(pointer, Owner, out _);

		kind.Entries.Register(EntryId, "second", "mods/a/thing.json");

		Assert.True(kind.TryResolve(pointer, Owner, out var value));
		Assert.Equal("second", value);
	}

	[Fact]
	public void TryResolve_UnknownResource_ReturnsFalseAndLogsErrorWithOwner()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);

		Assert.False(kind.TryResolve(new ContentPointer(Resource: EntryId), Owner, out _));
		var error = Assert.Single(sink.At(LogLevel.Error)).Message;
		Assert.Contains(EntryId.ToString(), error);
		Assert.Contains(Owner, error);
	}

	[Fact]
	public void TryResolve_Definition_ReturnsParsedValue()
	{
		var kind = CreateKind(new RecordingLogSink());
		var pointer = new ContentPointer(Definition: new CompoundTag().Set(ValueKey, "inline"));

		Assert.True(kind.TryResolve(pointer, Owner, out var value));
		Assert.Equal("inline", value);
	}

	[Fact]
	public void TryResolve_Script_CompilesOncePerSourceText()
	{
		var compiles = 0;
		var kind = new ContentKind<string>(KindId, Folder, new Logger(new NullLogSink()))
		{
			FromScript = source =>
			{
				compiles++;
				Assert.Equal(Owner, source.Origin);
				return source.Text.ToUpperInvariant();
			}
		};
		var context = new DataTagContext("test");
		var tag = context.ToTag(new ContentPointer(Script: "a and b"));

		// Each read from tag data produces a fresh pointer, as card data does at runtime.
		Assert.True(kind.TryResolve(context.FromTag<ContentPointer>(tag), Owner, out var first));
		Assert.True(kind.TryResolve(context.FromTag<ContentPointer>(tag), Owner, out var second));

		Assert.Equal("A AND B", first);
		Assert.Equal("A AND B", second);
		Assert.Equal(1, compiles);
	}

	[Fact]
	public void TryResolve_KindWithoutDefinitionForm_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = new ContentKind<string>(KindId, Folder, new Logger(sink));

		Assert.False(kind.TryResolve(new ContentPointer(Definition: new CompoundTag()), Owner, out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Fact]
	public void TryResolve_KindWithoutScriptForm_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);

		Assert.False(kind.TryResolve(new ContentPointer(Script: "a"), Owner, out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Fact]
	public void TryResolve_DefinitionParserThrows_ReturnsFalseEachTime()
	{
		var sink = new RecordingLogSink();
		var kind = new ContentKind<string>(KindId, Folder, new Logger(sink))
		{
			FromDefinition = _ => throw new InvalidOperationException("bad definition")
		};
		var pointer = new ContentPointer(Definition: new CompoundTag());

		Assert.False(kind.TryResolve(pointer, Owner, out _));
		Assert.False(kind.TryResolve(pointer, Owner, out _));

		Assert.Equal(2, sink.At(LogLevel.Error).Count(entry => entry.Message.Contains("bad definition")));
	}

	[Fact]
	public void TryResolve_ScriptCompilerThrows_IsNotCached()
	{
		var compiles = 0;
		var sink = new RecordingLogSink();
		var kind = new ContentKind<string>(KindId, Folder, new Logger(sink))
		{
			FromScript = _ =>
			{
				compiles++;
				throw new InvalidOperationException("bad script");
			}
		};
		var pointer = new ContentPointer(Script: "a");

		Assert.False(kind.TryResolve(pointer, Owner, out _));
		Assert.False(kind.TryResolve(pointer, Owner, out _));

		Assert.Equal(2, compiles);
		Assert.Contains("bad script", sink.At(LogLevel.Error).First().Message);
	}

	[Fact]
	public void TryResolve_NoFieldSet_ReturnsFalseAndLogsError()
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);

		Assert.False(kind.TryResolve(new ContentPointer(), Owner, out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Theory]
	[InlineData(true, true, false)]
	[InlineData(true, false, true)]
	[InlineData(false, true, true)]
	[InlineData(true, true, true)]
	public void TryResolve_MoreThanOneFieldSet_ReturnsFalseAndLogsError(bool resource, bool definition, bool script)
	{
		var sink = new RecordingLogSink();
		var kind = CreateKind(sink);
		kind.Entries.Register(EntryId, "registered", "C# Thing");
		ResourceId? resourceId = resource ? EntryId : default(ResourceId?);
		CompoundTag? definitionTag = definition ? new CompoundTag() : null;
		string? scriptText = script ? "a" : null;
		var pointer = new ContentPointer(resourceId, definitionTag, scriptText);

		Assert.False(kind.TryResolve(pointer, Owner, out _));
		Assert.Single(sink.At(LogLevel.Error));
	}

	[Fact]
	public void TryResolve_ValueTypeKind_ReturnsValue()
	{
		var kind = new ContentKind<int>(KindId, Folder, new Logger(new NullLogSink()))
		{
			FromDefinition = tag => tag.GetInt(ValueKey)
		};

		Assert.True(kind.TryResolve(new ContentPointer(Definition: new CompoundTag().Set(ValueKey, 7)), Owner, out var value));
		Assert.Equal(7, value);
	}

	private static ContentKind<string> CreateKind(RecordingLogSink sink)
		=> new(KindId, Folder, new Logger(sink))
		{
			FromDefinition = tag => tag.GetString(ValueKey)
		};
}
