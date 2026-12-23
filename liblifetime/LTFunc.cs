using System.Numerics;

namespace Kitbox.Lifetime;

public delegate (LTVar?, LTError?) LTFuncBase(ref LTRuntimeContainer runtimeContainer, LTVarCollection funcParams);

public interface ILifetimeFunc : ILifetimeVar {
	public int AcceptsArgs { get; }
	public bool IgnoreArgCount { get; set; }
	public (List<LTVarType> types, string name)[] AcceptedArgs { get; init; }
	public LTFuncBase? Call { get; init; }
}
public class LTInternalFunc(
	string name, string funcNamespace, string funcClass, List<LTVarType> returnType, LTVarAccess access, (List<LTVarType> type, string name)[] acceptedArgs, bool ignoreArgCount,
	LTFuncBase? executedFunction
) : ILifetimeFunc {
	public string Name { get; set; } = name;
	public string Namespace { get; set; } = funcNamespace;
	public string Class { get; set; } = funcClass;
	public LTVarType Type => Types[0];
	public List<LTVarType> Types { get; set; } = returnType;
	public bool Constant { get => true; set => throw new Exception("IFuncs must be constant"); }
	public bool IsNull { get => false; }
	public LTVarAccess Access { get; init; } = access;
	public int AcceptsArgs => AcceptedArgs.Length;
	public bool IgnoreArgCount { get; set; } = ignoreArgCount;
	public (List<LTVarType> types, string name)[] AcceptedArgs { get; init; } = acceptedArgs;
	public Action? OnValueGet { get; set; } = null;
	public Action? OnValueSet { get; set; } = null;
	public LTFuncBase? Call { get; init; } = executedFunction;

	public (LTVar?, LTError?) CallSafe(ref LTRuntimeContainer runtimeContainer, LTVarCollection funcParams) {
		if (Call == null) return (null, new("Executed function is internally null"));
		return Call(ref runtimeContainer, funcParams);
	}

	public long? AsInt(int index = -1) => default;
	public ulong? AsUInt(int index = -1) => default;
	public string? AsStr(int index = -1) => null;
	public bool? AsBool(int index = -1) => null;
	public void AssignInt(long i, int index = -1) {}
	public void AssignUInt(ulong u, int index = -1) {}
	public void AssignStr(string s, int index = -1) {}
	public void AssignBool(bool b, int index = -1) {}
	public void AssignNull(int index = -1) {}
	public void PushInt(long i) {}
	public void PushUInt(ulong u) {}
	public void PushStr(string s) {}
	public void PushBool(bool b) {}
	public void PushNull() {}
	public void PopAt(int index) {}

	public object Clone() => MemberwiseClone();
}
public class LTDefinedFunc : LTInternalFunc {
	public (List<string>, List<(int, string)>) SourceCode { get; set; }

	public LTDefinedFunc(
		string name, string funcNamespace, string funcClass, List<LTVarType> returnTypes, LTVarAccess access, (List<LTVarType> types, string name)[] acceptedArgs, bool ignoreArgCount,
		(List<string>, List<(int, string)>) functionSrcCode, string fileName
	) : base(name, funcNamespace, funcClass, returnTypes, access, acceptedArgs, ignoreArgCount, null) {
		SourceCode = functionSrcCode;
		Call = (ref LTRuntimeContainer container, LTVarCollection args) => {
			container._namespace = funcNamespace;
			container._class = funcClass;
			for (int i = 0; i < args.Count; i++) {
				var arg = args[i];
				if (!ignoreArgCount && arg.Types != acceptedArgs[i].types)
					return (null, $"Type mismatch for argument {acceptedArgs[i].name} (expecting {string.Join(':', acceptedArgs[i].types)}, got {string.Join(':', arg.Types)})");
				arg.Namespace = funcNamespace;
				arg.Class = funcClass;
				arg.Name = ignoreArgCount ? arg.Name : acceptedArgs[i].name;
				container.Vars.Add(arg);
			}
			LTInterpreter.Exec(SourceCode, $"{fileName} => !{funcNamespace}->{funcClass}::{name}", ref container, true, true);
			container.stackTrace.RemoveAt(container.stackTrace.Count-1);
			return (container.LastReturnedValue, container.LastError);
		};
	}
}
