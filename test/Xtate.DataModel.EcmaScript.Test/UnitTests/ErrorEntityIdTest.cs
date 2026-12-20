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
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.Class;
using Xtate.DataModel.EcmaScript.DependencyInjection;
using Xtate.Interpreter;
using Xtate.Interpreter.DependencyInjection;
using Xtate.IoC;
using Xtate.Logging;
using Xtate.Logging.DependencyInjection;
using Xtate.Logging.Provider;
using Xtate.StateMachine;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

[TestClass]
public class ErrorEntityIdTest
{
	[TestMethod]
	public async Task ErrorInScriptNamesTheEntity()
	{
		var message = await RunAndGetErrorMessage(
			"""
			<scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="start">
			  <state id="start">
			    <onentry><script>missingVariable.member;</script></onentry>
			    <transition target="done"/>
			  </state>
			  <final id="done"/>
			</scxml>
			""");

		Assert.IsFalse(message.Contains("[]"), message);
	}

	private static async Task<string> RunAndGetErrorMessage(string scxml)
	{
		var provider = new RecordingLogProvider();

		var services = new ServiceCollection();
		new ScxmlStringStateMachine(scxml).AddServices(services);
		var stateMachine = await services.BuildProvider().GetRequiredService<IStateMachine>();

		await using var container = Container.Create<EcmaScriptDataModelHandlerModule, StateMachineInterpreterModule>(s =>
																													  {
																														  s.AddModule<LoggingModule>();
																														  s.AddConstant(stateMachine);
																														  s.AddConstant(
																															  Mock.Of<IStateMachineSessionId>(static id => id.SessionId ==
																																  SessionId.FromString("test-session")));
																														  s.AddConstant(Mock.Of<IEventReader>());
																														  s.AddConstant<ILogProvider>(provider);
																													  });

		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();

		await Assert.ThrowsAsync<StateMachineDestroyedException>(async () => await interpreter.Run());

		return provider.Messages.Single(static m => m.Contains(value: "error in entity", StringComparison.OrdinalIgnoreCase));
	}

	private sealed class RecordingLogProvider : ILogProvider
	{
		private readonly ConcurrentQueue<string> _messages = new();

		public IEnumerable<string> Messages => _messages;

	#region Interface ILogProvider

		public bool IsEnabled(Type source, Level level) => level == Level.Error;

		public ValueTask Write(Type source,
							   Level level,
							   int eventId,
							   string? message,
							   IEnumerable<LoggingParameter>? parameters = null)
		{
			_messages.Enqueue(message ?? string.Empty);

			return default;
		}

	#endregion
	}
}
