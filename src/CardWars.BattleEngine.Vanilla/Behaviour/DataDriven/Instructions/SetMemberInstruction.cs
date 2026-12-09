using CardWars.BattleEngine.Behaviour.DataDriven.Expressions;
using CardWars.BattleEngine.Behaviour.DataDriven.Instructions;
using CardWars.BattleEngine.Behaviour.DataDriven.Runtime;
using CardWars.Core.Data.Attributes;
using CardWars.Core.Data.Tags;

namespace CardWars.BattleEngine.Vanilla.Behaviour.DataDriven.Instructions;

[DataTagType("script/instruction/set_member")]
public record struct SetMemberInstruction(
	[property: DataTag] IExpression Target,
	[property: DataTag] string Member,
	[property: DataTag] IExpression Value
) : IInstruction;

public sealed class SetMemberInstructionHandler : IInstructionHandler<SetMemberInstruction>
{
	public IEnumerable<InstructionOutcome> Handle(ScriptRuntimeContext context, SetMemberInstruction request)
	{
		var target = context.Evaluate(request.Target);
		var targetObject = target is ObjectRefTag objectRef ? objectRef.Value : target;
		context.DataTags.TrySetMember(targetObject, request.Member, context.Evaluate(request.Value));
		yield return InstructionOutcome.Continue;
	}
}