using System;
using System.Collections.Generic;

using YesodScript.Engine.Core;

namespace YesodScript.Engine.Commands
{
	public class Call : Command
	{
		[CommandParameter]
		private string id;

		[CommandParameter]
		private string labelWhenEmpty;

		[CommandParameter]
		private bool fireAndForget = false;

		private List<Instruction> _fired;

		internal string TargetId => id;
		internal bool IsFireAndForget => fireAndForget;

		internal bool HasStaticTarget =>
			!string.IsNullOrEmpty(id)
			&& id.IndexOf("[[", StringComparison.Ordinal) < 0
			&& id.IndexOf('<') < 0;

		public override void OnEnter()
		{
			_fired = VM.FireTrigger(id, Instruction);
			if (_fired.Count == 0 && !string.IsNullOrEmpty(labelWhenEmpty))
			{
				Instruction.Jump(labelWhenEmpty);
				return;
			}

			if (!fireAndForget)
				VM.DetachFromScheduler(_fired);
		}

		public override bool OnTick(float deltaTime)
		{
			if (fireAndForget || _fired == null || _fired.Count == 0)
				return true;

			foreach (var ins in _fired)
			{
				if (ins == Instruction)
				{
					throw new InvalidOperationException($"{id} self-references the same script. Move it to other ysl.");
				}

				if (!ins.IsRunning) continue;

				VM.RunInline(ins, deltaTime); //run immediately
				if (ins.IsRunning)
					return false;
			}

			return true;
		}
	}
}
