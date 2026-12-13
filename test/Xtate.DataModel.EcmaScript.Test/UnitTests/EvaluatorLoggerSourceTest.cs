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
using Xtate.DataModel.Services;
using Xtate.Interpreter;
using Xtate.Interpreter.DependencyInjection;
using Xtate.IoC;
using Xtate.Logging;
using Xtate.Logging.DependencyInjection;
using Xtate.Logging.Provider;
using Xtate.StateMachine;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

[TestClass]
public class EvaluatorLoggerSourceTest
{
	[TestMethod]
	[Ignore("DefaultInlineContentEvaluator: declares Deferred<ILogger<IInlineContent>>, so the warning about content that cannot be parsed has the interface as its source instead of the declaring class.")]
	public async Task InlineContentParseWarningHasDeclaringClassAsSource()
	{
		var records = await Run("""
								<scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript">
								  <datamodel><data id="data">{not json</data></datamodel>
								  <final id="done"/>
								</scxml>
								""");

		var warning = records.Single(static r => r.Level == Level.Warning);

		Assert.AreEqual(typeof(DefaultInlineContentEvaluator), warning.Source);
	}

	[TestMethod]
	[Ignore("DefaultContentBodyEvaluator: declares Deferred<ILogger<IContentBody>>, so the warning about content that cannot be parsed has the interface as its source instead of the declaring class.")]
	public async Task ContentBodyParseWarningHasDeclaringClassAsSource()
	{
		var records = await Run("""
								<scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript">
								  <final id="done"><donedata><content>{not json</content></donedata></final>
								</scxml>
								""");

		var warning = records.Single(static r => r.Level == Level.Warning);

		Assert.AreEqual(typeof(DefaultContentBodyEvaluator), warning.Source);
	}

	private static async Task<Record[]> Run(string scxml)
	{
		var provider = new RecordingLogProvider();

		var services = new ServiceCollection();
		new ScxmlStringStateMachine(scxml).AddServices(services);
		var stateMachine = await services.BuildProvider().GetRequiredService<IStateMachine>();

		await using var container = Container.Create<EcmaScriptDataModelHandlerModule, StateMachineInterpreterModule>(
			s =>
			{
				s.AddModule<LoggingModule>();
				s.AddConstant(stateMachine);
				s.AddConstant(Mock.Of<IEventReader>());
				s.AddConstant<ILogProvider>(provider);
			});

		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();

		await interpreter.Run();

		return provider.Records.ToArray();
	}

	private sealed record Record(Type Source, Level Level, string? Message);

	private sealed class RecordingLogProvider : ILogProvider
	{
		private readonly ConcurrentQueue<Record> _records = new();

		public IEnumerable<Record> Records => _records;

	#region Interface ILogProvider

		public bool IsEnabled(Type source, Level level) => level is Level.Warning or Level.Error;

		public ValueTask Write(Type source,
							   Level level,
							   int eventId,
							   string? message,
							   IEnumerable<LoggingParameter>? parameters = null)
		{
			_records.Enqueue(new Record(source, level, message));

			return default;
		}

	#endregion
	}
}
