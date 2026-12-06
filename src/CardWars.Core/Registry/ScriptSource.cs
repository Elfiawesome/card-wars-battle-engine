namespace CardWars.Core.Registry;

// Script text and the content entry it came from. ContentId is null for inline scripts.
public readonly record struct ScriptSource(ResourceId? ContentId, string Text);
