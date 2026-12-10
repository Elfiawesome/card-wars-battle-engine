using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Attacks;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Client.scripts.core;
using CardWars.Client.scripts.cardwars.registry;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;
using Godot;
using MoreRichTextLabelLib;
using System;
using System.Collections.Generic;

namespace CardWars.Client.scenes.cardwars.ui.battle.battle_hud;

public partial class InspectionPanelManager : Control
{
	public enum PanelGroupings { Ability, AbilityType, SpAtks, StatusEffects }

	private const float PANEL_GAP = 12f;
	private const float MIN_PANEL_WIDTH = 320f;
	private const float MAX_PANEL_WIDTH = 460f;

	private readonly List<Control> _inspectionPanels = [];
	public VBoxContainer Container => GetNode<VBoxContainer>("VBoxContainer");

	public List<Control> AddPanels(List<CardInspectionData> inspectionDatas, BattleViewRegistry battleView, ClientRegistry clientRegistry)
	{
		List<Control> panels = [];
		foreach (var inspectionData in inspectionDatas)
		{
			var panel = AddPanel(inspectionData, battleView, clientRegistry);
			if (panel is not null) panels.Add(panel);
		}
		return panels;
	}

	public Control? AddPanel(CardInspectionData inspectionData, BattleViewRegistry battleView, ClientRegistry clientRegistry)
	{
		// Get the inspection design skin TODO: Maybe switch it up with skins?
		var panel = clientRegistry.UserInterface.Instantiate<Control>(battleView.DefaultCardInspectionPanel);
		if (panel is null) return null;

		Container.AddChild(panel);
		panel.MouseFilter = MouseFilterEnum.Ignore;
		panel.MouseBehaviorRecursive = MouseBehaviorRecursiveEnum.Disabled;

		ApplyInspectionData(panel, inspectionData, clientRegistry);

		_inspectionPanels.Add(panel);
		return panel;
	}

	public void ArrangePanels(Rect2 rect)
	{
		if (_inspectionPanels.Count == 0) return;

		var panelWidth = Mathf.Clamp(rect.Size.X, MIN_PANEL_WIDTH, MAX_PANEL_WIDTH);
		Container.Size = new(panelWidth, 0);

		var xside = Math.Sign(Size.X / 2 - rect.Position.X);
		if (xside == 0) xside = 1;
		float x = rect.Position.X + xside * (rect.Size.X / 2 + PANEL_GAP);
		float y = Math.Min(rect.Position.Y - rect.Size.Y / 2, Size.Y - Container.Size.Y);
		if (xside == -1) x -= Container.Size.X;
		Container.Position = new Vector2(x, y);

		for (var index = 0; index < _inspectionPanels.Count; index++)
		{
			var panel = _inspectionPanels[index];
			panel.Set("card_rect", new Rect2(rect.Position - Container.Position, rect.Size));
			if (panel.HasMethod("play_intro")) panel.Call("play_intro", [index * 0.03]);
		}
	}

	public void ClearInspectionPanels()
	{
		foreach (var panel in _inspectionPanels)
		{
			if (!IsInstanceValid(panel)) continue;
			panel.GetParent()?.RemoveChild(panel);
			panel.QueueFree();
		}

		_inspectionPanels.Clear();
	}

	private static void ApplyIconResolver(Node root, ClientRegistry registry)
	{
		foreach (Node child in root.GetChildren())
		{
			if (child is MoreRichTextLabel label)
				label.SetIconResolver(id => registry.Resources.Instantiate<Texture2D>(id));
			ApplyIconResolver(child, registry);
		}
	}
	private void ApplyInspectionData(Control panel, CardInspectionData data, ClientRegistry clientRegistry)
	{
		if (panel.HasMethod("set_content"))
		{
			var texture = data.IconId is { } iconId
				? clientRegistry.Resources.Instantiate<Texture2D>(iconId) ?? new ImageTexture()
				: new ImageTexture();
			panel.Call("set_content", data.Title, texture, data.Text, data.Color);
			ApplyIconResolver(panel, clientRegistry);
		}

		if (data.Grid is not { } grid || !panel.HasMethod("set_grid")) return;

		var cells = new Godot.Collections.Array();
		foreach (var cell in grid.Cells)
		{
			var item = new Godot.Collections.Dictionary();
			if (cell.Filled) item["filled"] = true;
			if (cell.Crossed) item["crossed"] = true;
			if (!string.IsNullOrWhiteSpace(cell.Text)) item["text"] = cell.Text;
			cells.Add(item);
		}

		panel.Call("set_grid", cells, grid.Width);
	}

	private static CardInspectionData? CreateStatusPanel(
		CompoundTag data,
		ClientRegistry registry,
		bool showVariables = false)
	{
		var title = data.GetString("name");
		if (string.IsNullOrWhiteSpace(title)) title = "Status Effect";

		ResourceId? textureId = null;
		if (data.GetString("texture") is { Length: > 0 } texture)
			textureId = ResourceId.Parse(texture);

		return new CardInspectionData(
			title,
			registry.KeywordsMap.Parse(
				data.GetString("description"),
				showVariables ? null : data.Entries,
				registry,
				showVariables),
			textureId,
			null,
			data.GetString("color", "#ffffff"));
	}

