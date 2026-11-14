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
using System.Linq;
using System.Security;
using System.Threading.Tasks;
using JetBrains.Annotations;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Moq;
using Xtate.Class;
using Xtate.DataModel.EcmaScript.DependencyInjection;
using Xtate.DataTypes;
using Xtate.Interpreter;
using Xtate.Interpreter.DependencyInjection;
using Xtate.IoC;
using Xtate.Logging;
using Xtate.Logging.DependencyInjection;
using Xtate.Logging.Provider;
using Xtate.StateMachine;

namespace Xtate.DataModel.EcmaScript.Test.UnitTests;

/// <summary>
///     Checks that the standard ECMAScript built-ins provided by Jint are reachable from SCXML expressions.
///     Each expression must evaluate to <c>true</c>; it is assigned inside a state machine with the ecmascript
///     data model, and the machine finishes in the <c>pass</c> final state only when the value is exactly <c>true</c>.
/// </summary>
[TestClass]
public class StandardBuiltInsScxmlTest
{
	private const string Pass = "pass";

	[TestMethod]
	[DataRow("parseInt('42', 10) === 42", DisplayName = "parseInt")]
	[DataRow("parseFloat('3.5') === 3.5", DisplayName = "parseFloat")]
	[DataRow("isNaN(NaN) && !isNaN(1)", DisplayName = "isNaN")]
	[DataRow("isFinite(1) && !isFinite(Infinity)", DisplayName = "isFinite")]
	[DataRow("encodeURIComponent('a b&c') === 'a%20b%26c'", DisplayName = "encodeURIComponent")]
	[DataRow("decodeURIComponent('a%20b') === 'a b'", DisplayName = "decodeURIComponent")]
	[DataRow("encodeURI('http://x/a b') === 'http://x/a%20b'", DisplayName = "encodeURI")]
	[DataRow("decodeURI('a%20b') === 'a b'", DisplayName = "decodeURI")]
	[DataRow("typeof globalThis === 'object'", DisplayName = "globalThis")]
	public Task GlobalFunctions(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("Math.max(1, 5, 3) === 5", DisplayName = "Math.max")]
	[DataRow("Math.min(1, 5, 3) === 1", DisplayName = "Math.min")]
	[DataRow("Math.abs(-2) === 2", DisplayName = "Math.abs")]
	[DataRow("Math.round(2.5) === 3 && Math.floor(2.7) === 2 && Math.ceil(2.1) === 3", DisplayName = "Math.round/floor/ceil")]
	[DataRow("Math.trunc(-2.7) === -2 && Math.sign(-3) === -1", DisplayName = "Math.trunc/sign")]
	[DataRow("Math.pow(2, 10) === 1024 && 2 ** 10 === 1024", DisplayName = "Math.pow and **")]
	[DataRow("Math.sqrt(16) === 4 && Math.cbrt(27) === 3", DisplayName = "Math.sqrt/cbrt")]
	[DataRow("Math.hypot(3, 4) === 5", DisplayName = "Math.hypot")]
	[DataRow("Math.random() >= 0 && Math.random() < 1", DisplayName = "Math.random")]
	[DataRow("Math.PI > 3.14 && Math.PI < 3.15", DisplayName = "Math.PI")]
	public Task MathObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("Number.isInteger(5) && !Number.isInteger(5.5)", DisplayName = "Number.isInteger")]
	[DataRow("Number.isSafeInteger(Number.MAX_SAFE_INTEGER)", DisplayName = "Number.MAX_SAFE_INTEGER")]
	[DataRow("Number('12') === 12 && Number.parseFloat('1.5') === 1.5", DisplayName = "Number conversion")]
	[DataRow("(1234.5678).toFixed(2) === '1234.57'", DisplayName = "Number.prototype.toFixed")]
	[DataRow("(255).toString(16) === 'ff'", DisplayName = "Number.prototype.toString(radix)")]
	[DataRow("(0.000123).toExponential(1) === '1.2e-4'", DisplayName = "Number.prototype.toExponential")]
	[DataRow("(1234.5).toLocaleString() === '1,234.5'", DisplayName = "Number.prototype.toLocaleString (invariant culture)")]
	[DataRow("typeof 10n === 'bigint' && (2n ** 64n).toString() === '18446744073709551616'", DisplayName = "BigInt")]
	[DataRow("Boolean('x') === true && Boolean('') === false", DisplayName = "Boolean")]
	public Task NumberAndBigInt(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("'abc'.toUpperCase() === 'ABC' && 'ABC'.toLowerCase() === 'abc'", DisplayName = "toUpperCase/toLowerCase")]
	[DataRow("'  x  '.trim() === 'x' && '  x'.trimStart() === 'x' && 'x  '.trimEnd() === 'x'", DisplayName = "trim")]
	[DataRow("'5'.padStart(3, '0') === '005' && '5'.padEnd(3, '-') === '5--'", DisplayName = "padStart/padEnd")]
	[DataRow("'a-b-c'.split('-').length === 3", DisplayName = "split")]
	[DataRow("'a-b-c'.replaceAll('-', '+') === 'a+b+c'", DisplayName = "replaceAll")]
	[DataRow("'hello'.includes('ell') && 'hello'.startsWith('he') && 'hello'.endsWith('lo')", DisplayName = "includes/startsWith/endsWith")]
	[DataRow("'abc'.at(-1) === 'c' && 'abc'.charAt(1) === 'b' && 'abc'.charCodeAt(0) === 97", DisplayName = "at/charAt/charCodeAt")]
	[DataRow("'ab'.repeat(3) === 'ababab'", DisplayName = "repeat")]
	[DataRow("'hello'.slice(1, 3) === 'el' && 'hello'.substring(1, 3) === 'el'", DisplayName = "slice/substring")]
	[DataRow("'hello'.indexOf('l') === 2 && 'hello'.lastIndexOf('l') === 3", DisplayName = "indexOf/lastIndexOf")]
	[DataRow("String.fromCharCode(72, 105) === 'Hi' && String.fromCodePoint(128512).codePointAt(0) === 128512", DisplayName = "fromCharCode/fromCodePoint")]
	[DataRow("`a${1 + 1}b` === 'a2b'", DisplayName = "template literal")]
	[DataRow("String.raw`a\\nb` === 'a\\\\nb'", DisplayName = "String.raw")]
	[DataRow("'e\\u0301'.normalize('NFC') === '\\u00e9'", DisplayName = "normalize")]
	public Task StringObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("[1, 2, 3].map(x => x * 2).join() === '2,4,6'", DisplayName = "map/join")]
	[DataRow("[1, 2, 3, 4].filter(x => x % 2 === 0).length === 2", DisplayName = "filter")]
	[DataRow("[1, 2, 3].reduce((a, b) => a + b, 0) === 6 && [1, 2, 3].reduceRight((a, b) => a + b) === 6", DisplayName = "reduce/reduceRight")]
	[DataRow("[5, 7, 9].find(x => x > 6) === 7 && [5, 7, 9].findIndex(x => x > 6) === 1", DisplayName = "find/findIndex")]
	[DataRow("[5, 7, 9].findLast(x => x > 6) === 9 && [5, 7, 9].findLastIndex(x => x > 6) === 2", DisplayName = "findLast/findLastIndex")]
	[DataRow("[1, 2, 3].includes(2) && [1, 2, 3].indexOf(3) === 2", DisplayName = "includes/indexOf")]
	[DataRow("[1, 2, 3].some(x => x > 2) && [1, 2, 3].every(x => x > 0)", DisplayName = "some/every")]
	[DataRow("[1, [2, [3, [4]]]].flat(Infinity).length === 4 && [1, 2].flatMap(x => [x, x]).length === 4", DisplayName = "flat/flatMap")]
	[DataRow("[1, 2, 3].at(-1) === 3", DisplayName = "at")]
	[DataRow("Array.from({ length: 3 }, (_, i) => i).join() === '0,1,2'", DisplayName = "Array.from")]
	[DataRow("Array.of(7, 8).length === 2 && Array.isArray([]) && !Array.isArray({})", DisplayName = "Array.of/isArray")]
	[DataRow("[3, 1, 2].sort((a, b) => a - b).join() === '1,2,3' && [1, 2].reverse().join() === '2,1'", DisplayName = "sort/reverse")]
	[DataRow("[3, 1, 2].toSorted().join() === '1,2,3' && [1, 2].toReversed().join() === '2,1'", DisplayName = "toSorted/toReversed")]
	[DataRow("[1, 2, 3].with(1, 9).join() === '1,9,3' && [1, 2, 3].toSpliced(1, 1).join() === '1,3'", DisplayName = "with/toSpliced")]
	[DataRow("new Array(3).fill(0).join() === '0,0,0' && [1, 2, 3, 4].slice(1, 3).join() === '2,3'", DisplayName = "fill/slice")]
	[DataRow("[...'abc'].length === 3 && [...[1, 2], ...[3]].length === 3", DisplayName = "spread")]
	[DataRow("[...['a', 'b'].entries()][1][0] === 1 && [...['a', 'b'].keys()].join() === '0,1'", DisplayName = "entries/keys")]
	public Task ArrayObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("Object.keys({ a: 1, b: 2 }).join() === 'a,b'", DisplayName = "Object.keys")]
	[DataRow("Object.values({ a: 1, b: 2 }).join() === '1,2'", DisplayName = "Object.values")]
	[DataRow("Object.entries({ a: 1 })[0].join() === 'a,1'", DisplayName = "Object.entries")]
	[DataRow("Object.fromEntries([['a', 1]]).a === 1", DisplayName = "Object.fromEntries")]
	[DataRow("Object.assign({}, { a: 1 }, { b: 2 }).b === 2 && ({ ...{ a: 1 }, b: 2 }).a === 1", DisplayName = "Object.assign/spread")]
	[DataRow("Object.isFrozen(Object.freeze({})) && Object.isSealed(Object.seal({}))", DisplayName = "Object.freeze/seal")]
	[DataRow("Object.getPrototypeOf(Object.create(null)) === null", DisplayName = "Object.create/getPrototypeOf")]
	[DataRow("Object.hasOwn({ a: 1 }, 'a') && ({ a: 1 }).hasOwnProperty('a')", DisplayName = "Object.hasOwn")]
	[DataRow("Object.groupBy([1, 2, 3], x => x % 2 ? 'odd' : 'even').odd.length === 2", DisplayName = "Object.groupBy")]
	[DataRow("Object.is(NaN, NaN) && !Object.is(0, -0)", DisplayName = "Object.is")]
	[DataRow("(() => { const { a, b: [c] } = { a: 1, b: [2] }; return a + c === 3; })()", DisplayName = "destructuring")]
	[DataRow("({ a: { b: null } }).a?.b?.c === undefined && (null ?? 'd') === 'd'", DisplayName = "optional chaining and ??")]
	public Task ObjectObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("JSON.stringify({ a: [1, 'x', true, null] }) === '{\"a\":[1,\"x\",true,null]}'", DisplayName = "JSON.stringify")]
	[DataRow("JSON.parse('{\"a\":{\"b\":[1,2]}}').a.b[1] === 2", DisplayName = "JSON.parse")]
	[DataRow("JSON.stringify({ a: 1 }, null, 2).includes('\\n  \"a\": 1')", DisplayName = "JSON.stringify indented")]
	[DataRow("JSON.parse('[1,2]', (k, v) => typeof v === 'number' ? v * 10 : v)[1] === 20", DisplayName = "JSON.parse reviver")]
	public Task JsonObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("new Date(Date.UTC(2020, 0, 2)).toISOString() === '2020-01-02T00:00:00.000Z'", DisplayName = "Date.UTC/toISOString")]
	[DataRow("new Date('2020-01-02T03:04:05Z').getUTCHours() === 3", DisplayName = "Date parse/getUTCHours")]
	[DataRow("typeof Date.now() === 'number' && Date.now() > 0", DisplayName = "Date.now")]
	[DataRow("new Date(0).getTime() === 0 && Date.parse('1970-01-01T00:00:01Z') === 1000", DisplayName = "getTime/Date.parse")]
	[DataRow("JSON.stringify(new Date(0)) === '\"1970-01-01T00:00:00.000Z\"'", DisplayName = "Date.prototype.toJSON")]
	public Task DateObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("/^a+b$/.test('aaab')", DisplayName = "RegExp.test")]
	[DataRow("/(\\d+)-(\\d+)/.exec('10-20')[2] === '20'", DisplayName = "RegExp.exec")]
	[DataRow("'2020-01-02'.match(/(?<y>\\d{4})-(?<m>\\d{2})/).groups.m === '01'", DisplayName = "named groups")]
	[DataRow("[...'a1b2'.matchAll(/\\d/g)].length === 2", DisplayName = "matchAll")]
	[DataRow("'a.b.c'.replace(/\\./g, '/') === 'a/b/c'", DisplayName = "replace with regex")]
	[DataRow("new RegExp('x', 'gi').flags === 'gi' && /a.b/s.test('a\\nb')", DisplayName = "RegExp ctor and flags")]
	[DataRow("/(?<=\\$)\\d+/.exec('cost $42')[0] === '42'", DisplayName = "lookbehind")]
	public Task RegExpObject(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("new Map([['a', 1]]).get('a') === 1 && new Map([['a', 1]]).size === 1", DisplayName = "Map")]
	[DataRow("new Set([1, 1, 2]).size === 2 && new Set([1]).has(1)", DisplayName = "Set")]
	[DataRow("[...new Set([3, 3, 4])].join() === '3,4'", DisplayName = "Set spread")]
	[DataRow("(() => { const k = {}; const m = new WeakMap([[k, 1]]); return m.get(k) === 1; })()", DisplayName = "WeakMap")]
	[DataRow("(() => { const k = {}; return new WeakSet([k]).has(k); })()", DisplayName = "WeakSet")]
	[DataRow("(() => { const k = {}; return new WeakRef(k).deref() === k; })()", DisplayName = "WeakRef")]
	[DataRow("Map.groupBy([1, 2, 3], x => x % 2).get(1).length === 2", DisplayName = "Map.groupBy")]
	public Task Collections(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("typeof Symbol('s') === 'symbol' && Symbol.for('k') === Symbol.for('k')", DisplayName = "Symbol")]
	[DataRow("typeof Symbol.iterator === 'symbol'", DisplayName = "Symbol.iterator")]
	[DataRow("new Proxy({}, { get: (t, p) => p + '!' }).x === 'x!'", DisplayName = "Proxy")]
	[DataRow("Reflect.has({ a: 1 }, 'a') && Reflect.ownKeys({ a: 1, b: 2 }).length === 2", DisplayName = "Reflect")]
	[DataRow("new Uint8Array([1, 2, 300])[2] === 44 && new Float64Array(2).length === 2", DisplayName = "typed arrays")]
	[DataRow("new DataView(new ArrayBuffer(4)).byteLength === 4", DisplayName = "ArrayBuffer/DataView")]
	[DataRow("typeof Promise.resolve(1).then === 'function'", DisplayName = "Promise")]
	[DataRow("new Error('m').message === 'm' && new TypeError('t') instanceof Error && new RangeError() instanceof Error", DisplayName = "Error types")]
	[DataRow("(() => { try { null.x; return false; } catch (e) { return e instanceof TypeError; } })()", DisplayName = "try/catch")]
	[DataRow("[...(function* () { yield 1; yield 2; })()].join() === '1,2'", DisplayName = "generators")]
	[DataRow("(() => { class A { #v = 2; get v() { return this.#v; } static s() { return 3; } } return new A().v + A.s() === 5; })()", DisplayName = "classes and private fields")]
	[DataRow("typeof (async () => 1)().then === 'function'", DisplayName = "async functions")]
	public Task OtherBuiltIns(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("[1, 2, 3].values().filter(x => x > 1).map(x => x * 2).toArray().join() === '4,6'", DisplayName = "iterator helpers")]
	[DataRow("[...Iterator.from({ i: 0, next() { return this.i < 3 ? { value: this.i++, done: false } : { done: true, value: undefined }; } }).take(2)].join() === '0,1'", DisplayName = "Iterator.from/take")]
	[DataRow("[...new Set([1, 2]).union(new Set([3]))].join() === '1,2,3' && [...new Set([1, 2]).intersection(new Set([2, 3]))].join() === '2'", DisplayName = "Set union/intersection")]
	[DataRow("[...new Set([1, 2]).difference(new Set([2]))].join() === '1' && new Set([1]).isSubsetOf(new Set([1, 2]))", DisplayName = "Set difference/isSubsetOf")]
	[DataRow("Uint8Array.fromBase64('aGk=').join() === '104,105' && new Uint8Array([104, 105]).toBase64() === 'aGk='", DisplayName = "Uint8Array base64")]
	[DataRow("Uint8Array.fromHex('ff00').join() === '255,0' && new Uint8Array([255, 0]).toHex() === 'ff00'", DisplayName = "Uint8Array hex")]
	[DataRow("new Map().getOrInsert('k', 1) === 1 && new Map().getOrInsertComputed('k', () => 5) === 5", DisplayName = "Map getOrInsert")]
	[DataRow("(() => { const log = []; { using s = new DisposableStack(); s.defer(() => log.push('d')); } return log.join() === 'd'; })()", DisplayName = "using/DisposableStack")]
	[DataRow("RegExp.escape('a.b').endsWith('\\\\.b') && new RegExp(RegExp.escape('1+1')).test('1+1')", DisplayName = "RegExp.escape")]
	[DataRow("Math.sumPrecise([1e20, 0.1, -1e20]) === 0.1", DisplayName = "Math.sumPrecise")]
	[DataRow("Error.isError(new TypeError()) && !Error.isError({ message: 'x' })", DisplayName = "Error.isError")]
	[DataRow("typeof Promise.withResolvers().resolve === 'function' && typeof Promise.try(() => 1).then === 'function'", DisplayName = "Promise.withResolvers/try")]
	[DataRow("JSON.stringify({ big: JSON.rawJSON('12345678901234567890') }) === '{\"big\":12345678901234567890}'", DisplayName = "JSON.rawJSON")]
	[DataRow("!'a\\uD800'.isWellFormed() && 'a\\uD800'.toWellFormed() === 'a\\uFFFD'", DisplayName = "String isWellFormed/toWellFormed")]
	[DataRow("(() => { const b = new ArrayBuffer(1, { maxByteLength: 4 }); b.resize(4); return b.byteLength === 4 && b.transfer(2).byteLength === 2 && b.detached; })()", DisplayName = "resizable/transferable ArrayBuffer")]
	[DataRow("Promise.any.length === 1 && new AggregateError([new Error('e')]).errors.length === 1", DisplayName = "Promise.any/AggregateError")]
	[DataRow("new ShadowRealm().evaluate('1 + 2') === 3", DisplayName = "ShadowRealm.evaluate")]
	[DataRow("(() => { new ShadowRealm().evaluate('globalThis.leaked = 1'); return typeof leaked === 'undefined'; })()", DisplayName = "ShadowRealm isolation")]
	public Task NewerStandards(string expression) => AssertTrue(expression);

