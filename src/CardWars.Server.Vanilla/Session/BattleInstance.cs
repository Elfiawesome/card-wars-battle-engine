using CardWars.BattleEngine.Block;
using CardWars.BattleEngine.Input;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.BattleEngine.Vanilla.State;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Network.Packet;
using CardWars.Core.Registry;
using CardWars.Server.Packet;
using CardWars.Server.Session;
using CardWars.Vanilla.Shared;
using CardWars.Vanilla.Shared.Packet;

namespace CardWars.Server.Vanilla.Session;

[DataTagType()]
public class BattleInstance : ServerInstance
{
	[DataTag] public override Guid InstanceId { get; set; }
	[DataTag] public override ResourceId InstanceProviderId { get; set; }
	[DataTag] public GameStateSnapshot? Snapshot { get; set; }

	public BattleEngine.BattleEngine? Engine { get; private set; }
	public override bool RemoveWhenEmpty => true;
	private readonly Dictionary<EntityId, TEMP_Bot> _TEMP_bots = [];

	public void InitializeEngine(BattleEngine.BattleEngine engine)
	{
		if (Engine is not null)
			throw new InvalidOperationException("Battle instance engine has already been initialized.");
		Engine = engine;

		if (Snapshot is { } snapshot)
			Engine.State.FromSnapshot(snapshot, Engine.Registry.DataTags);

		// TEMP: add bot
		var newBot = new TEMP_Bot() { };
		var botId = EntityId.New();
		Engine.HandleInput(EntityId.None, new PlayerJoinedRequestInput(botId, 2, newBot.CreateDefault()));
		_TEMP_bots.Add(botId, newBot);
	}

	public override bool CanAddPlayer(PlayerSession player, out string? reason)
		=> CreateBattleSetup(player, out reason) is not null;

	public override void AddPlayer(PlayerSession player)
	{
		var setup = CreateBattleSetup(player, out var reason);
		if (setup is null)
		{
			Engine?.Registry.Logger.Error($"Cannot add player [{player.PlayerId}] to battle: {reason}");
			return;
		}

		base.AddPlayer(player);

		if (Engine is null) return;

		player.Connection.Send(new S2C_BattleSyncSnapshot() { GameStateSnapshot = Engine.State.ToSnapshot(Engine.Registry.DataTags) });

		var entityId = new EntityId(player.PlayerId);
		if (Engine.State.Get<Player>(entityId) is not null) return;

		Engine.HandleInput(EntityId.None, new PlayerJoinedRequestInput(entityId, Players.Count % 2, setup));
	}

	private static PlayerBattleSetup? CreateBattleSetup(PlayerSession player, out string? reason)
	{
		var profile = player.GetSetComponent<ProfilePlayerDataComponent>(SharedIds.PlayerData.Profile).Profile;
		if (profile is null) { reason = "player has no profile"; return null; }

		reason = null;
		return new PlayerBattleSetup
		{
			Name = player.Username,
			Decks = [.. profile.Decks.Select(deck => deck.Copy())],
			Heroes = [.. profile.Heroes]
		};
	}

	public override void RemovePlayer(PlayerSession player)
	{
		base.RemovePlayer(player);
		Engine?.HandleInput(EntityId.None, new PlayerLeftRequestInput(new EntityId(player.PlayerId)));
	}

	public override bool HandlePacket(PacketContextServer context, IPacket packet)
	{
		switch (packet)
		{
			case C2S_BattleInput battleInput:
				var entityId = new EntityId(context.PlayerSession.PlayerId);
				Engine?.HandleInput(entityId, battleInput.Input);
				return true;
		}

		return false;
	}

	private int tick = 0;
	public override void Tick(float deltaTime)
	{
		// HAHA this is so jank...
		tick++;
		if ((tick % 100) == 0)
		{
			foreach (var b in _TEMP_bots)
			{
				if (Engine?.State is { } state)
				{
					if (state.Ext.GetOrCreate<CardWarsBattleState>().Turn.AllowedPlayerInputs.Contains(b.Key))
					{
						bool isItDone = false;
						while (!isItDone)
						{
							isItDone = b.Value.Think(state, b.Key, out var inputs);
							Engine.Registry.Logger.Info(inputs);
							foreach (var input in inputs) { Engine.HandleInput(b.Key, input); }
						}
					}
				}
			}
		}
	}

	public void BroadcastBatch(BlockBatch batch)
	{
		var packet = new S2C_BattleBlockBatch { Batch = batch };

		if (batch.TargetPlayerId is { IsNone: false } targetPlayerId)
		{
			foreach (var player in Players)
			{
				if (player.PlayerId != targetPlayerId.Value) continue;

				player.Connection.Send(packet);
				return;
			}
		}

		foreach (var player in Players)
			player.Connection.Send(packet);
	}
}


// remove this ltr...
public class TEMP_Bot()
{
	private readonly HashSet<EntityId> _attemptedCardIds = [];
	private readonly HashSet<EntityId> _attemptedAttackerSlotIds = [];
	private bool _wasActive;
	private bool _endedTurn;

