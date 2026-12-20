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
using System.Collections.Concurrent;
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
	public Task DestroyInterruptsRunningScript() => RunAndDestroy(destroyBeforeRun: false);

	[TestMethod]
	public Task DestroyBeforeTheScriptStartsStopsTheScript() => RunAndDestroy(destroyBeforeRun: true);

	[TestMethod]
	public async Task UnrelatedCancellationInAnExitHandlerDoesNotSkipTheOtherHandlers()
	{
		const string scxml = """
							 <scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="start">
							   <state id="start">
							     <onexit><script>In('cancelled')</script></onexit>
							     <onexit><script>In('second')</script></onexit>
							   </state>
							 </scxml>
							 """;

		var calls = new ConcurrentQueue<string>();
		await using var container = await CreateContainer(
			scxml, new InStateCallback(id =>
									   {
										   calls.Enqueue(id);

										   return id == "cancelled" ? throw new OperationCanceledException("another operation") : true;
									   }));

		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();
		interpreter.TriggerDestroySignal();

		await Assert.ThrowsExactlyAsync<StateMachineDestroyedException>(async () => await interpreter.Run());

		Assert.AreEqual(expected: "cancelled,second", string.Join(separator: ",", calls));
	}

	[TestMethod]
	public async Task DestroyDuringTheExitHandlerOfANormalEndLetsTheHandlerFinish()
	{
		const string scxml = """
							 <scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="done">
							   <final id="done">
							     <onexit><script>In('first'); for (var i = 0; i != 10000; i++) { } In('last')</script></onexit>
							   </final>
							 </scxml>
							 """;

		var calls = new ConcurrentQueue<string>();
		IStateMachineInterpreter? interpreter = null;
		await using var container = await CreateContainer(
			scxml, new InStateCallback(id =>
									   {
										   calls.Enqueue(id);

										   if (id == "first")
										   {
											   interpreter!.TriggerDestroySignal();
										   }

										   return true;
									   }));

		interpreter = await container.GetRequiredService<IStateMachineInterpreter>();

		await interpreter.Run();

		Assert.AreEqual(expected: "first,last", string.Join(separator: ",", calls));
	}

	private static async Task<Container> CreateContainer(string scxml, IInStateController inStateController)
	{
		var services = new ServiceCollection();
		new ScxmlStringStateMachine(scxml).AddServices(services);
		var stateMachine = await services.BuildProvider().GetRequiredService<IStateMachine>();

		return Container.Create<EcmaScriptDataModelHandlerModule, StateMachineInterpreterModule>(s =>
																								 {
																									 s.AddModule<LoggingModule>();
																									 s.AddConstant(stateMachine);
																									 s.AddConstant(
																										 Mock.Of<IStateMachineSessionId>(static id => id.SessionId ==
																											 SessionId.FromString("test-session")));
																									 s.AddConstant(Mock.Of<IEventReader>());
																									 s.AddConstant(inStateController);
																								 });
	}

	private static async Task RunAndDestroy(bool destroyBeforeRun)
	{
		var script = new LoopingScript();

		await using var container = await CreateContainer(Scxml, script);
		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();

		if (destroyBeforeRun)
		{
			Destroy();
		}

		var run = Task.Run(async () => await interpreter.Run());

		if (!destroyBeforeRun)
		{
			// A run that fails before its script starts is reported below.
			await Task.WhenAny(script.Started, run);

			Destroy();
		}

		await Assert.ThrowsAsync<StateMachineDestroyedException>(async () => await run);

		Assert.IsFalse(script.Overran, message: "The script went on after the destroy signal.");

		void Destroy()
		{
			interpreter.TriggerDestroySignal();
			script.ExpectStop();
		}
	}

	private sealed class InStateCallback(Func<string, bool> callback) : IInStateController
	{
	#region Interface IInStateController

		public bool InState(IIdentifier id) => callback(id.Value);

	#endregion
	}

	/// <summary>
	///     Keeps the script in its loop. A script that still runs long after the destroy signal is let out, so the test ends
	///     without a time limit, which a busy machine would exceed.
	/// </summary>
	private sealed class LoopingScript : IInStateController
	{
		private const int CallsAfterDestroy = 100_000;

		private readonly TaskCompletionSource<bool> _started = new(TaskCreationOptions.RunContinuationsAsynchronously);

		private int _calls;

		private volatile bool _stopExpected;

		public Task Started => _started.Task;

		public bool Overran { get; private set; }

	#region Interface IInStateController

		public bool InState(IIdentifier id)
		{
			_started.TrySetResult(true);

			if (_stopExpected && ++_calls > CallsAfterDestroy)
			{
				Overran = true;
			}

			return Overran;
		}

	#endregion

		public void ExpectStop() => _stopExpected = true;
	}
}