#if !NETFRAMEWORK
	[TestMethod]
	[DataRow("Math.f16round(1.337) === 1.3369140625", DisplayName = "rounds to nearest")]
	[DataRow("Math.f16round(65504) === 65504 && Math.f16round(65519.99) === 65504", DisplayName = "largest finite")]
	[DataRow("Math.f16round(65520) === Infinity && Math.f16round(-1e6) === -Infinity", DisplayName = "overflow")]
	[DataRow("Math.f16round(2 ** -14) === 2 ** -14 && Math.f16round(2 ** -24) === 2 ** -24", DisplayName = "smallest normal and subnormal")]
	[DataRow("Math.f16round(3 * 2 ** -26) === 2 ** -24 && Math.f16round(2 ** -25) === 0 && Math.f16round(1e-8) === 0", DisplayName = "subnormal rounding and underflow")]
	[DataRow("Math.f16round(1 + 2 ** -11) === 1 && Math.f16round(1 + 3 * 2 ** -11) === 1 + 2 ** -9", DisplayName = "ties to even")]
	[DataRow("Math.f16round(1 + 2 ** -11 + 2 ** -13) === 1 + 2 ** -10", DisplayName = "above tie rounds up")]
	[DataRow("Math.f16round(2047.75 * 2 ** -10 * 2) === 4", DisplayName = "rounding carries into next exponent")]
	[DataRow("Object.is(Math.f16round(-0), -0) && Object.is(Math.f16round(-1e-8), -0)", DisplayName = "negative zero")]
	[DataRow("Number.isNaN(Math.f16round(NaN)) && Number.isNaN(Math.f16round()) && Math.f16round('0.5') === 0.5", DisplayName = "NaN and coercion")]
	[DataRow("Math.f16round.name === 'f16round' && Math.f16round.length === 1", DisplayName = "name and length")]
	public Task MathF16Round(string expression) => AssertTrue(expression);
