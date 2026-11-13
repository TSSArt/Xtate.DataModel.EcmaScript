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

using Xtate.DataTypes;

namespace Xtate.DataModel.EcmaScript.Internal;

internal class EcmaScriptObject(JsValue jsValue) : IObject
{
	public JsValue JsValue { get; } = jsValue;

#region Interface IObject

	/// <summary>
	///     Converts the value as the data model does, not with <see cref="JsValue.ToObject" />: that one returns the .NET
	///     wrapper of a data model array (a list of <see cref="JsValue" />), which <see cref="DataModelValue" /> cannot read.
	/// </summary>
	public object? ToObject() => EcmaScriptHelper.JsValueToDataModelValue(JsValue).ToObject();

#endregion
}
