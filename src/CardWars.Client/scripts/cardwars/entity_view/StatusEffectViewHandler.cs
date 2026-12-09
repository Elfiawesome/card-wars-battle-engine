using System.Collections.Generic;
using System.Linq;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scenes.cardwars.instance.battle.entities;
using CardWars.Client.scripts.cardwars.registry;
using CardWars.Vanilla.Shared;
using Godot;

namespace CardWars.Client.scripts.cardwars.entity_view;

public sealed class StatusEffectViewHandler : IEntityViewHandler<StatusEffect>
{
	private const float Spacing = 0.18f;

	public void Sync(BattleInstance instance, IReadOnlyCollection<StatusEffect> entities)
	{
		var activeIds = entities.Select(entity => entity.Id).ToHashSet();
		foreach (var id in instance.GetEntityNodeIds<StatusEffectNode3D>())
		{
			if (!activeIds.Contains(id)) instance.FreeEntityNode(id);
		}

		foreach (var group in entities.GroupBy(entity => entity.OwnerCardId))
		{
			var card = instance.GetEntityNode<Card3D>(group.Key);
			var anchor = card?.StatusEffectAnchor;
			if (anchor is null)
			{
				foreach (var status in group)
					Hide(instance, status.Id);
				continue;
			}

			var order = card!.GetData<GenericCard>()?.StatusEffectIds ?? [];
			var statuses = group
				.OrderBy(status => IndexOf(order, status.Id))
				.ThenBy(status => status.Id.Value)
				.ToList();

			for (var i = 0; i < statuses.Count; i++)
			{
				var status = statuses[i];
				var node = instance.GetOrCreateEntityNode<StatusEffectNode3D>(SharedIds.Entities.StatusEffect, status.Id);
				if (node is null || !GodotObject.IsInstanceValid(node))
				{
					instance.FreeEntityNode(status.Id);
					continue;
				}

				if (node.GetParent() != anchor)
				{
					node.GetParent()?.RemoveChild(node);
					anchor.AddChild(node);
				}

				node.Visible = true;
				node.HookMouseEvents();
				node.SetStatusEffect(status, instance.Registry);
				node.Position = new Vector3((i - (statuses.Count - 1) * 0.5f) * Spacing, 0f, 0f);
			}
		}
	}

	private static int IndexOf(IReadOnlyList<EntityId> ids, EntityId id)
	{
		for (var i = 0; i < ids.Count; i++)
			if (ids[i] == id) return i;
		return int.MaxValue;
	}

	private static void Hide(BattleInstance instance, EntityId id)
	{
		if (instance.GetEntityNode<StatusEffectNode3D>(id) is { } node && GodotObject.IsInstanceValid(node))
			node.Visible = false;
	}
}