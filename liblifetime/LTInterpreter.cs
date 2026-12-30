using System.Diagnostics;
using System.Globalization;

namespace Kitbox.Lifetime;

public enum LTInterpreterState { Idle, Executing, ExitSuccess, ExitFail, ParsingIf, ParsingFunc, BreakpointHit }
public partial class LTInterpreter {
	// yes, this variable is readwritable, even by external programs, this is by design
	public static bool DebugMode = false;

	public class FuncProps {
		public LTVarTypeComplex fn_type = LTVarType.obj;
		public string fn_name = "";
		public List<string> fn_args = [];
		public List<(string miniLine, int ogInx, string ogLine)> fn_src = [];
		public string fn_defln = "";
		public int fn_deflnnum = 0;
		public LTInterpreterState fn_prevstate = LTInterpreterState.Idle;
	}

	public static bool Exec(string[] source, string fileName, ref LTRuntimeContainer container, bool nested = false, bool skipMinification = false)
		=> Exec((source.ToList(), source.Select((l, i) => (i, l)).ToList()), fileName, ref container, nested, skipMinification);

	public static bool Exec((List<string> minified, List<(int lineNumber, string lineContent)> original) source, string fileName, ref LTRuntimeContainer container, bool nested = false, bool skipMinification = false) {
		if (container.interpreterState == LTInterpreterState.BreakpointHit)
			container.interpreterStateStack.RemoveAt(container.interpreterStateStack.Count-1);
		container.interpreterStateStack.Add(LTInterpreterState.Executing);
		var s = skipMinification ? source : MinifyCode(source);
		container.stackTrace.Add(new(fileName, "# this line should not be visible", -2));
		Stopwatch? sw = null;
		if (DebugMode) sw = Stopwatch.StartNew();
		for (int i = container.continueFromInx; i < s.Item1.Count; i++) {
			string line = s.Item1[i];
			(int trueLineN, string trueLine) = s.Item2[i];
			string[] ln = line.Split(' ');
			if (DebugMode) {
				Console.WriteLine($"Exec: LINE {i+1}: {line}");
				Console.WriteLine($"Exec: TRUE LINE {trueLineN}: {trueLine}");
				Console.WriteLine($"Exec: PARSED: {string.Join(',', ln)}");
				Console.WriteLine($"Exec: STATE: {container.interpreterState}");
				Console.WriteLine("Exec: Scanning for breakpoints...");
			}

			container.stackTrace[^1].LineContent = trueLine;
			container.stackTrace[^1].LineNumber = trueLineN;

			// todo: optimize
			var applicableBpsEnum = container.Breakpoints.Where(b => b.fileName == fileName && b.lineNum == trueLineN);
			if (applicableBpsEnum.Any()) {
				var applicableBps = applicableBpsEnum.ToList();
				applicableBps.ForEach(a => a.onBreak?.Invoke(line, i+1));
				for (int j = 0; j < container.Breakpoints.Count; j++)
					if (container.Breakpoints[j].fileName == fileName && container.Breakpoints[j].lineNum == trueLineN)
						container.Breakpoints.RemoveAt(j);
				container.continueFromInx = i;
				if (DebugMode)
					Console.WriteLine($"Exec: Found {applicableBps.Count} applicable breakpoint(s).");
				return swStop(ref sw, fileName, ref container, true, true);
			}
			else if (DebugMode) Console.WriteLine("Exec: No applicable breakpoints found.");

			if (DebugMode) Console.WriteLine("Exec: Checking state " + container.interpreterState.ToString());
			switch (container.interpreterState) {
				case LTInterpreterState.ParsingFunc:
					if (line == "end") {
						container.interpreterStateStack.RemoveAt(container.interpreterStateStack.Count - 1);
						var (fnArgs, e) = ParseFuncDefArgs(
							container.tempFuncState.fn_args.ToArray());

						if (e != null && !ThrowError(e, ref container, ref sw))
							return false;

						LTDefinedFunc f = new(
							container.tempFuncState.fn_name,
							container.Namespace,
							container.Class,
							container.tempFuncState.fn_type,
							LTVarAccess.Public,
							fnArgs,
							false,
							(container.tempFuncState.fn_src.Select(p => p.miniLine).ToList(), container.tempFuncState.fn_src.Select(p => (p.ogInx, p.ogLine)).ToList()),
							fileName
						);
						container.AppendDFunc(f);
						if (DebugMode)
							Console.WriteLine($"Exec: defined function {f.Name} ({f.SourceCode.Item1.Count-1} lines, {f.AcceptsArgs} args)");
					}
					else {
						container.tempFuncState.fn_src.Add((s.Item1[i], s.Item2[i].Item1, s.Item2[i].Item2));
						if (DebugMode)
							Console.WriteLine($"Exec: adding {line} to source of dfunc {container.tempFuncState.fn_name}");
					}
					continue;
				case LTInterpreterState.ParsingIf:
					if (line == "end") {
						container.interpreterStateStack.RemoveAt(container.interpreterStateStack.Count - 1);
						container.tempIfExpressionResult = null;
						continue;
					}
					else if (container.tempIfExpressionResult != true) continue;
					break;
				default:
					if (line == "end") {
						if (container.tryingForError) {
							container.tryingForError = false;
							continue;
						}
						else if (container._class.Trim().Length == 0) {
							// TODO: do we need to pass file name, line and line number to every error instantiated?
							//       the three are stored in the stack trace anyway so why pass it again?
							// ^^^^: ya we don't need to pass those. the stack trace gets overridden by the container's stack trace sooo
							if (!ThrowError("Unexpected end keyword", ref container, ref sw))
								return false;
						}
						else {
							container._class = "";
							continue;
						}
					}
					break;
			}

			// ofc when an error is caught, the rest of the try statement shouldn't be executed
			if (container.tryingForError && container.caughtError != null) {
				if (DebugMode)
					Console.WriteLine("Exec: SKIPPING this line because an error has been caught within this try statement");
				continue;
			}

			switch (ln[0]) {
				// variable definition: let <type> <variable name> <value>
				case "let":
					if (ln.Length < 3) {
						if (!ThrowError("Missing variable type, name and/or value", ref container, ref sw))
							return false;
					}
					// dumb hack numero dos
					string c = container._class;
					string ns = container._namespace;
					if (container.Vars.Contains(ns, c, ln[2])) {
						if (!ThrowError($"Invalid variable redefinition (try doing ${ln[2]} <- {string.Join(' ', ln[3..])})", ref container, ref sw))
							return false;
					}
					var (val, e) = ParseFuncArgs(ln[3..], ref container);
					if (e != null && !ThrowError(e, ref container, ref sw))
						return false;
					if (val.Count != 1 && !ThrowError($"Invalid value: {string.Join(' ', ln[3..])}", ref container, ref sw))
						return false;
					var (type, e2) = KeywordToVarType(ln[1]);
					if (e2 != null && !ThrowError(e2, ref container, ref sw))
						return false;
					if (!type!.Matches(val[0].Type, true) && !ThrowError($"Type mismatch (variable is defined as {type} but expression has a type of {val[0].Type})", ref container, ref sw))
						return false;
					val[0].Constant = false;
					val[0].Name = ln[2];
					val[0].Namespace = container.Namespace;
					val[0].Class = container.Class;
					container.Vars.Add(val[0]);
					if (val[0].OnValueSet != null) val[0].OnValueSet();
					break;
				case "fn":
					if (ln.Length < 3) {
						if (!ThrowError("Missing function type and/or name", ref container, ref sw))
							return false;
					}
					var (vartype, emsg) = KeywordToVarType(ln[1]);
					if (emsg != null && !ThrowError(emsg, ref container, ref sw))
						return false;
					container.tempFuncState = new() {
						fn_type = vartype!,
						fn_name = ln[2],
						fn_args = ln.Length > 3 ? ln[3..].ToList() : [],
						fn_src = [],
						fn_defln = trueLine,
						fn_deflnnum = trueLineN,
						fn_prevstate = container.interpreterState
					};
					container.interpreterStateStack.Add(LTInterpreterState.ParsingFunc);
					break;
				case "if":
					string expression = Between(line, "if ", " then")?.Trim() ?? "";
					if (expression.Length == 0) {
						if (!ThrowError("Missing if expression", ref container, ref sw))
							return false;
					}
					if (!Exec([expression], fileName + " (if expression)", ref container))
						if (!container.IgnoreErrs) return swStop(ref sw, fileName, ref container);

					container.tempIfExpressionResult = container.LastReturnedValue?.AsInt() != LTVar.BOOL_FALSE;
					container.interpreterStateStack.Add(LTInterpreterState.ParsingIf);
					break;
				case "ret":
					if (ln.Length < 2)
						return swStop(ref sw, fileName, ref container, true);

					(var vals, e) = ParseFuncArgs(ln[1..], ref container);
					if (e != null && !container.IgnoreErrs) return swStop(ref sw, fileName, ref container);
					if (vals.Count != 1) {
						if (!ThrowError("Too many returned values, only one can be returned", ref container, ref sw))
							return false;
					}
					container.LastReturnedValue = vals[0];
					return swStop(ref sw, fileName, ref container, true);
				case "namespace":
					if (ln.Length != 2) {
						if (!ThrowError(ln.Length < 2 ? "Namespace not specified" : $"Too many arguments; passed {ln.Length}, expecting 1", ref container, ref sw))
							return false;
					}
					if (container._namespace != "") {
						if (!ThrowError("Namespace already specified", ref container, ref sw))
							return false;
					}
					container._namespace = ln[1];
					if (DebugMode) Console.WriteLine($"Exec: container namespace is now {container._namespace}");
					break;
				case "class":
					if (ln.Length != 3) {
						if (!ThrowError(
							ln.Length < 3 ? "Class not specified" : $"Too many arguments; passed {ln.Length}, expecting 1",
							ref container, ref sw)) return false;
					}
					container._class = ln[1];
					break;
				case "throw":
					LTError throwed;
					if (ln.Length < 2)
						throwed = "(no message specified)";
					else {
						(var varList, var err) = ParseFuncArgs(ln[1..], ref container);
						if (err != null) throwed = err;
						else if (varList == null) throw new Exception("varList should not be null here (please file an issue on the github)");
						else throwed = string.Join("", varList.Select(v => v.AsStr()));
					}
					if (!ThrowError(throwed, ref container, ref sw)) return false;
					break;
				case "try":
					if (container.tryingForError && !ThrowError("Cannot use try in a try statement", ref container, ref sw, true))
						return false;
					container.tryingForError = true;
					break;
				default:
					// perhaps the entire line is an expression
					(var exprVars, var exprErr) = ParseFuncArgs(ln, ref container);
					if (exprErr != null && !ThrowError(exprErr, ref container, ref sw))
						return false;
					break;
			}
		}
		if (!nested) container.interpreterStateStack.Add(LTInterpreterState.ExitSuccess);
		return swStop(ref sw, fileName, ref container, true);
	}