	public List<CardInspectionData> GetPanelsData(
		List<PanelGroupings> panelGroupings,
		GenericCard card,
		ClientRegistry registry,
		GameState state)
	{
		List<CardInspectionData> cardInspectionDatas = [];
		foreach (var pg in panelGroupings)
		{
			cardInspectionDatas.AddRange(GetPanelsData(pg, card, registry, state));
		}
		return cardInspectionDatas;
	}

	public List<CardInspectionData> GetPanelsData(
		PanelGroupings panelGroupings,
		GenericCard card,
		ClientRegistry registry,
		GameState state)
	{
		if (registry.GetExtension<BattleClientRuntime>() is not { } battleRuntime) return [];
		var battleEngine = battleRuntime.Engine;
		var definitions = battleRuntime.Definitions;

		List<CardInspectionData> panelDataList = [];
		switch (panelGroupings)
		{
			case PanelGroupings.AbilityType:
				{
					if (card.Data.GetList("abilities") is { } abilities)
					{
						foreach (var tag in abilities.Items)
						{
							if (tag is not CompoundTag ability) continue;

							var typePointer = ability.GetString("ability_type");
							var abilityType = string.IsNullOrWhiteSpace(typePointer)
								? null
								: definitions?.AbilityTypeDefinitions.Get(ResourceId.Parse(typePointer));

							var title = abilityType?.GetString("name") ?? ability.GetString("name");
							if (string.IsNullOrWhiteSpace(title)) title = "Ability";

							ResourceId? textureId = null;
							if (abilityType?.GetString("texture") is { } abilityTextureId)
								textureId = ResourceId.Parse(abilityTextureId);

							panelDataList.Add(new CardInspectionData(
								title,
								abilityType?.GetString("text") ?? "",
								textureId,
								null,
								abilityType?.GetString("color") ?? "#ffffff"
							));
						}
					}
				}
				break;
			case PanelGroupings.Ability:
				{
					if (card.Data.GetList("abilities") is { } abilities)
					{
						foreach (var tag in abilities.Items)
						{
							if (tag is not CompoundTag ability) continue;

							var desc = registry.KeywordsMap.Parse(ability.GetString("description"), null, registry);
							var max = ability.GetInt("cooldown_max");
							if (max > 0)
							{
								var current = Math.Max(ability.GetInt("cooldown"), 0);
								var status = current >= max ? "READY" : $"{current}/{max}";
								desc += $" [color=#facc15]{status}[/color]";
							}

							var typePointer = ability.GetString("ability_type");
							var abilityType = string.IsNullOrWhiteSpace(typePointer)
								? null
								: definitions?.AbilityTypeDefinitions.Get(ResourceId.Parse(typePointer));

							var title = abilityType?.GetString("name") ?? ability.GetString("name");
							if (string.IsNullOrWhiteSpace(title)) title = "Ability";

							ResourceId? textureId = null;
							if (abilityType?.GetString("texture") is { } abilityTextureId)
								textureId = ResourceId.Parse(abilityTextureId);

							panelDataList.Add(new CardInspectionData(
								title,
								desc,
								textureId,
								null,
								abilityType?.GetString("color") ?? "#ffffff"
							));
						}
					}
				}
				break;
			case PanelGroupings.StatusEffects:
				{
					if (state is null) break;

					// Get current inflicted effect
					var seen = new HashSet<ResourceId>();
					foreach (var statusId in card.StatusEffectIds)
					{
						if (state.Get<StatusEffect>(statusId) is not { } status) continue;
						if (CreateStatusPanel(status.Data, registry) is { } panel)
							panelDataList.Add(panel);
						if (ResourceId.Parse(status.Data.GetString("definition_id")) is { IsEmpty: false } definitionId)
							seen.Add(definitionId);
					}

					// Get abilities desc for other keywords
					if (definitions is null || card.Data.GetList("abilities") is not { } abilities) break;

					foreach (var tag in abilities.Items)
					{
						if (tag is not CompoundTag ability) continue;
						foreach (var reference in registry.KeywordsMap.GetReferences(ability.GetString("description")))
						{
							if (!seen.Add(reference.Id)) continue;
							// Lowk i have no idea why i did this. is this architecually right? 
							if (definitions.StatusEffectDefinitions.Get(reference.Id) is not { } definition) continue;

							var data = definition.Clone();
							data.Set("definition_id", reference.Id.ToString());
							foreach (var (key, value) in reference.Arguments)
								data.Set(key, new StringTag(value));

							if (CreateStatusPanel(data, registry, showVariables: true) is { } panel)
								panelDataList.Add(panel);
						}
					}
				}
				break;
			case PanelGroupings.SpAtks:
				{
					if (card.Data.GetList("sp_atks") is { } spAtks)
					{
						foreach (var tag in spAtks.Items)
						{
							var resolver = new AttackResolver(battleEngine);
							var attack = new AttackProfile(true, resolver.GetAttackDefinitionFromPointer(tag));
							var title = attack.Definition.Name;
							var charge = attack.Definition.ChargeCost;
							var text = ""; // attack.Definition.Bypass ? $"CHARGE {charge} · BYPASS" : $"CHARGE {charge}"; ; // <- ts is confusing for player

							panelDataList.Add(new CardInspectionData(
								title, text, attack.Definition.Texture, attack.RenderPattern(3)
							));
						}
					}
				}
				break;
		}
		return panelDataList;
	}
}

public sealed record CardInspectionData(
	string Title,
	string Text,
	ResourceId? IconId,
	AttackProfile.RenderedAttackPatternGrid? Grid,
	string Color = "#ffffff"
);