using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.Core.Registry;

// Points at a value of the content kind that the slot expects. Exactly one field must be set.
public readonly record struct ContentPointer(
	// An entry registered in the kind, from C# or a content file
	[property: DataTag("resource")] ResourceId? Resource = null,
	// Inline data definition
	[property: DataTag("definition")] CompoundTag? Definition = null,
	// Inline script source
	[property: DataTag("script")] string? Script = null
);