	public static (List<string> Minified, List<(int, string)> Original) MinifyCode(string[] source)
		=> MinifyCode((source.ToList(), source.Select((l, i) => (i, l)).ToList()));
	public static (List<string> Minified, List<(int, string)> Original) MinifyCode((List<string> Minified, List<(int, string)> Original) lines) {
		// trim and remove empty lines
		var miniLines = lines.Original
			.Select(p => (p.Item2.Trim(), p.Item1, p.Item2))
			.Where(l => l.Item1.Length != 0)
			.ToList();

		// remove block comments
		bool canAdd = true;
		List<(string mini, int inx, string og)> a = [];
		foreach (var p in miniLines) {
			if (canAdd) a.Add(p);
			if (p.Item1.Length < 2) continue;
			if (p.Item1[..2] == "#>") canAdd = false;
			else if (p.Item1[..2] == "<#") canAdd = true;
			else continue;
		}
		miniLines = [..a];
		var finalLines = miniLines
			.Select(x => (x.Item1.Split('#')[0].TrimEnd(), x.Item2, x.Item3))
			.Where(x => x.Item1.Length != 0);
		return (finalLines.Select(x => x.Item1).ToList(), finalLines.Select(x => (x.Item2, x.Item3)).ToList());
	}

	public static void LogError(LTError error, ref LTRuntimeContainer container) {
		string msg = $"ERROR!! {error.Message}\nStack trace:\n";
		foreach (var entry in error.StackTrace)
			msg += $"In: {entry.File}\n{entry.LineNumber+1}:\t{entry.LineContent}\n";
		container.Output += msg;
		container.ErrOutputHandler(msg);
	}
	public static void LogWarning(string msg, ref LTRuntimeContainer container) {
		string msg2 = $"Warning: {msg}\n";
		container.Output += msg2;
		container.ErrOutputHandler(msg2);
	}
	public static void LogMsg(string msg, ref LTRuntimeContainer container, bool newline = false) {
		msg += newline ? "\n" : "";
		container.Output += msg;
		container.OutputHandler(msg);
	}
	// RETURNS true if the error IS caught, false if it ISN'T
	public static bool ThrowError(LTError e, ref LTRuntimeContainer container, ref Stopwatch? sw, bool forceThrow = false) {
		e.StackTrace = container.stackTrace;
		var stLast = e.StackTrace.Last();
		if (container.tryingForError && !forceThrow) {
			container.caughtError = e;
			if (DebugMode)
				Console.WriteLine($"ThrowError: Caught error! {stLast.File}:{stLast.LineNumber} | {stLast.LineContent} # {e.Message}");
			return true;
		}
		if (container.interpreterState != LTInterpreterState.ExitFail) LogError(e, ref container);
		container.LastError = e;
		if (!container.IgnoreErrs || forceThrow) return swStop(ref sw, stLast.File, ref container);
		return true;
	}

