// Copyright © 2019-2026 Sergii Artemenko
// 
// This file is part of the Xtate project. <https://xtate.net/>
// 
// This program is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as published
// by the Free Software Foundation, either version 3 of the License, or
// (at your option) any later version.
// 
// This program is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
// 
// You should have received a copy of the GNU Affero General Public License
// along with this program.  If not, see <https://www.gnu.org/licenses/>.

using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.Class;
using Xtate.DataModel.EcmaScript.DependencyInjection;
using Xtate.Interpreter;
using Xtate.Interpreter.DependencyInjection;
using Xtate.IoC;
using Xtate.Logging.DependencyInjection;
using Xtate.StateMachine;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

[TestClass]
public class ScriptDestroyTest
{
	private const string Scxml = """
							   <scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="start">
							     <state id="start">
							       <onentry><script>while (!In('release')) { }</script></onentry>
							       <transition target="done"/>
							     </state>
							     <final id="done"/>
							   </scxml>
							   """;

	[TestMethod]
	[Ignore("EcmaScriptEngine: a script has no timeout, step limit or cancellation, so a destroy of the machine cannot interrupt a running script: Run keeps going until the script ends by itself.")]
	public async Task DestroyInterruptsRunningScript()
	{
		var script = new LoopingScript();

		var services = new ServiceCollection();
		new ScxmlStringStateMachine(Scxml).AddServices(services);
		var stateMachine = await services.BuildProvider().GetRequiredService<IStateMachine>();

		await using var container = Container.Create<EcmaScriptDataModelHandlerModule, StateMachineInterpreterModule>(
			s =>
			{
				s.AddModule<LoggingModule>();
				s.AddConstant(stateMachine);
				s.AddConstant(Mock.Of<IEventReader>());
				s.AddConstant<IInStateController>(script);
			});

		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();
		var run = Task.Run(async () => await interpreter.Run());

		try
		{
			Assert.IsTrue(script.Started.Wait(TimeSpan.FromSeconds(30)), "The script did not start.");

			interpreter.TriggerDestroySignal();

			var ended = await Task.Run(() => run.Wait(TimeSpan.FromSeconds(5)));

			Assert.IsTrue(ended, "The script was still running 5 seconds after the destroy signal.");
		}
		finally
		{
			script.Release();

			try
			{
				await run;
			}
			catch (StateMachineDestroyedException) { }
		}
	}

	private sealed class LoopingScript : IInStateController
	{
		private volatile bool _released;

		public ManualResetEventSlim Started { get; } = new();

	#region Interface IInStateController

		public bool InState(IIdentifier id)
		{
			Started.Set();

			return _released;
		}

	#endregion

		public void Release() => _released = true;
	}
}
