using CardWars.BattleEngine.State;
using CardWars.Core.Data;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Entity;

[DataTagType("battle/entity/status_effect")]
public sealed class StatusEffect(EntityId id) : IEntity, IParentableEntity
{
	[DataTag] public EntityId Id { get; init; } = id;
	[DataTag] public EntityId OwnerCardId { get; set; }
	[DataTag] public CompoundTag Data { get; set; } = new();

	public EntityId? ParentId => OwnerCardId;
	public int BehaviourPriority => Data.GetInt("behaviour_priority");

	internal IReadOnlyList<ContentPointer> GetBehaviourPointers(DataTagContext dataTags)
	{
		var result = new List<ContentPointer>();
		if (Data.GetList("behaviours") is not { } behaviours) return result;

		foreach (var item in behaviours.Items.OfType<CompoundTag>())
			result.Add(dataTags.FromTag<ContentPointer>(item));

		return result;
	}
}