	public bool Think(GameState state, EntityId playerId, out List<IInput> inputs)
	{
		inputs = [];

		var cwbs = state.Ext.GetOrCreate<CardWarsBattleState>();
		if (cwbs.Outcome.IsGameOver || !cwbs.Turn.AllowedPlayerInputs.Contains(playerId))
		{
			_wasActive = false;
			return true;
		}

		if (!_wasActive)
		{
			_wasActive = true;
			_endedTurn = false;
			_attemptedCardIds.Clear();
			_attemptedAttackerSlotIds.Clear();
		}

		if (_endedTurn || state.Get<Player>(playerId) is not { } player || player.IsDefeated)
			return true;

		if (cwbs.Turn.Phase == TurnPhase.Setup)
		{
			// 1. Draw until every deck is empty.
			foreach (var deckId in player.DeckIds)
			{
				if (state.Get<Deck>(deckId) is { CardIds.Count: > 0 })
				{
					inputs.Add(new DrawCardRequestInput(deckId, playerId));
					return false;
				}
			}

			// 2. Play every affordable card into an open slot.
			foreach (var cardId in player.HandCardIds)
			{
				if (_attemptedCardIds.Contains(cardId)) continue;
				if (state.Get<GenericCard>(cardId) is not { } card) continue;
				if (card.Pt > player.Pt) continue;

				if (card.IsUnit)
				{
					if (FindOpenSlot(state, player) is not { } slot) continue;
					_attemptedCardIds.Add(cardId);
					inputs.Add(new UseCardRequestInput(card.Id, slot.Id));
					return false;
				}

				// TEMP: only targetless spells for now.
				if (card.IsSpell && !card.Data.Has("target_filter"))
				{
					_attemptedCardIds.Add(cardId);
					inputs.Add(new UseCardRequestInput(card.Id, null));
					return false;
				}
			}
		}
		else if (cwbs.Turn.Phase == TurnPhase.Attacking)
		{
			// Attack with every charged unit that has not attacked yet.
			foreach (var slot in state.OfType<UnitSlot>())
			{
				if (slot.HoldingCardId is not { } cardId) continue;
				if (_attemptedAttackerSlotIds.Contains(slot.Id)) continue;
				if (state.GetParent<Player>(slot)?.Id != playerId) continue;
				if (state.Get<GenericCard>(cardId) is not { } attacker || !attacker.HasCharge) continue;

				if (FindEnemyUnitSlot(state, playerId) is { } targetSlotId)
				{
					_attemptedAttackerSlotIds.Add(slot.Id);
					inputs.Add(new AttackRequestInput([slot.Id], targetSlotId));
					return false;
				}

				if (FindEnemyHero(state, playerId) is { } heroId)
				{
					_attemptedAttackerSlotIds.Add(slot.Id);
					inputs.Add(new AttackHeroRequestInput([slot.Id], heroId));
					return false;
				}
			}
		}

		// Nothing left to do: end the turn.
		_endedTurn = true;
		inputs.Add(new EndTurnRequestInput());
		return false;
	}

	private static UnitSlot? FindOpenSlot(GameState state, Player player)
	{
		foreach (var battlefieldId in player.BattlefieldIds)
		{
			if (state.Get<Battlefield>(battlefieldId) is not { } battlefield) continue;

			foreach (var slotId in battlefield.UnitSlotIds)
			{
				if (state.Get<UnitSlot>(slotId) is { HoldingCardId: null } slot)
					return slot;
			}
		}

		return null;
	}

	private static EntityId? FindEnemyUnitSlot(GameState state, EntityId playerId)
	{
		UnitSlot? target = null;

		foreach (var slot in state.OfType<UnitSlot>())
		{
			if (slot.HoldingCardId is null) continue;
			if (state.GetParent<Player>(slot)?.Id == playerId) continue;
			if (target is null || slot.Position.Y > target.Position.Y)
				target = slot;
		}

		return target?.Id;
	}

	private static EntityId? FindEnemyHero(GameState state, EntityId playerId)
	{
		foreach (var player in state.OfType<Player>())
		{
			if (player.Id == playerId || player.IsDefeated) continue;

			foreach (var battlefieldId in player.BattlefieldIds)
			{
				if (state.Get<Battlefield>(battlefieldId) is not { } battlefield) continue;

				var heroId = battlefield.HeroCardIds.FirstOrDefault(id => !player.DefeatedHeroIds.Contains(id));
				if (!heroId.IsNone)
					return heroId;
			}
		}

		return null;
	}

	public PlayerBattleSetup CreateDefault(string defaultName = "Default")
	{
		return new()
		{
			Name = defaultName,
			Decks = [
				new() {
					DeckType = CardWarsIds.Vanilla("deck_types/unit"),
					Cards = [
						CardWarsIds.Vanilla("cards/units/plantvszombies/cob_cannon"),
						CardWarsIds.Vanilla("cards/units/redalert3/apocalypse_tank"),
						CardWarsIds.Vanilla("cards/units/redalert3/assault_destroyer"),
						CardWarsIds.Vanilla("cards/units/southpark/fastpass"),
						CardWarsIds.Vanilla("cards/units/madnesscombat/auditor"),
					]
				}
			],
			Heroes = [
				CardWarsIds.Vanilla("cards/heroes/king")
			],
		};
	}
}