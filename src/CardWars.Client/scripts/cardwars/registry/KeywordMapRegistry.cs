using System.Text.RegularExpressions;
using CardWars.Core.Registry;

namespace CardWars.Client.scripts.cardwars.registry;

public class KeywordMapRegistry : Registry<string, string>
{
	public string Parse(string text)
	{
		return Regex.Replace(text, @"\{([^}]*)\}", match =>
		{
			string key = match.Groups[1].Value;
			return Get(key) ?? match.Value;
		});
	}
}