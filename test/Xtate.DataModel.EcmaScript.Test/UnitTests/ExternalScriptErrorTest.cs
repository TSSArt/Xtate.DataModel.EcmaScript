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
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.Class;
using Xtate.DataModel.EcmaScript.DependencyInjection;
using Xtate.Interpreter;
using Xtate.Interpreter.DependencyInjection;
using Xtate.Interpreter.Services;
using Xtate.IoC;
using Xtate.Logging;
using Xtate.Logging.DependencyInjection;
using Xtate.Persistence;
using Xtate.Persistence.Services;
using Xtate.StateMachine;
using Xtate.StateMachine.Validator;
using Xtate.StateMachine.Validator.Services;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

[TestClass]
public class ExternalScriptErrorTest
{
	[TestMethod]
	public async Task MissingScriptFileFailsTheRunWithTheIoError()
	{
		await WithScriptFolder(async folder =>
							   {
								   var exception = await RunAndCatch(Machine(ScriptElement(folder, name: "missing.js")));

								   Assert.IsTrue(Flatten(exception).Any(e => e is IOException), exception.ToString());
							   });
	}

	[TestMethod]
	public async Task MissingScriptFileIsNotHiddenByValidationErrors()
	{
		await WithScriptFolder(async folder =>
							   {
								   var exception = await RunAndCatch(Machine(ScriptElement(folder, name: "missing.js"), transition: "<transition target='nowhere'/>"), collectErrors: true);

								   Assert.IsTrue(Flatten(exception).Any(e => e is IOException), exception.ToString());
							   });
	}

	[TestMethod]
	public async Task MissingScriptFileIsNotHiddenByValidationErrorsInAPersistedMachine()
	{
		await WithScriptFolder(async folder =>
							   {
								   var scxml = Machine(ScriptElement(folder, name: "missing.js"), transition: "<transition target='nowhere'/>");
								   await using var container = await CreateContainer(scxml, collectErrors: true);

								   var getter = new PersistedInterpreterModelGetter
												{
													Logger = Mock.Of<ILogger<PersistedInterpreterModelGetter>>(),
													StateMachineSessionId = Mock.Of<IStateMachineSessionId>(),
													StateMachineLocation = null, StateMachineArguments = null, StateMachineHostData = null, StateMachineInheritedInvokeData = null,
													InterpreterModelBuilder = await container.GetRequiredService<InterpreterModelBuilder>(),
													ErrorProcessor = await container.GetRequiredService<IErrorProcessor>(),
													TransactionalStorage = Mock.Of<ITransactionalStorage>()
												};

								   var exception = await Assert.ThrowsExactlyAsync<StateMachineValidationException>(async () => await getter.GetInterpreterModel());

								   Assert.IsTrue(Flatten(exception).Any(e => e is IOException), exception.ToString());
							   });
	}

	[TestMethod]
	public async Task SyntaxErrorInExternalScriptIsReportedAsValidationError()
	{
		await WithScriptFolder(async folder =>
							   {
								   File.WriteAllText(Path.Combine(folder, path2: "broken.js"), contents: "var x = ;");

								   var exception = await RunAndCatch(Machine(ScriptElement(folder, name: "broken.js")));

								   Assert.IsTrue(Flatten(exception).Any(e => e is StateMachineValidationException), exception.ToString());
							   });
	}

	private static string ScriptElement(string folder, string name) => $"<script src='{new Uri(Path.Combine(folder, name)).AbsoluteUri}'/>";

	private static async Task WithScriptFolder(Func<string, Task> test)
	{
		var folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(folder);

		try
		{
			await test(folder);
		}
		finally
		{
			Directory.Delete(folder, recursive: true);
		}
	}

	private static string Machine(string onEntry, string transition = "<transition target='done'/>") =>
		$"""
		 <scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="start">
		   <state id="start">
		     <onentry>{onEntry}</onentry>
		     {transition}
		   </state>
		   <final id="done"/>
		 </scxml>
		 """;

	private static IEnumerable<Exception> Flatten(Exception exception)
	{
		for (var current = exception; current is not null; current = current.InnerException)
		{
			yield return current;
		}
	}

	private static async Task<Exception> RunAndCatch(string scxml, bool collectErrors = false)
	{
		try
		{
			await Run(scxml, collectErrors);
		}
		catch (Exception exception)
		{
			return exception;
		}

		Assert.Fail("The run did not fail.");

		throw new InvalidOperationException();
	}

	private static async Task Run(string scxml, bool collectErrors)
	{
		await using var container = await CreateContainer(scxml, collectErrors);

		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();

		await interpreter.Run();
	}

	private static async Task<Container> CreateContainer(string scxml, bool collectErrors)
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

																									 if (collectErrors)
																									 {
																										 s.AddSharedImplementationSync<DetailedErrorProcessor>(SharedWithin.Container)
																										  .For<IErrorProcessor>();
																									 }
																								 });
	}
}
