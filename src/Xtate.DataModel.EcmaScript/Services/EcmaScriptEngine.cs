// Copyright © 2019-2027 Sergii Artemenko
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

using System.Globalization;
using System.Threading;
using Jint.Constraints;
using Jint.Runtime.Descriptors;
using Xtate.DataModel.EcmaScript.Internal;
using Xtate.DataTypes;
using Identifier = Xtate.StateMachine.Identifier;

namespace Xtate.DataModel.EcmaScript.Services;

public class EcmaScriptEngine
{
	private static readonly JsValue In = @"In";

	private readonly OperationDeadlineConstraint _destroyConstraint = new();

	private readonly Dictionary<string, JsValue> _variableSet = [];

	public EcmaScriptEngine()
	{
		JintEngine = new Engine(SetEngineOptions);

		var global = JintEngine.Global;

		global.DefineOwnProperty(In, new PropertyDescriptor(JsValue.FromObject(JintEngine, new Func<string, bool>(InState)), writable: false, enumerable: false, configurable: false));
	}

	internal Engine JintEngine { get; }

	public required IDataModelController DataModelController { private get; [SetByIoC] init; }

	public required IInStateController InStateController { private get; [SetByIoC] init; }

	private void SetEngineOptions(Options options) =>
		options
			.Culture(CultureInfo.InvariantCulture)
			.UseLocalization() // Without it, Intl and toLocaleString write English only.
			.LimitRecursion(1024)
			.Constraint(_destroyConstraint)
			.Strict();

	private void BeginScript()
	{
		// Jint stops the script through this constraint when the machine is destroyed.
		_destroyConstraint.Begin(Timeout.InfiniteTimeSpan, DataModelController.DestroyToken);

		SyncRootVariables(DataModelController.DataModel);
	}

	private bool InState(string state) => InStateController.InState((Identifier)state);

	private void SyncRootVariables(DataModelList dataModel)
	{
		var global = JintEngine.Global;
		List<JsValue>? toRemove = null;

		foreach (var (name, jsValue) in _variableSet)
		{
			if (!dataModel.TryGet(name, caseInsensitive: false, out _))
			{
				toRemove ??= [];
				toRemove.Add(jsValue);
			}
		}

		if (toRemove is not null)
		{
			foreach (var property in toRemove)
			{
				_variableSet.Remove(property.ToString());
				global.RemoveOwnProperty(property);
			}
		}

		foreach (var (key, _) in dataModel.KeyValues)
		{
			if (string.IsNullOrEmpty(key))
			{
				continue;
			}

			// The property reads and writes the data model itself: it is defined once, for as long as the variable exists.
			if (!_variableSet.ContainsKey(key))
			{
				JsValue jsValue = key;

				_variableSet.Add(key, jsValue);
				global.DefineOwnProperty(jsValue, new ProxyPropertyDescriptor(JintEngine, dataModel, key));
			}
		}
	}

	public ValueTask<JsValue> Eval(EcmaScriptProgram program)
	{
		BeginScript();

		return new ValueTask<JsValue>(JintEngine.EvaluateAsync(program.Script));
	}

	public ValueTask Exec(EcmaScriptProgram program)
	{
		BeginScript();

		return new ValueTask(JintEngine.EvaluateAsync(program.Script));
	}

	public void Call(JsValue callable, params JsValue[] jsValues)
	{
		BeginScript();

		JintEngine.Call(callable, jsValues);
	}

	public void SetValue(JsValue property, JsValue value)
	{
		BeginScript();

		JintEngine.Global.Set(property, value);
	}
}