	public static LTError? FindAndExecFunc(string id, string[] args, ref LTRuntimeContainer container) {
		string[] s1 = id.Split("::");
		if (s1.Length != 2) {
			if (string.IsNullOrEmpty(s1[0]))
				return "Missing function identifier";
			if (DebugMode)
				Console.WriteLine($"FindAndExecFunc: looking for !{s1[0]} in namespace '{container.Namespace}', class '{container.Class}'...");

			ILifetimeFunc? f = GetFunc(container.Namespace, container.Class, s1[0], container.DFuncs, container.IFuncs);
			if (f == null) return $"Invalid function identifier: {id}";

			var e = ExecFunc(f, args, ref container);
			return e;
		}
		string[] s2 = s1[0].Split("->");
		if (s2.Length > 2) return $"Invalid function identifier: {id}";

		ILifetimeFunc? func = null;
		string funcClass, funcName;
		if (s2.Length == 1) {
			funcClass = s2[0];
			funcName = s1[1];
			foreach (string ns in container.bindedNamespaces) {
				if (DebugMode) Console.WriteLine($"FindAndExecFunc: looking for !{funcClass}::{funcName} in binded namespace {ns}...");
				func = GetFunc(ns, funcClass, funcName, container.DFuncs, container.IFuncs);
				if (func != null) {
					var e = ExecFunc(func, args, ref container);
					return e;
				}
			}
			if (func == null) return $"Function not found: {id}";
		}

		string funcNamespace = s2[0];
		funcClass = s2[1];
		funcName = s1[1];
		if (DebugMode) Console.WriteLine($"FindAndExecFunc: looking for !{funcNamespace}->{funcClass}::{funcName}...");
		func = GetFunc(funcNamespace, funcClass, funcName, container.DFuncs, container.IFuncs);
		if (func != null) {
			var e = ExecFunc(func, args, ref container);
			return e;
		}
		return $"Function not found: {id}";
	}
	public static LTError? ExecFunc(ILifetimeFunc func, string[] args, ref LTRuntimeContainer container) {
		var (args2, e) = ParseFuncArgs(args, ref container);
		if (e != null)
			return e;
		if (func.AcceptsArgs < args2.Count && !func.IgnoreArgCount)
			return $"Too many args passed; passed {args2.Count}, expecting {func.AcceptsArgs}";
		// fill nongiven args with null: breaking change!
		for (int i = args2.Count; i < func.AcceptsArgs; i++)
			args2.Add(LTVar.SimpleBlank(func.AcceptedArgs[i].type, "_arg" + i, container.Namespace, container.Class));
		for (int i = 0; i < args2.Count && i < func.AcceptsArgs; i++)
			if (!args2[i].Type.Matches(func.AcceptedArgs[i].type))
				return $"Type mismatch in argument #{i+1} (expected {func.AcceptedArgs[i].type}, got {args2[i].Type})";

		var (v, e2) = func.Call(ref container, new(args2));
		container.LastReturnedValue = v;
		return e2;
	}
	public static (List<LTVar> Vars, LTError? Error) ParseFuncArgs(string[] args, ref LTRuntimeContainer container) {
		List<LTVar> parsed = [];
		string? listItems = null;
		string? operand = null;
		bool doingString = false;
		bool terminatedStrProperly = false;
		LTError? opCErr = null;
		foreach ((string arg, int i) in args.Select((a, b) => (a, b))) {
			if (DebugMode) Console.WriteLine($"ParseFuncArgs: parsing {arg} - listItems = '{listItems}', doingString = {doingString}");
			if (arg == "<-" || arg == "+" || arg == "-" || arg == "*" || arg == "/") {
				operand = arg;
				continue;
			}
			else if (arg[0] == '[') {
				if (listItems == null) {
					parsed.Add(LTVar.SimpleBlank(new(LTVarType.list, []), "arg" + parsed.Count, container.Namespace, container.Class, true));
					listItems = "";
				}
			}
			else if (arg[0] == '"' && !doingString && listItems == null) {
				doingString = true;
				terminatedStrProperly = false;
				string s = "";
				if (arg[^1] == '"') {
					s = arg[1..^1];
					doingString = false;
					terminatedStrProperly = true;
				}
				else s = arg.Length > 1 ? arg[1..] : "";
				parsed.Add(LTVar.SimpleMut(LTVarType.str, "arg" + parsed.Count, s, container.Namespace, container.Class));
				opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
				if (opCErr != null) return (parsed, opCErr);
				continue;
			}
			else if (arg[0] == '$') {
				string ns = container.Namespace;
				string c = container.Class;

				// yes im aware i practically ripped this from FindAndExecFunc, not my fault its great
				string s0 = arg[1..];
				if (string.IsNullOrEmpty(s0))
					return ([], "Missing variable identifier");

				string[] s1 = s0.Split("::");
				if (s1.Length != 2) {
					if (container.Vars.TryGetValue(ns, c, arg[1..], out var v)) {
						if (operand != null) MergeLastInVarListWithOp(ref parsed, v, operand);
						else parsed.Add(v);
						v.OnValueGet?.Invoke();
						terminatedStrProperly = true;
						continue;
					}
					return ([], $"Referenced variable not found: {arg}");
				}
				string[] s2 = s1[0].Split("->");
				if (s2.Length > 2) return ([], $"Invalid variable identifier: {arg}");

				if (container.Vars.TryGetValue(ns, c, arg[1..], out var v2)) {
					parsed.Add(v2);
					opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
					if (opCErr != null) return (parsed, opCErr);
					terminatedStrProperly = true;
				}
				else return ([], $"Referenced variable not found: {arg}");
				v2.OnValueGet?.Invoke();
				continue;
			}
			else if (arg[0] == '!') {
				var e = FindAndExecFunc(arg[1..], args.Length >= i ? args[(i+1)..] : [], ref container);
				parsed.Add(container.LastReturnedValue!); // todo: scary to put a bang there
				opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
				return (parsed, opCErr ?? e);
			}
			else if (DebugMode && !doingString)
				Console.WriteLine($"ParseFuncArgs: unknown arg prefix {arg[0]}, gonna parse differently");

			if (listItems != null) {
				if (DebugMode)
					Console.WriteLine($"ParseFuncArgs: pushing '{arg}' to the list str");
				var end = arg.LastIndexOf(']');
				if (end != -1) {
					listItems += arg[..end];
					listItems = listItems[1..];
					List<string> actualItemStrs = [""];
					bool inStrInList = false;
					foreach (char c in listItems) {
						if (c == ';' && !inStrInList) actualItemStrs.Add("");
						else actualItemStrs[^1] += c;
						if (c == '"') inStrInList = !inStrInList;
					}
					LTVarTypeComplex? determinedInnerType = null;
					if (DebugMode)
						Console.WriteLine($"ParseFuncArgs: okay lets see how this nested call puts up with {string.Join(';', actualItemStrs)}");
					foreach (var s in actualItemStrs) {
						var s2 = s.Trim();
						if (s2.Length == 0) continue;
						(var itemList, var listErr) = ParseFuncArgs(s2.Split(' '), ref container);
						if (listErr != null)
							return (parsed, listErr);
						if (itemList.Count != 1)
							return (parsed, $"Invalid amount of items in one slot (expected 1 but got {itemList.Count})");
						determinedInnerType ??= itemList[0].Type;
						if (!itemList[0].Type.Matches(determinedInnerType))
							return (parsed, $"Type mismatch in list expression (inner type is {determinedInnerType}, but got {itemList[0].Type})");
						parsed[^1].Push(itemList[0].Value);
					}
					if (determinedInnerType != null)
						parsed[^1].Type.Inner = [determinedInnerType];
					listItems = null;
					opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
					if (opCErr != null) return (parsed, opCErr);
				}
				else listItems += arg + " ";
			}
			else if (doingString) {
				var end = arg.LastIndexOf('"');
				if (end != -1) {
					parsed[^1].Value += " " + arg[..end];
					doingString = false;
					terminatedStrProperly = true;
				}
				else parsed[^1].Value += " " + arg;
			}
			else if (int.TryParse(arg, CultureInfo.InvariantCulture, out int n)) {
				parsed.Add(LTVar.SimpleMut(LTVarType.i32, "arg" + parsed.Count, n, container.Namespace, container.Class));
				opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
				if (opCErr != null) return (parsed, opCErr);
			}
			else if (double.TryParse(arg, CultureInfo.InvariantCulture, out double d)) {
				parsed.Add(LTVar.SimpleMut(LTVarType.f64, "arg" + parsed.Count, d, container.Namespace, container.Class));
				opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
				if (opCErr != null) return (parsed, opCErr);
			}
			else if (bool.TryParse(arg, out bool b)) {
				parsed.Add(LTVar.SimpleMut(LTVarType.boolean, "arg" + parsed.Count, b ? LTVar.BOOL_TRUE : LTVar.BOOL_FALSE, container.Namespace, container.Class));
				opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
				if (opCErr != null) return (parsed, opCErr);
			}
			else {
				LogWarning($"Unable to parse {arg} as a str, returning it as an obj", ref container);
				parsed.Add(LTVar.SimpleMut(LTVarType.obj, "arg" + parsed.Count, arg, container.Namespace, container.Class));
				opCErr = PFAOpCheck(ref parsed, ref operand, ref container);
				if (opCErr != null) return (parsed, opCErr);
			}
		}
			
		if (parsed.Count != 0 && !terminatedStrProperly && parsed[^1].Type.Primary == LTVarType.str) {
			return (parsed, "Unterminated string");
		}
		if (DebugMode) Console.WriteLine("ParseFuncArgs: parsed " + parsed.Count + " args");
		return (parsed, null);
	}
	public static LTError? PFAOpCheck(ref List<LTVar> parsed, ref string? operand, ref LTRuntimeContainer container) {
		if (operand == "<-") {
			if (parsed.Count < 2)
				return "Invalid expression";
			var v2 = parsed[^2];
			if (v2 != null)
				for (int inx = 0; inx < container.Vars.Count; inx++) {
					var v = container.Vars[inx];
					if (v.Name == v2.Name && v.Class == v2.Class && v.Namespace == v2.Namespace) {
						container.Vars[inx].Value = parsed[^1].Value;
						break;
					}
				}
		}
		else if (operand == "+") {
			if (parsed.Count < 2)
				return "Invalid expression";
			LTVar a = parsed[^2], b = parsed[^1];
			if (!a.Type.Matches(b.Type))
				return $"Cannot add or concatenate {a.Type} and {b.Type}";
			parsed.RemoveAt(parsed.Count-1);
			parsed.RemoveAt(parsed.Count-1);
			if (a.Type.Primary >= LTVarType.i8 && a.Type.Primary <= LTVarType.u64) {
				parsed.Add(LTVar.SimpleMut(a.Type, "_sum", (a.AsInt() ?? 0) + (b.AsInt() ?? 0), container.Namespace, container.Class));
			}
			else if (a.Type.Primary == LTVarType.f32 || a.Type.Primary == LTVarType.f64) {
				parsed.Add(LTVar.SimpleMut(a.Type, "_sum", (a.AsFloat() ?? 0.0) + (b.AsFloat() ?? 0.0), container.Namespace, container.Class));
			}
			else if (a.Type.Primary == LTVarType.str) {
				if (a.IsNull || b.IsNull)
					return "Cannot concatenate a null value";
				parsed.Add(LTVar.SimpleMut(a.Type, "_concatenated", a.AsStr()! + b.AsStr()!, container.Namespace, container.Class));
			}
			else
				return $"Cannot add or concatenate values of type {a.Type}";
		}
		else if (operand == "-") {
			if (parsed.Count < 2)
				return "Invalid expression";
			LTVar a = parsed[^2], b = parsed[^1];
			if (!a.Type.Matches(b.Type))
				return $"Cannot subtract {a.Type} and {b.Type}";
			parsed.RemoveAt(parsed.Count-1);
			parsed.RemoveAt(parsed.Count-1);
			if (a.Type.Primary >= LTVarType.i8 && a.Type.Primary <= LTVarType.u64) {
				parsed.Add(LTVar.SimpleMut(a.Type, "_difference", (a.AsInt() ?? 0) - (b.AsInt() ?? 0), container.Namespace, container.Class));
			}
			else if (a.Type.Primary == LTVarType.f32 || a.Type.Primary == LTVarType.f64) {
				parsed.Add(LTVar.SimpleMut(a.Type, "_difference", (a.AsFloat() ?? 0.0) - (b.AsFloat() ?? 0.0), container.Namespace, container.Class));
			}
			else
				return $"Cannot subtract values of type {a.Type}";
		}
		else if (operand == "*") {
			if (parsed.Count < 2)
				return "Invalid expression";
			LTVar a = parsed[^2], b = parsed[^1];
			if (!a.Type.Matches(b.Type))
				return $"Cannot multiply {a.Type} and {b.Type}";
			parsed.RemoveAt(parsed.Count-1);
			parsed.RemoveAt(parsed.Count-1);
			if (a.Type.Primary >= LTVarType.i8 && a.Type.Primary <= LTVarType.u64) {
				parsed.Add(LTVar.SimpleMut(a.Type, "_product", (a.AsInt() ?? 0) * (b.AsInt() ?? 0), container.Namespace, container.Class));
			}
			else if (a.Type.Primary == LTVarType.f32 || a.Type.Primary == LTVarType.f64) {
				parsed.Add(LTVar.SimpleMut(a.Type, "_product", (a.AsFloat() ?? 0.0) * (b.AsFloat() ?? 0.0), container.Namespace, container.Class));
			}
			else
				return $"Cannot multiply values of type {a.Type}";
		}
		else if (operand == "/") {
			if (parsed.Count < 2)
				return "Invalid expression";
			LTVar a = parsed[^2], b = parsed[^1];
			if (!a.Type.Matches(b.Type))
				return $"Cannot divide {a.Type} and {b.Type}";
			parsed.RemoveAt(parsed.Count-1);
			parsed.RemoveAt(parsed.Count-1);
			if (a.Type.Primary >= LTVarType.i8 && a.Type.Primary <= LTVarType.u64) {
				var bN = b.AsInt();
				if (bN == null)
					return "Cannot divide by null";
				if (bN == 0)
					return "Cannot divide by zero";
				parsed.Add(LTVar.SimpleMut(a.Type, "_quotient", (long)((a.AsInt() ?? 0) / bN), container.Namespace, container.Class));
			}
			else if (a.Type.Primary == LTVarType.f32 || a.Type.Primary == LTVarType.f64) {
				var bF = b.AsFloat();
				if (bF == null)
					return "Cannot divide by null";
				if (bF == 0)
					return "Cannot divide by zero";
				parsed.Add(LTVar.SimpleMut(a.Type, "_quotient", (double)((a.AsFloat() ?? 0.0) / bF), container.Namespace, container.Class));
			}
			else
				return $"Cannot multiply values of type {a.Type}";
		}
		operand = null;
		return null;
	}
	public static LTError? MergeLastInVarListWithOp(ref List<LTVar> vars, LTVar rhs, string operand) {
		switch (operand) {
			case "<-": {
				if (!rhs.Type.Matches(vars[^1].Type))
					return $"Type mismatch in assign expression (left hand side is {vars[^1].Type}, right hand side is {rhs.Type})";
				vars[^1].Value = rhs.Value;
				break;
			}
		}
		return null;
	}

