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
			.LimitRecursion(1024)
			.Constraint(_destroyConstraint)
			.Strict();

	// Jint stops a running script through its cancellation constraint when the machine is destroyed. Only the scripts that run at that
	// moment are stopped: a script that starts after the destroy, such as an exit handler, runs on.
	private T RunScript<T, TArg>(Func<TArg, T> run, TArg argument)
	{
		var token = DataModelController.DestroyToken;

		_destroyConstraint.Begin(Timeout.InfiniteTimeSpan, token.IsCancellationRequested ? CancellationToken.None : token);

		try
		{
			return run(argument);
		}
		finally
		{
			_destroyConstraint.End();
		}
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

			if (!_variableSet.TryGetValue(key, out var jsValue))
			{
				jsValue = key;

				_variableSet.Add(key, jsValue);
			}

			if (global.GetOwnProperty(jsValue) is not ProxyPropertyDescriptor)
			{
				global.DefineOwnProperty(jsValue, new ProxyPropertyDescriptor(JintEngine, dataModel, key));
			}
		}
	}

	public ValueTask<JsValue> Eval(EcmaScriptProgram program)
	{
		SyncRootVariables(DataModelController.DataModel);

		return new ValueTask<JsValue>(RunScript(static (state) => state.Engine.EvaluateAsync(state.Program.Script), (Engine: JintEngine, Program: program)));
	}

	public ValueTask Exec(EcmaScriptProgram program)
	{
		SyncRootVariables(DataModelController.DataModel);

		return new ValueTask(RunScript(static (state) => state.Engine.EvaluateAsync(state.Program.Script), (Engine: JintEngine, Program: program)));
	}

	public void Call(JsValue callable, params JsValue[] jsValues)
	{
		SyncRootVariables(DataModelController.DataModel);

		RunScript(static (state) => state.Engine.Call(state.Callable, state.Values), (Engine: JintEngine, Callable: callable, Values: jsValues));
	}

	public void SetValue(JsValue property, JsValue value)
	{
		SyncRootVariables(DataModelController.DataModel);

		JintEngine.Global.Set(property, value);
	}
}
