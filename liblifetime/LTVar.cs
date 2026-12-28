namespace Kitbox.Lifetime;

public enum LTVarType {
	obj, str, boolean,
	i8, i16, i32, i64,
	u8, u16, u32, u64,
	list,
	f32, f64,
}

public class LTVarTypeComplex {
	public LTVarType Primary;
	public List<LTVarTypeComplex> Inner;
	public LTVarTypeComplex(LTVarType primary) {
		Primary = primary;
		Inner = [];
	}
	public LTVarTypeComplex(LTVarType primary, List<LTVarTypeComplex> inner) {
		Primary = primary;
		Inner = inner;
	}
	public static implicit operator LTVarTypeComplex(LTVarType type) => new(type);

	public override string ToString() {
		return LTVar.TypeToStr(Primary) + (Inner.Count > 0 ? "[" + string.Join(',', Inner.Select(t => t.ToString())) + "]" : "");
	}

	public static bool Matches(LTVarTypeComplex a, LTVarTypeComplex b, bool ignoreInnerIfBlank = false) {
		if (a.Primary != b.Primary) return false;
		if (a.Primary == LTVarType.list) {
			if (ignoreInnerIfBlank && (a.Inner.Count == 0 || b.Inner.Count == 0)) return true;
			if (a.Inner.Count != b.Inner.Count) return false;
			for (int i = 0; i < a.Inner.Count; i++) {
				if (!a.Inner[i].Matches(b.Inner[i], ignoreInnerIfBlank)) return false;
			}
		}
		return true;
	}
	public bool Matches(LTVarTypeComplex other, bool ignoreInnerIfBlank = false) => Matches(this, other, ignoreInnerIfBlank);
}

public enum LTVarAccess { Public, Private }
public interface ILifetimeVar {
	public string Name { get; set; }
	public string Namespace { get; set; }
	public string Class { get; set; }
	public LTVarTypeComplex Type { get; set; }
	public bool Constant { get; set; }
	public bool IsNull { get; }
	public LTVarAccess Access { get; init; }
	public Action? OnValueGet { get; set; }
	public Action? OnValueSet { get; set; }
	public long? AsInt(int index = -1);
	public ulong? AsUInt(int index = -1);
	public double? AsFloat(int index = -1);
	public string? AsStr(int index = -1);
	public bool? AsBool(int index = -1);
	public void AssignInt(long i, int index = -1);
	public void AssignUInt(ulong u, int index = -1);
	public void AssignFloat(double d, int index = -1);
	public void AssignStr(string s, int index = -1);
	public void AssignBool(bool b, int index = -1);
	public void AssignNull(int index = -1);
	public void PushInt(long i);
	public void PushUInt(ulong u);
	public void PushFloat(double d);
	public void PushStr(string s);
	public void PushBool(bool b);
	public void PushNull();
	public void PopAt(int index);
}

public class LTVar(string name, string varNamespace, string varClass, LTVarTypeComplex varType, bool isConstant, LTVarAccess access) : ILifetimeVar {
	public class LTVarValue
	{
		internal string valueStr = "";
		internal long valueInt = 0L;
		internal double valueFloat = 0.0;
		internal List<LTVarValue> valueList = [];
		internal bool hasValue = false;
	}
	public string Name { get; set; } = name;
	public string Namespace { get; set; } = varNamespace;
	public string Class { get; set; } = varClass;
	public LTVarTypeComplex Type { get; set; } = varType;
	public int CollectionLength => val.valueList.Count;
	public bool Constant { get; set; } = isConstant;
	public bool IsNull => !val.hasValue;
	public LTVarAccess Access { get; init; } = access;
	public Action? OnValueGet { get; set; } = null;
	public Action? OnValueSet { get; set; } = null;
	internal LTVarValue val = new();

	public static string? TypeToStr(LTVarType v)
		=> v switch {
			LTVarType.i8 => "int8",
			LTVarType.i16 => "int16",
			LTVarType.i32 => "int32",
			LTVarType.i64 => "int64",
			LTVarType.u8 => "uint8",
			LTVarType.u16 => "uint16",
			LTVarType.u32 => "uint32",
			LTVarType.u64 => "uint64",
			LTVarType.str => "str",
			LTVarType.list => "list",
			LTVarType.f32 => "float32",
			LTVarType.f64 => "float64",
			LTVarType.boolean => "bool",
			LTVarType.obj => "obj",
			_ => null
		};

