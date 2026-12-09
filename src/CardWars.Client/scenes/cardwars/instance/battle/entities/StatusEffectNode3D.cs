using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scripts.core;
using CardWars.Core.Registry;
using Godot;

namespace CardWars.Client.scenes.cardwars.instance.battle.entities;

public partial class StatusEffectNode3D : EntityNode3D
{
	private Sprite3D? _icon;

	public override void _Ready()
	{
		_icon = GetNodeOrNull<Sprite3D>("Icon");
		if (_icon is not null)
		{
			_icon.Billboard = BaseMaterial3D.BillboardModeEnum.Enabled;
			_icon.PixelSize = 0.0003f;
		}

		if (GetNodeOrNull<Area3D>("Area3D") is { } area)
		{
			area.MouseEntered += () => OnMouseEntered?.Invoke();
			area.MouseExited += () => OnMouseExited?.Invoke();
		}
	}

	public void SetStatusEffect(StatusEffect status, ClientRegistry registry)
	{
		if (_icon is null) return;

		var textureId = ResourceId.Parse(status.Data.GetString("texture"));
		_icon.Texture = registry.Resources.Instantiate<Texture2D>(textureId);
		var color = status.Data.GetString("color");
		if (!string.IsNullOrWhiteSpace(color))
			_icon.Modulate = new Color(color);
	}
}