	// todo: this function relies heavily on linq-based syntactical sugar, no idea if that's a good thing or not
	public static ((LTVarTypeComplex Types, string Name)[] Args, LTError? Error) ParseFuncDefArgs(string[] args) {
		args = args.Where(a => a.Length != 0).ToArray();
		if (args.Length == 0) return ([], null);

		var a = args.Select(arg => arg.Split(':'));
		var a2 = a.Where(arg => arg.Length != 2);
		if (a2.Any())
			return ([], $"Missing argument type and/or name from function: {string.Join(':', a2.First())}");
		// wtf is happening here
		var a3 = a.Select(a => (KeywordToVarType(a[0]), a[1]));
		if (a3.Any(p => p.Item1.Item1 == null))
			return ([], a3.First(p => p.Item1.Item1 == null).Item1.Item2);
		return ([..a3.Select(p => (p.Item1.Item1!, p.Item2))], null);
	}
	public static ILifetimeFunc? GetFunc(string funcNs, string funcClass, string funcName, Dictionary<string, LTDefinedFunc> indexedDFuncs, Dictionary<string, LTInternalFunc> indexedIFuncs) {
		if (DebugMode) Console.WriteLine($"GetFunc: passed {funcNs},{funcClass},{funcName}");
		if (indexedDFuncs.TryGetValue(funcNs + "/" + funcClass + "/" + funcName, out var dFunc)) return dFunc;

		if (DebugMode) Console.WriteLine("GetFunc: not found in dfuncs, trying ifuncs");
		if (indexedIFuncs.TryGetValue(funcNs + "/" + funcClass + "/" + funcName, out var iFunc)) return iFunc;

		return null;
	}