	public static LTVar SimpleMut(LTVarTypeComplex type, string name, string value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignStr(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarTypeComplex type, string name, long value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignInt(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarTypeComplex type, string name, ulong value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignUInt(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarTypeComplex type, string name, double value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignFloat(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarTypeComplex type, string name, bool value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignBool(value);
		return v;
	}

	public static LTVar SimpleConst(LTVarTypeComplex type, string name, string value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(LTVarTypeComplex type, string name, long value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(LTVarTypeComplex type, string name, ulong value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(LTVarTypeComplex type, string name, double value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(LTVarTypeComplex type, string name, bool value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}

	public static LTVar SimpleBlank(LTVarTypeComplex type, string name, string _namespace, string _class, bool forceDefaultValue = false) {
		return new(name, _namespace, _class, type, forceDefaultValue, LTVarAccess.Public);
	}

	public long? AsInt(int index = -1) => index != -1 ? (val.valueList[index].hasValue ? val.valueList[index].valueInt : null) : (IsNull ? null : val.valueInt);
	public void AssignInt(long i, int index = -1) {
		if (index != -1) {
			val.valueList[index].valueInt = i;
			val.valueList[index].hasValue = true;
			return;
		}
		val.valueInt = i;
		val.hasValue = true;
	}
	public ulong? AsUInt(int index = -1) => index != -1 ? (val.valueList[index].hasValue ? (ulong)val.valueList[index].valueInt : null) : (IsNull ? null : (ulong)val.valueInt);
	public void AssignUInt(ulong u, int index = -1) {
		if (index != -1) {
			val.valueList[index].valueInt = (long)u;
			val.valueList[index].hasValue = true;
			return;
		}
		val.valueInt = (long)u;
		val.hasValue = true;
	}
	
	public double? AsFloat(int index = -1) => index != -1 ? (val.valueList[index].hasValue ? val.valueList[index].valueFloat : null) : (IsNull ? null : val.valueFloat);
	public void AssignFloat(double d, int index = -1) {
		if (index != -1) {
			val.valueList[index].valueFloat = d;
			val.valueList[index].hasValue = true;
			return;
		}
		val.valueFloat = d;
		val.hasValue = true;
	}
	public string? AsStr(int index = -1) => index != -1 ? (val.valueList[index].hasValue ? val.valueList[index].valueStr : null) : (IsNull ? null : val.valueStr);
	public void AssignStr(string s, int index = -1) {
		if (index != -1) {
			val.valueList[index].valueStr = s;
			val.valueList[index].hasValue = true;
			return;
		}
		val.valueStr = s;
		val.hasValue = true;
	}
	public bool? AsBool(int index = -1) => index != -1 ? (val.valueList[index].hasValue ? val.valueList[index].valueInt != 0L : null) : (val.valueInt != 0L && val.hasValue);
	public void AssignBool(bool b, int index = -1) {
		if (index != -1) {
			val.valueList[index].valueInt = b ? 1L : 0L;
			val.valueList[index].hasValue = true;
			return;
		}
		val.valueInt = b ? 1L : 0L;
		val.hasValue = true;
	}
	public void AssignNull(int index = -1) => (index != -1 ? val.valueList[index] : val).hasValue = false;

	public void PushInt(long i) {
		val.valueList.Add(new() { valueInt = i });
		val.valueList[^1].hasValue = true;
	}
	public void PushUInt(ulong u) {
		val.valueList.Add(new() { valueInt = (long)u });
		val.valueList[^1].hasValue = true;
	}
	public void PushFloat(double d) {
		val.valueList.Add(new() { valueFloat = d } );
		val.valueList[^1].hasValue = true;
	}
	public void PushStr(string s) {
		val.valueList.Add(new() { valueStr = s });
		val.valueList[^1].hasValue = true;
	}
	public void PushBool(bool b) {
		val.valueList.Add(new() { valueInt = b ? 1L : 0L } );
		val.valueList[^1].hasValue = true;
	}
	public void PushNull() {
		val.valueList.Add(new());
	}
	public void PushVar(LTVar v) => val.valueList.Add(v.val);

	public void PopAt(int index) => val.valueList.RemoveAt(index);
}
