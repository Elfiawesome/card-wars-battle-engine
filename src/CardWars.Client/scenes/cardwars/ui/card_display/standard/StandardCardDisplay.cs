using System.Linq;
using CardWars.BattleEngine.Vanilla.Attacks;
using CardWars.Client.scripts.core;
using CardWars.Client.scripts.cardwars.registry;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using Godot;
using MoreRichTextLabelLib;

namespace CardWars.Client.scenes.cardwars.ui.card_display.standard;

public partial class StandardCardDisplay : CardDisplay
{
	// Overall
	[Export] Control? FrontContainer;

	// Textures
	[Export] TextureRect? BackgroundArt;
	[Export] TextureRect? MainArt;
	[Export] TextureRect? BackArt;

	// Top Header
	[Export] Control? PtContainer;
	[Export] Label? PtLabel;
	[Export] Control? HrtContainer;
	[Export] Label? HrtLabel;
	[Export] Label? NameLabel;
	[Export] Label? WorldLabel;
	[Export] Label? CardTypeLabel;
	[Export] TextureRect? BtmDivStarTexture;
	[Export] TextureRect? BtmDivGradTexture;

	// SP ATK & Other sidebar stats
	[Export] VBoxContainer? SideStatsContainer;

	// Bottom Stats
	[Export] ColorRect? TopDivider;
	[Export] MarginContainer? StatContainer;
	[Export] Label? HpLabel;
	[Export] Label? AtkLabel;
	[Export] Label? FlavourTextLabel;
	[Export] VBoxContainer? AbilitiesContainer;

	public Vector2 PortraitSize = new(1408.0f, 1968.0f);
	public Vector2 LandscapeSize = new(1968.0f, 1408.0f);

	private float _idleTime;
	private Vector2 _mouseOffset;

