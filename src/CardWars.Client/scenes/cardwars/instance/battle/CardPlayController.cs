using System.Linq;
using CardWars.BattleEngine.State;
using CardWars.BattleEngine.Vanilla.Entity;
using CardWars.BattleEngine.Vanilla.Features;
using CardWars.Client.scenes.cardwars.instance.battle;
using CardWars.Client.scenes.cardwars.ui.battle.battle_hud;
using Godot;

namespace CardWars.Client.scripts.cardwars.systems;

public partial class CardPlayController : Node
{
	private BattleInstance? _battle;
	private HandManager? _hand;

	public override void _Ready()
	{
		SetProcessInput(true);
	}

	public void Setup(BattleInstance battle, HandManager? hand)
	{
		_battle = battle;
		_hand = hand;
		if (_hand is null) return;

		_hand.CardClicked += OnCardClicked;
		_battle.StateSynced += OnStateSynced;
	}

	public override void _ExitTree()
	{
		if (_hand is not null)
			_hand.CardClicked -= OnCardClicked;
		if (_battle is not null)
			_battle.StateSynced -= OnStateSynced;
	}

	public override void _Input(InputEvent @event)
	{
		if (_battle is null || _hand is null || _hand.IsExclusiveSelection) return;
		if (@event is not InputEventMouseButton button
			|| !button.Pressed
			|| button.ButtonIndex != MouseButton.Left) return;
		if (_hand.SelectedCardId is not { } cardId) return;

		var targetId = _battle.Hovered3DTarget?.EntityId;
		if (targetId is not { } target || !_hand.Targets.Contains(target))
		{
			_hand.ClearSelection();
			return;
		}

		if (_battle.State.Get<GenericCard>(cardId) is not { } card
			|| _battle.ActionValidator is not { } validator)
		{
			_hand.ClearSelection();
			return;
		}

		if (!validator.CanPlayCard(_battle.State, _battle.MyPlayerId, card, target, out var reason))
		{
			_battle.Logger.Debug($"Card play rejected: {reason}");
			_hand.ClearSelection();
			return;
		}

		_battle.SendInput(new UseCardRequestInput(cardId, target));
	}

	private void OnCardClicked(EntityId cardId)
	{
		if (_battle is null || _hand is null || _hand.IsExclusiveSelection) return;
		if (_battle.State.Get<GenericCard>(cardId) is not { } card) return;
		if (_battle.ActionValidator is not { } validator) return;
		if (!validator.CanStartPlayCard(_battle.State, _battle.MyPlayerId, card, out _)) return;

		var targets = validator.GetPlayableTargets(_battle.State, _battle.MyPlayerId, card).ToHashSet();
		_hand.SelectCard(cardId, targets);
	}

	private void OnStateSynced()
	{
		if (_battle is null || _hand is null || _hand.IsExclusiveSelection) return;
		if (_hand.SelectedCardId is not { } cardId) return;

		if (_battle.State.Get<GenericCard>(cardId) is not { } card
			|| _battle.ActionValidator is not { } validator
			|| !validator.CanStartPlayCard(_battle.State, _battle.MyPlayerId, card, out _))
		{
			_hand.ClearSelection();
			return;
		}

		var targets = validator.GetPlayableTargets(_battle.State, _battle.MyPlayerId, card).ToHashSet();
		_hand.SelectCard(cardId, targets);
	}
}
