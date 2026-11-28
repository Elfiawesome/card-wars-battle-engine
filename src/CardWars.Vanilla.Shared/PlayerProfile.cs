using CardWars.Core.Data.Attributes;
using CardWars.Core.Registry;

namespace CardWars.Vanilla.Shared;

[DataTagType("player/profile")]
public sealed class PlayerProfile
{
	[DataTag] public List<PlayerDeck> Decks { get; set; } = [];
	[DataTag] public List<ResourceId> Heroes { get; set; } = [];

	public PlayerProfile Copy() => new()
	{
		Decks = [.. Decks.Select(deck => deck.Copy())],
		Heroes = [.. Heroes]
	};
}

[DataTagType("player/deck")]
public sealed class PlayerDeck
{
	[DataTag] public ResourceId DeckType { get; set; }
	[DataTag] public List<ResourceId> Cards { get; set; } = [];

	public PlayerDeck Copy() => new()
	{
		DeckType = DeckType,
		Cards = [.. Cards]
	};
}
