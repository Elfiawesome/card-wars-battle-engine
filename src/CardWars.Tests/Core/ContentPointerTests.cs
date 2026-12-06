using CardWars.Core.Data;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using Xunit;

namespace CardWars.Tests.Core;

public sealed class ContentPointerTests
{
	[Fact]
	public void FromTag_ReadsInlineScript()
	{
		var context = new DataTagContext("test");
		var tag = new CompoundTag().Set("script", "a and b");

		var pointer = context.FromTag<ContentPointer>(tag);

		Assert.Equal("a and b", pointer.Script);
		Assert.Null(pointer.Resource);
		Assert.Null(pointer.Definition);
	}

	[Fact]
	public void FromTag_ResourceOnly_LeavesScriptNull()
	{
		var context = new DataTagContext("test");
		var tag = new CompoundTag().Set("resource", "test:thing");

		var pointer = context.FromTag<ContentPointer>(tag);

		Assert.Equal(new ResourceId("test", "thing"), pointer.Resource);
		Assert.Null(pointer.Script);
	}

	[Fact]
	public void ToTag_RoundTripsScript()
	{
		var context = new DataTagContext("test");

		var pointer = context.FromTag<ContentPointer>(context.ToTag(new ContentPointer(Script: "a and b")));

		Assert.Equal("a and b", pointer.Script);
	}
}
