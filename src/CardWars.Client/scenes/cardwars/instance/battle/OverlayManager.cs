using CardWars.Client.scenes.core.game_session;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using Godot;
using System.Collections.Generic;

namespace CardWars.Client.scenes.cardwars.instance.battle;

public partial class OverlayManager : Control
{
	public List<(Control, CompoundTag)> Overlays = [];
	public void AddOverlay(ResourceId id, CompoundTag data, ClientInstanceRegistry clientInstanceRegistry)
	{
		var node = clientInstanceRegistry.Client?.UserInterface.Instantiate<Control>(id);
		if (node is not null) AddOverlay(node, data);
	}

	public void AddOverlay(Control node, CompoundTag data)
	{
		Overlays.Add((node, data));
		AddChild(node);
		node.Visible = false;

		foreach (var (key, value) in data.Entries)
		{
			switch (value)
			{
				case IntTag rawValue: node.Set(key, rawValue.Value); break;
				case FloatTag rawValue: node.Set(key, rawValue.Value); break;
				case StringTag rawValue: node.Set(key, rawValue.Value); break;
				case BoolTag rawValue: node.Set(key, rawValue.Value); break;
				case GuidTag rawValue: node.Set(key, rawValue.Value.ToString()); break;
			}
		}
	}

	public override void _Process(double delta)
	{

	}
}