	public static (List<LTVarTypeComplex>? types, LTError? error) StrToInnerTypes(string v) {
		if (v[0] != '[')
			return (null, "Expected [ after primary type");
		if (v[^1] != ']')
			return (null, "Expected ] after inner type(s)");
		var brackets = v[1..^1];
		if (brackets == null || brackets.Length == 0)
			return (null, "Expected inner type(s)");
		List<string> bracketsSplit = [""];
		int inBrackets = 0;
		foreach (char c in brackets) {
			if (c == '[') inBrackets++;
			if (c == ']') inBrackets--;
			if (c == ',' && inBrackets == 0) bracketsSplit.Add("");
			else bracketsSplit[^1] += c;
		}
		if (DebugMode) Console.WriteLine($"StrToInnerType: Parsing inner types {string.Join(" AND ", bracketsSplit)}");
		var bracketsParsed = bracketsSplit.Select(KeywordToVarType);
		var fuck = bracketsParsed.FirstOrDefault(p => p.Item2 != null);
		if (fuck != default) return ([], fuck.Item2);
		return (bracketsParsed.Select(t => t.Item1!).ToList(), null);
	}

	public static (LTVarTypeComplex?, LTError?) KeywordToVarType(string v) {
		if (DebugMode) Console.WriteLine($"KeywordToVarType: hi guys today we are checjing out the true meaning of {v}");
		//List<(string Name, bool TypeDef)> classList = [];
		//(string Name, bool TypeDef) clazz = ("", false);
		if (v.Length > 4 && v[..4] == "list") {
			// list[<type>], can even be list[list[<type>]]
			(var innerTypes, var err) = StrToInnerTypes(v[4..]);
			if (err != null) return (null, err);
			if (innerTypes!.Count > 1) return (null, $"list only expects 1 inner type (specified {innerTypes.Count})");
			return (new(LTVarType.list, innerTypes), null);
		}
		//else if ((clazz = classList.FirstOrDefault(c => c.Name == v && c.TypeDef)) != default) { ... }
		else {
			return v switch {
				"int8" => (LTVarType.i8, null),
				"int16" => (LTVarType.i16, null),
				"int32" => (LTVarType.i32, null),
				"int64" => (LTVarType.i64, null),
				"uint8" => (LTVarType.u8, null),
				"uint16" => (LTVarType.u16, null),
				"uint32" => (LTVarType.u32, null),
				"uint64" => (LTVarType.u64, null),
				"str" => (LTVarType.str, null),
				"bool" => (LTVarType.boolean, null),
				"float32" => (LTVarType.f32, null),
				"float64" => (LTVarType.f64, null),
				"obj" => (LTVarType.obj, null),
				_ => (null, $"Invalid type '{v}'")
			};
		}
	}