#endif

	[TestMethod]
#if NETFRAMEWORK

	// Float16 is not supported on .NET Framework (Jint has no System.Half there), so EcmaScriptEngine removes its members.
	[DataRow("typeof Math.f16round === 'undefined'", DisplayName = "Math.f16round removed")]
	[DataRow("typeof Float16Array === 'undefined'", DisplayName = "Float16Array removed")]
	[DataRow("typeof DataView.prototype.getFloat16 === 'undefined' && typeof DataView.prototype.setFloat16 === 'undefined'", DisplayName = "DataView Float16 removed")]
	[DataRow("(() => { try { new Float16Array(1); return false; } catch (e) { return e instanceof ReferenceError; } })()", DisplayName = "Float16Array raises a JS error")]
#else
	[DataRow("new Float16Array([1.5, 1.337])[0] === 1.5 && new Float16Array([1.337])[0] === 1.3369140625", DisplayName = "Float16Array")]
	[DataRow("(() => { const v = new DataView(new ArrayBuffer(2)); v.setFloat16(0, 1.5); return v.getFloat16(0) === 1.5; })()", DisplayName = "DataView Float16")]
#endif
	public Task Float16Storage(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("Temporal.PlainDate.from('2024-01-31').add({ months: 1 }).toString() === '2024-02-29'", DisplayName = "PlainDate.add")]
	[DataRow("Temporal.PlainDate.from('2024-03-01').since('2024-01-01').toString() === 'P60D'", DisplayName = "PlainDate.since")]
	[DataRow("Temporal.PlainDate.compare(Temporal.PlainDate.from('2024-01-01'), Temporal.PlainDate.from('2024-01-02')) === -1", DisplayName = "PlainDate.compare")]
	[DataRow("Temporal.PlainTime.from('10:15').add({ minutes: 50 }).toString() === '11:05:00'", DisplayName = "PlainTime.add")]
	[DataRow("Temporal.Duration.from({ hours: 1, minutes: 90 }).round({ largestUnit: 'hour' }).toString() === 'PT2H30M'", DisplayName = "Duration.round")]
	[DataRow("Temporal.Duration.from('PT1H30M').total('minute') === 90", DisplayName = "Duration.total")]
	[DataRow("Temporal.Instant.from('2020-01-01T00:00:00Z').add({ hours: 25 }).toString() === '2020-01-02T01:00:00Z'", DisplayName = "Instant.add")]
	[DataRow("Temporal.ZonedDateTime.from('2024-03-10T01:30-05:00[America/New_York]').add({ hours: 1 }).toString() === '2024-03-10T03:30:00-04:00[America/New_York]'", DisplayName = "ZonedDateTime DST")]
	[DataRow("typeof Temporal.Now.instant().epochMilliseconds === 'number'", DisplayName = "Temporal.Now")]
	public Task TemporalApi(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' }).format(1234.5) === '$1,234.50'", DisplayName = "NumberFormat currency")]
	[DataRow("new Intl.NumberFormat('de-DE').format(1234567.891) === '1.234.567,891'", DisplayName = "NumberFormat de-DE")]
	[DataRow("(1234.5).toLocaleString('de-DE') === '1.234,5'", DisplayName = "toLocaleString with locale")]
	[DataRow("new Intl.DateTimeFormat('en-US', { timeZone: 'UTC' }).format(new Date(0)) === '1/1/1970'", DisplayName = "DateTimeFormat")]
	[DataRow("new Intl.Collator('de').compare('a', 'ä') === -1 && 'a'.localeCompare('b') === -1", DisplayName = "Collator/localeCompare")]
	[DataRow("new Intl.PluralRules('en-US').select(1) === 'one' && new Intl.PluralRules('en-US').select(2) === 'other'", DisplayName = "PluralRules")]
	[DataRow("new Intl.RelativeTimeFormat('en').format(-1, 'day') === '1 day ago'", DisplayName = "RelativeTimeFormat")]
	[DataRow("new Intl.ListFormat('en').format(['a', 'b', 'c']) === 'a, b, and c'", DisplayName = "ListFormat")]
	[DataRow("[...new Intl.Segmenter('en', { granularity: 'word' }).segment('hi there')].filter(s => s.isWordLike).length === 2", DisplayName = "Segmenter")]
	[DataRow("new Intl.DisplayNames(['en'], { type: 'region' }).of('UA') === 'Ukraine'", DisplayName = "DisplayNames")]
	[DataRow("Intl.getCanonicalLocales('EN-us')[0] === 'en-US'", DisplayName = "getCanonicalLocales")]
	[DataRow("'I'.toLocaleLowerCase('tr') === '\\u0131'", DisplayName = "toLocaleLowerCase tr")]
	public Task IntlApi(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("escape('a b') === 'a%20b' && unescape('%41') === 'A'", DisplayName = "escape/unescape")]
	[DataRow("'hello'.substr(1, 3) === 'ell'", DisplayName = "String.prototype.substr")]
	[DataRow("'x'.bold() === '<b>x</b>'", DisplayName = "String HTML methods")]
	[DataRow("new Date(Date.UTC(2020, 5, 15, 12)).getYear() === 120", DisplayName = "Date.prototype.getYear")]
	[DataRow("typeof RegExp.prototype.compile === 'function'", DisplayName = "RegExp.prototype.compile")]
	public Task AnnexBLegacy(string expression) => AssertTrue(expression);

	// Dynamic code compilation stays enabled: such code runs in the same sandbox but bypasses load-time expression validation.
	[TestMethod]
	[DataRow("eval('1 + 1') === 2", DisplayName = "eval")]
	[DataRow("new Function('a', 'return a * 2')(4) === 8", DisplayName = "Function constructor")]
	public Task DynamicCodeCompilationIsEnabled(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("typeof structuredClone === 'undefined'", DisplayName = "structuredClone")]
	[DataRow("typeof Math.clamp === 'undefined'", DisplayName = "Math.clamp")]
	[DataRow("typeof Error.captureStackTrace === 'undefined'", DisplayName = "Error.captureStackTrace")]
	public Task NotImplementedBuiltIns(string expression) => AssertTrue(expression);

	[TestMethod]
	[DataRow("typeof console === 'undefined'", DisplayName = "console")]
	[DataRow("typeof setTimeout === 'undefined' && typeof setInterval === 'undefined'", DisplayName = "timers")]
	[DataRow("typeof fetch === 'undefined' && typeof XMLHttpRequest === 'undefined'", DisplayName = "network")]
	[DataRow("typeof require === 'undefined'", DisplayName = "require")]
	[DataRow("typeof System === 'undefined' && typeof importNamespace === 'undefined'", DisplayName = "CLR interop")]
	public Task HostApisAreNotAvailable(string expression) => AssertTrue(expression);

	// The script body deliberately avoids '<', '>' and '&': the SCXML parser currently passes the raw inner XML
	// of <script> to the engine, so XML entities (&gt;, &amp;) and CDATA sections are not decoded.
	[TestMethod]
	public async Task BuiltInsCanBeUsedInScriptElement()
	{
		const string script = """
							  function ascending(a, b) { return a - b; }
							  function median(values) {
							      const sorted = [...values].sort(ascending);
							      const middle = Math.floor(sorted.length / 2);
							      return sorted.length % 2 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2;
							  }
							  const parsed = JSON.parse('[5, 1, 4, 2]');
							  const counts = new Map();
							  for (const word of 'b a b c b'.split(' ')) {
							      counts.set(word, (counts.get(word) ?? 0) + 1);
							  }
							  result = [
							      median(parsed) === 3,
							      counts.get('b') === 3,
							      Object.fromEntries(counts).a === 1,
							      `${Math.max(...parsed)}`.padStart(3, '0') === '005'
							  ].every(Boolean);
							  """;

		var scxml = $"""
					 <scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="check">
					   <datamodel><data id="result"/></datamodel>
					   <state id="check">
					     <onentry><script>{script}</script></onentry>
					     <transition cond="result === true" target="pass"/>
					     <transition target="fail"/>
					   </state>
					   <final id="pass"><donedata><content expr="'pass'"/></donedata></final>
					   <final id="fail"><donedata><content expr="String(result)"/></donedata></final>
					 </scxml>
					 """;

		await AssertPass(scxml, script);
	}

	private static Task AssertTrue(string expression)
	{
		var scxml = $"""
					 <scxml xmlns="http://www.w3.org/2005/07/scxml" version="1.0" datamodel="ecmascript" initial="check">
					   <datamodel><data id="result"/></datamodel>
					   <state id="check">
					     <onentry><assign location="result" expr="{SecurityElement.Escape(expression)}"/></onentry>
					     <transition cond="result === true" target="pass"/>
					     <transition target="fail"/>
					   </state>
					   <final id="pass"><donedata><content expr="'pass'"/></donedata></final>
					   <final id="fail"><donedata><content expr="String(result)"/></donedata></final>
					 </scxml>
					 """;

		return AssertPass(scxml, expression);
	}

	private static async Task AssertPass(string scxml, string source)
	{
		var errorLog = new ErrorLog();

		var services = new ServiceCollection();
		new ScxmlStringStateMachine(scxml).AddServices(services);
		var stateMachine = await services.BuildProvider().GetRequiredService<IStateMachine>();

		await using var container = Container.Create<EcmaScriptDataModelHandlerModule, StateMachineInterpreterModule>(s =>
																													  {
																														  s.AddModule<LoggingModule>();
																														  s.AddConstant(stateMachine);
																														  s.AddConstant(Mock.Of<IEventReader>());
																														  s.AddConstant(errorLog);
																														  s.AddImplementation<ErrorLogWriter>().For<ILogProvider>();
																													  });

		var interpreter = await container.GetRequiredService<IStateMachineInterpreter>();

		var result = await interpreter.Run();

		Assert.AreEqual(Pass, result.AsStringOrDefault(), $"Expression: {source}{Environment.NewLine}Errors: {errorLog}");
	}

	private sealed class ErrorLog
	{
		public List<string> Messages { get; } = [];

		public override string ToString() => Messages.Count == 0 ? "(none)" : string.Join(Environment.NewLine, Messages);
	}

	[UsedImplicitly]
	private sealed class ErrorLogWriter(ErrorLog errorLog) : ILogProvider
	{
	#region Interface ILogProvider

		public bool IsEnabled(Type source, Level level) => level is Level.Warning or Level.Error;

		public ValueTask Write(Type source,
							   Level level,
							   int eventId,
							   string? message,
							   IEnumerable<LoggingParameter>? parameters = null)
		{
			var exception = parameters?.FirstOrDefault(p => p.Value is Exception).Value as Exception;

			errorLog.Messages.Add($"{level}: {message} {exception?.GetBaseException().Message}");

			return default;
		}

	#endregion
	}
}