	private static void ApplyIconResolver(Node root, ClientRegistry registry)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child is MoreRichTextLabel label)
				label.SetIconResolver(id => registry.Resources.Instantiate<Texture2D>(id));
			ApplyIconResolver(child, registry);
		}
	}
	public override void SetData(CompoundTag data, ClientRegistry registry)
	{
		if (BackgroundArt is not { } backgroundArt) return;
		if (MainArt is not { } mainArt) return;
		if (BackArt is not { } backArt) return;
		if (PtContainer is not { } ptContainer) return;
		if (PtLabel is not { } ptLabel) return;
		if (HrtContainer is not { } hrtContainer) return;
		if (HrtLabel is not { } hrtLabel) return;
		if (NameLabel is not { } nameLabel) return;
		if (WorldLabel is not { } worldLabel) return;
		if (CardTypeLabel is not { } cardTypeLabel) return;
		if (SideStatsContainer is not { } sideStatsContainer) return;
		if (BtmDivStarTexture is not { } btmDivStarTexture) return;
		if (BtmDivGradTexture is not { } btmDivGradTexture) return;
		if (TopDivider is not { } topDivider) return;
		if (StatContainer is not { } statContainer) return;
		if (HpLabel is not { } hpLabel) return;
		if (AtkLabel is not { } atkLabel) return;
		if (FlavourTextLabel is not { } flavourTextLabel) return;
		if (AbilitiesContainer is not { } abilitiesContainer) return;

		var definitions = registry.GetExtension<BattleClientRuntime>()?.Definitions;

		nameLabel.Text = data.GetString("name");
		worldLabel.Text = data.GetString("world");
		ptLabel.Text = $"{data.GetInt("pt")}";
		hpLabel.Text = $"{data.GetInt("hp")}";
		atkLabel.Text = $"{data.GetInt("atk")}";
		flavourTextLabel.Text = data.GetString("flavour_text");
		hrtLabel.Text = $"{data.GetInt("hrt")}";

		if (data.GetCompound("textures") is CompoundTag textures)
		{
			ResourceId mainResourceId = ResourceId.Parse(textures.GetString("main"));
			if (registry.Resources.Instantiate<Texture2D>(mainResourceId) is { } mainResource)
				mainArt.Texture = mainResource;

			ResourceId backgroundResourceId = ResourceId.Parse(textures.GetString("background"));
			if (registry.Resources.Instantiate<Texture2D>(backgroundResourceId) is { } backgroundResource)
				backgroundArt.Texture = backgroundResource;

			ResourceId backResourceId = ResourceId.Parse(textures.GetString("back"));
			if (registry.Resources.Instantiate<Texture2D>(backResourceId) is { } backResource)
				backArt.Texture = backResource;
		}

		statContainer.Visible = false;
		ptContainer.Visible = false;
		hrtContainer.Visible = false;
		sideStatsContainer.Visible = false;

		var cardType = data.GetString("card_type");
		cardTypeLabel.Text = cardType;

		// 2979ff -> Units
		// 64f03a -> Spells 
		// ff2929 -> Heroes
		switch (cardType)
		{
			case "unit":
				ChangeDividerColor(new Color("2979ff"));
				statContainer.Visible = true;
				ptContainer.Visible = true;
				abilitiesContainer.Visible = true;
				Size = PortraitSize;

				// Set Abilities
				if (data.GetList("abilities") is { } abilities)
				{
					var abilityItems = new Godot.Collections.Array();
					foreach (var tag in abilities.Items.OfType<CompoundTag>())
					{
						var aDesc = registry.KeywordsMap.Parse(tag.GetString("description"), null, registry);

						var aTypePointer = tag.GetString("ability_type");
						CompoundTag? aType = definitions?.AbilityTypeDefinitions.Get(
							ResourceId.Parse(aTypePointer)
						);
						if (aType is null) continue;

						var aTypeTex = registry.Resources.Instantiate<Texture>(ResourceId.Parse(aType.GetString("texture")))
							?? new ImageTexture();

						abilityItems.Add(new Godot.Collections.Dictionary
						{
							["description"] = aDesc,
							["ability_type"] = aType.GetString("name"),
							["color"] = new Color(aType.GetString("color")),
							["texture"] = aTypeTex,
						});
					}
					abilitiesContainer.Call("set_items", abilityItems);
					ApplyIconResolver(abilitiesContainer, registry);
				}

				// Set SP Atk
				if (data.GetList("sp_atks") is { } spAtks)
				{
					var spAtkItems = new Godot.Collections.Array<Godot.Collections.Dictionary>();
					sideStatsContainer.Visible = true;
					foreach (var spAtk in spAtks.OfType<CompoundTag>())
					{
						AttackDefinition? attackDef;
						if (spAtk.GetCompound("definition") is { } inlineDefinition)
						{
							var dataTags = registry.GetExtension<BattleClientRuntime>()?.Engine.DataTags;
							attackDef = dataTags?.FromTag<AttackDefinition>(inlineDefinition);
						}
						else
						{
							var resourceId = ResourceId.Parse(spAtk.GetString("resource"));
							attackDef = definitions?.AttackDefinitions.Get(resourceId);
						}

						if (attackDef is null) continue;

						var aText = attackDef.Name;
						var aTexture = registry.Resources.Instantiate<Texture>(attackDef.Texture)
							?? new ImageTexture();

						spAtkItems.Add(new Godot.Collections.Dictionary()
						{
							["text"] = aText,
							["texture"] = aTexture
						});
					}
					SideStatsContainer.Call("set_items", spAtkItems);
				}

				break;
			case "spell":
				ChangeDividerColor(new Color("64f03a"));
				ptContainer.Visible = true;
				Size = PortraitSize;
				break;
			case "hero":
				ChangeDividerColor(new Color("ff2929"));
				hrtContainer.Visible = true;
				Size = LandscapeSize;
				break;
		}
	}

	public override void FlipCard(bool showBack)
	{
		base.FlipCard(showBack);
		if (FrontContainer is not { } frontContainer) return;
		if (BackArt is not { } backArt) return;

		if (showBack)
		{
			backArt.Visible = true;
			frontContainer.Visible = false;
		}
		else
		{
			backArt.Visible = false;
			frontContainer.Visible = true;
		}
	}

	public override void SetDisplay(DisplayType displayType)
	{
		Display = displayType;
		if (FlavourTextLabel is not { } flavourTextLabel) return;
		if (AbilitiesContainer is not { } abilitiesContainer) return;
		if (Display == DisplayType.Full)
		{
			flavourTextLabel.Visible = true;
			abilitiesContainer.Visible = true;
		}
		else if (Display == DisplayType.Simplified)
		{
			flavourTextLabel.Visible = false;
			abilitiesContainer.Visible = false;
		}
	}

	public override void _Process(double delta)
	{
		if (MainArt is not { } mainArt) return;
		if (Display != DisplayType.Full) return;

		_idleTime += (float)delta;

		var idle = new Vector2(
			Mathf.Sin(_idleTime * 0.6f),
			Mathf.Sin(_idleTime * 0.43f + 1.3f));

		var mouse = Vector2.Zero;
		if (Size.X > 0.0f && Size.Y > 0.0f)
			mouse = (GetLocalMousePosition() / Size).Clamp(Vector2.Zero, Vector2.One) * 2.0f - Vector2.One;

		var weight = 1.0f - Mathf.Exp(-8.0f * (float)delta);
		_mouseOffset = _mouseOffset.Lerp(mouse, weight);

		var shift = idle * mainArt.Size * 0.012f + _mouseOffset * mainArt.Size * 0.02f;

		mainArt.OffsetLeft = shift.X;
		mainArt.OffsetTop = shift.Y;
		mainArt.OffsetRight = shift.X;
		mainArt.OffsetBottom = shift.Y;
	}

	private void ChangeDividerColor(Color color)
	{

		if (BtmDivStarTexture is not { } btmDivStarTexture) return;
		if (BtmDivGradTexture is not { } btmDivGradTexture) return;
		if (TopDivider is not { } topDivider) return;

		btmDivStarTexture.Modulate = color;
		btmDivGradTexture.Texture = new GradientTexture1D
		{
			Gradient = new Gradient()
			{
				Offsets = [0, 0.6f, 1.0f],
				Colors = [color, new Color(1, 1, 1, 15 / 255), new Color(0, 0, 0, 0)]
			}
		};

		topDivider.Color = color;
	}
}