	// adapted from https://stackoverflow.com/a/17252672
	// yknow what they say, even the most senior of programmers still actively use stackoverflow
	public static string? Between(string s, string sideA, string sideB) {
		int inx = s.IndexOf(sideA);
		int b = s.LastIndexOf(sideB);
		if (inx == -1 || b == -1) return null;
		int a = inx + sideA.Length;
		return s[a..b];
	}
	/*
	internal static Dictionary<string, LTDefinedFunc> indexDFuncs(LTRuntimeContainer container) {
		Dictionary<string, LTDefinedFunc> d = [];
		foreach (LTDefinedFunc func in container.DFuncs)
			d[func.Namespace + "/" + func.Class + "/" + func.Name] = func;
		return d;
	}
	internal static Dictionary<string, LTInternalFunc> indexIFuncs(LTRuntimeContainer container) {
		Dictionary<string, LTInternalFunc> d = [];
		foreach (LTInternalFunc func in container.IFuncs) {
			d[func.Namespace + "/" + func.Class + "/" + func.Name] = func;
		}
		return d;
	}
	*/

	internal static bool swStop(ref Stopwatch? s, string f, ref LTRuntimeContainer c, bool v = false, bool bp = false) {
		c.interpreterStateStack.Add(
			bp
			? LTInterpreterState.BreakpointHit
			: (v ? LTInterpreterState.ExitSuccess : LTInterpreterState.ExitFail));
		s?.Stop();
		if (bp) {
			if (DebugMode) Console.WriteLine($"swStop: hit breakpoint in {s?.ElapsedMilliseconds}ms in file {f}");
			return v;
		}
		c.Handles.ForEach(h => h?.Close());
		if (DebugMode) {
			Console.WriteLine($"swStop: exited {f} in {s?.ElapsedMilliseconds}ms, now listing dfuncs:");
			c.DFuncs
				.Select(a => a.Value)
				.ToList()
				.ForEach(f => Console.WriteLine($"\t{f.Type}\t!{f.Namespace}->{f.Class}::{f.Name} ({f.SourceCode.Item1.Count} lines)"));

			Console.WriteLine("swStop: now ifuncs:");
			c.IFuncs
				.Select(a => a.Value)
				.ToList()
				.ForEach(f => Console.WriteLine($"\t{f.Type}\t!{f.Namespace}->{f.Class}::{f.Name}"));

			Console.WriteLine("swStop: now vars:");
			c.Vars
				.ForEach(f => Console.WriteLine($"\t{f.Type}\t${f.Namespace}->{f.Class}::{f.Name}"));
			
			Console.WriteLine("swStop: now interpreter state stack:");
			c.interpreterStateStack
				.ForEach(s => Console.WriteLine($"\t{s}"));

			Console.WriteLine("swStop: binded namespaces: " + string.Join(", ", c.bindedNamespaces));
		}
		return v;
	}

	public class Breakpoint(string fileName, int lineNum, Action<string, int>? onBreak) {
		// string line, int lineNum
		public Action<string, int>? onBreak = onBreak;
		public int lineNum = lineNum;
		public string fileName = fileName;
	}
}
