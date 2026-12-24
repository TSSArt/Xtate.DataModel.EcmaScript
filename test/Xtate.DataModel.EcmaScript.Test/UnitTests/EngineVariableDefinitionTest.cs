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

#if NET
using System;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.DataModel.EcmaScript.Internal;
using Xtate.DataModel.EcmaScript.Services;
using Xtate.DataTypes;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

[TestClass]
public class EngineVariableDefinitionTest
{
	[TestMethod]
	public async Task ScriptCostsTheSameWithAnyNumberOfVariables()
	{
		var few = await AllocatedByOneScript(variables: 1);
		var many = await AllocatedByOneScript(variables: 200);

		Assert.IsLessThan(few + 10_000, many, message: "A variable is defined once, not again for every script.");
	}

	[TestMethod]
	public async Task VariableRemovedAndAddedAgain_IsVisibleWithItsNewValue()
	{
		var dataModel = new DataModelList { ["name"] = "first" };
		var engine = CreateEngine(dataModel);

		Assert.AreEqual(expected: "first", (await engine.Eval(Compile("name"))).ToString());

		dataModel.RemoveFirst(key: "name", caseInsensitive: false);
		Assert.AreEqual(expected: "undefined", (await engine.Eval(Compile("typeof name"))).ToString());

		dataModel["name"] = "second";
		Assert.AreEqual(expected: "second", (await engine.Eval(Compile("name"))).ToString());

		await engine.Exec(Compile("name = 'third'"));
		Assert.AreEqual(expected: "third", dataModel["name"].AsString());
	}

	private static async Task<long> AllocatedByOneScript(int variables)
	{
		var dataModel = new DataModelList();

		for (var i = 0; i < variables; i++)
		{
			dataModel["variable" + i] = i;
		}

		var engine = CreateEngine(dataModel);
		var program = Compile("variable0");

		await engine.Eval(program);

		// The script completes synchronously on this thread: nothing in it waits.
		var before = GC.GetAllocatedBytesForCurrentThread();

		await engine.Eval(program);

		return GC.GetAllocatedBytesForCurrentThread() - before;
	}

	private static EcmaScriptEngine CreateEngine(DataModelList dataModel) =>
		new()
		{
			DataModelController = Mock.Of<IDataModelController>(controller => controller.DataModel == dataModel),
			InStateController = Mock.Of<IInStateController>()
		};

	private static EcmaScriptProgram Compile(string source) => EcmaScriptProgram.ParseScript(source);
}
#endif
