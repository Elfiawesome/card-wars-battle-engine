using CardWars.BattleEngine.State;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data;
using CardWars.Core.Data.Tags;
using CardWars.Core.Registry;

namespace CardWars.BattleEngine.Vanilla.Entity;

[DataTagType("battle/entity/card")]
public class GenericCard(EntityId id) : IEntity, IParentableEntity
{
	[DataTag] public EntityId Id { get; init; } = id;
	[DataTag] public EntityId? OwnerPlayerId { get; set; }
	[DataTag] public EntityId? OwnerUnitSlotId { get; set; }
	[DataTag] public EntityId? OwnerBattlefieldId { get; set; }
	public EntityId? ParentId => OwnerPlayerId ?? OwnerUnitSlotId ?? OwnerBattlefieldId;
	public bool IsPlayed => (OwnerPlayerId is null) && (OwnerUnitSlotId is not null || OwnerBattlefieldId is not null);

	[DataTag] public CompoundTag Data { get; set; } = new();
	[DataTag] public List<EntityId> StatusEffectIds { get; } = [];

	public string CardType => Data.GetString("card_type");

	// --- Base Card Data ---
	public string Name => Data.GetString("name");
	public ResourceId BackgroundTexture => ResourceId.Parse(Textures.GetString("background"));
	public ResourceId MainTexture => ResourceId.Parse(Textures.GetString("main"));
	public ResourceId BackTexture => ResourceId.Parse(Textures.GetString("back"));
	public CompoundTag Textures => Data.GetCompound("textures") ?? new();
	public ResourceId DisplayStyle => ResourceId.Parse(Data.GetString("display_style"));
	public ResourceId? GetDisplayStyle(ResourceId? defaultStyleId) => DisplayStyle == ResourceId.Empty ? defaultStyleId : DisplayStyle;

	// --- Unit Specific Data ---
	public int Pt => Data.GetInt("pt");
	public int PtMax => Data.GetInt("pt_max");
	public int Hp => Data.GetInt("hp");
	public int HpMax => Data.GetInt("hp_max");
	public int Atk => Data.GetInt("atk");
	public int AtkMax => Data.GetInt("atk_max");
	public int Charge => Data.GetInt("charge"); // Amount of attacks per unit
	public int ChargeMax => Data.GetInt("charge_max");
	public ListTag SpAtk => Data.GetList("sp_atks") ?? new();
	public bool IsFatal => (Hp <= 0) && IsUnit;
	public bool HasCharge => Charge > 0;


	// --- Hero Specific Data ---
	public int Hrt => Data.GetInt("hrt");


	public bool IsSpell => CardType == "spell";
	public bool IsUnit => CardType == "unit";
	public bool IsHero => CardType == "hero";

	public int BehaviourPriority => Data.GetInt("behaviour_priority");

	public static int AtkToHrt(int hpDamage)
		=> hpDamage > 0 ? (int)Math.Ceiling(hpDamage / 10.0) : 0;

	internal IReadOnlyList<ContentPointer> GetBehaviourPointers(DataTagContext dataTags)
	{
		var result = new List<ContentPointer>();

		if (IsPlayed && Data.GetList("abilities") is { } abilities)
		{
			foreach (var item in abilities.Items.OfType<CompoundTag>())
			{
				if (item.GetCompound("behaviour") is { } bTag)
					result.Add(dataTags.FromTag<ContentPointer>(bTag));
			}
		}

		if (Data.GetList("intrinsic_behaviours") is { } intrinsics)
		{
			foreach (var item in intrinsics.Items.OfType<CompoundTag>())
				result.Add(dataTags.FromTag<ContentPointer>(item));
		}

		return result;
	}
}