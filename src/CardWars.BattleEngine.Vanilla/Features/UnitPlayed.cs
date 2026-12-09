using CardWars.BattleEngine.Event;
using CardWars.BattleEngine.State;
using CardWars.Core.Data.Attributes;

namespace CardWars.BattleEngine.Vanilla.Features;

[DataTagType()]
public class UnitPlayedEvent : IEvent
{
	[DataTag] public EntityId CardId { get; set; }
	[DataTag] public EntityId PlayerId { get; set; }
	[DataTag] public EntityId UnitSlotId { get; set; }
}