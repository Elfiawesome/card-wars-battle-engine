using CardWars.Core.Registry;

namespace CardWars.Client.scripts.cardwars.registry;

public sealed record KeywordDefinition(
	string Template,
	string Color = "#ffffff",
	ResourceId? IconId = null,
	string? Description = null
);