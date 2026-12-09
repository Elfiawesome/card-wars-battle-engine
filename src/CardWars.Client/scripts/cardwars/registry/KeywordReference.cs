using System.Collections.Generic;
using CardWars.Core.Registry;

namespace CardWars.Client.scripts.cardwars.registry;

public sealed record KeywordReference(
	ResourceId Id,
	IReadOnlyDictionary<string, string> Arguments);