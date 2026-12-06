namespace CardWars.Core.Registry;

// Script text and where it came from: a file path, or the pointer's owner for inline scripts.
public readonly record struct ScriptSource(string Origin, string Text);
