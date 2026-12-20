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
	public LTVarType Type { get; set; }
	public bool Constant { get; set; }
	public bool IsNull { get; }
	public LTVarAccess Access { get; init; }
	public Action? OnValueGet { get; set; }
	public Action? OnValueSet { get; set; }
	public long? AsInt(int index = -1);
	public ulong? AsUInt(int index = -1);
	public string? AsStr(int index = -1);
	public bool? AsBool(int index = -1);
	public void AssignInt(long i);
	public void AssignUInt(ulong u);
	public void AssignStr(string s);
	public void AssignBool(bool b);
	public void AssignNull();
    public void PushInt(long i);
    public void PushUInt(ulong u);
    public void PushStr(string s);
    public void PushBool(bool b);
	public void PopAt(int index);
}

public class LTVar(string name, string varNamespace, string varClass, LTVarType varType, bool isConstant, LTVarAccess access) : ILifetimeVar {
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
	public LTVarType Type { get; set; } = varType;
	public LTVarType CollectionInnerType { get; set; } = LTVarType.obj;
	public int CollectionLength => val.valueList.Count;
	public bool Constant { get; set; } = isConstant;
	public bool IsNull => !val.hasValue;
	public LTVarAccess Access { get; init; } = access;
	public Action? OnValueGet { get; set; } = null;
	public Action? OnValueSet { get; set; } = null;
	internal LTVarValue val = new();

	public static LTVar SimpleMut(LTVarType type, string name, string value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignStr(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarType type, string name, long value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignInt(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarType type, string name, ulong value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignUInt(value);
		return v;
	}
	public static LTVar SimpleMut(LTVarType type, string name, bool value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.AssignBool(value);
		return v;
	}

	public static LTVar SimpleConst(LTVarType type, string name, string value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}
	public static LTVar SimpleConst(LTVarType type, string name, long value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
    }
    public static LTVar SimpleConst(LTVarType type, string name, ulong value, string _namespace, string _class) {
        LTVar v = SimpleMut(type, name, value, _namespace, _class);
        v.Constant = true;
        return v;
    }
    public static LTVar SimpleConst(LTVarType type, string name, bool value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}

	public static LTVar SimpleList(LTVarType listValueType, string name, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, LTVarType.list, false, LTVarAccess.Public);
		v.CollectionInnerType = listValueType;
		return v;
    }
    public static LTVar SimpleBlank(LTVarType type, string name, string _namespace, string _class) {
        return new(name, _namespace, _class, type, false, LTVarAccess.Public);
    }

    public long? AsInt(int index = -1) => index != -1 ? val.valueList[index].valueInt : (IsNull ? null : val.valueInt);
	public void AssignInt(long i) {
		val.valueInt = i;
        val.hasValue = true;
    }
    public ulong? AsUInt(int index = -1) => index != -1 ? (ulong)val.valueList[index].valueInt : (IsNull ? null : (ulong)val.valueInt);
    public void AssignUInt(ulong u) {
        val.valueInt = (long)u;
        val.hasValue = true;
	}
	public string? AsStr(int index = -1) => index != -1 ? val.valueList[index].valueStr : (IsNull ? null : val.valueStr);
	public void AssignStr(string s) {
        val.valueStr = s;
        val.hasValue = true;
	}
	public bool? AsBool(int index = -1) => index != -1 ? val.valueList[index].valueInt != 0L : (val.valueInt != 0L && val.hasValue);
	public void AssignBool(bool b) {
        val.valueInt = b ? 1L : 0L;
        val.hasValue = true;
	}
	public void AssignNull() => val.hasValue = false;

	public void PushInt(long i) => val.valueList.Add(new() { valueInt = i });
    public void PushUInt(ulong u) => val.valueList.Add(new() { valueInt = (long)u } );
    public void PushStr(string s) => val.valueList.Add(new() { valueStr = s } );
	public void PushBool(bool b) => val.valueList.Add(new() {  valueInt = b ? 1L : 0L } );

	public void PopAt(int index) => val.valueList.RemoveAt(index);

    public object Clone() => MemberwiseClone();
}
