namespace Kitbox.Lifetime;

public enum LTVarType {
	obj, str, boolean,
	i8, i16, i32, i64,
	u8, u16, u32, u64,
	list,
}

public enum LTVarAccess { Public, Private }
public interface ILifetimeVar : ICloneable {
	public string Name { get; set; }
	public string Namespace { get; set; }
	public string Class { get; set; }
	[Obsolete("Use .Types instead.")]
	public LTVarType Type { get; }
	public List<LTVarType> Types { get; set; }
	public bool Constant { get; set; }
	public bool IsNull { get; }
	public LTVarAccess Access { get; init; }
	public Action? OnValueGet { get; set; }
	public Action? OnValueSet { get; set; }
	public long? AsInt(int index = -1);
	public ulong? AsUInt(int index = -1);
	public string? AsStr(int index = -1);
	public bool? AsBool(int index = -1);
	public void AssignInt(long i, int index = -1);
	public void AssignUInt(ulong u, int index = -1);
	public void AssignStr(string s, int index = -1);
	public void AssignBool(bool b, int index = -1);
	public void AssignNull(int index = -1);
	public void PushInt(long i);
	public void PushUInt(ulong u);
	public void PushStr(string s);
	public void PushBool(bool b);
	public void PushNull();
	public void PopAt(int index);
}

public class LTVar(string name, string varNamespace, string varClass, List<LTVarType> varTypes, bool isConstant, LTVarAccess access) : ILifetimeVar {
	public class LTVarValue
	{
		internal string valueStr = "";
		internal long valueInt = 0L;
		internal List<LTVarValue> valueList = [];
		internal bool hasValue = false;
	}
	public string Name { get; set; } = name;
	public string Namespace { get; set; } = varNamespace;
	public string Class { get; set; } = varClass;
	public LTVarType Type => Types[0];
	public List<LTVarType> Types { get; set; } = varTypes;
	public int CollectionLength => val.valueList.Count;
	public bool Constant { get; set; } = isConstant;
	public bool IsNull => !val.hasValue;
	public LTVarAccess Access { get; init; } = access;
	public Action? OnValueGet { get; set; } = null;
	public Action? OnValueSet { get; set; } = null;
	internal LTVarValue val = new();

	public static LTVar SimpleMut(List<LTVarType> types, string name, string value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, types, false, LTVarAccess.Public);
		v.AssignStr(value);
		return v;
	}
	public static LTVar SimpleMut(List<LTVarType> types, string name, long value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, types, false, LTVarAccess.Public);
		v.AssignInt(value);
		return v;
	}
	public static LTVar SimpleMut(List<LTVarType> types, string name, ulong value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, types, false, LTVarAccess.Public);
		v.AssignUInt(value);
		return v;
	}
	public static LTVar SimpleMut(List<LTVarType> types, string name, bool value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, types, false, LTVarAccess.Public);
		v.AssignBool(value);
		return v;
	}

	public static LTVar SimpleConst(List<LTVarType> types, string name, string value, string _namespace, string _class) {
		LTVar v = SimpleMut(types, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(List<LTVarType> types, string name, long value, string _namespace, string _class) {
		LTVar v = SimpleMut(types, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(List<LTVarType> types, string name, ulong value, string _namespace, string _class) {
		LTVar v = SimpleMut(types, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(List<LTVarType> types, string name, bool value, string _namespace, string _class) {
		LTVar v = SimpleMut(types, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}

	public static LTVar SimpleList(List<LTVarType> listValueTypes, string name, string _namespace, string _class) {
		return new(name, _namespace, _class, [LTVarType.list, ..listValueTypes], false, LTVarAccess.Public);
	}
	public static LTVar SimpleBlank(List<LTVarType> types, string name, string _namespace, string _class) {
		return new(name, _namespace, _class, types, false, LTVarAccess.Public);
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

	public void PopAt(int index) => val.valueList.RemoveAt(index);

	public object Clone() => MemberwiseClone();
}
