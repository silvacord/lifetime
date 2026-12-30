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
}

public class LTVar(string name, string varNamespace, string varClass, LTVarTypeComplex varType, bool isConstant, LTVarAccess access) : ILifetimeVar {
	public union LTVarValue(string, long, double, List<LTVarValue?>) {
		public long AsInt() => this is long v ? v : 0;
		public ulong AsUInt() => (ulong)AsInt();
		public double AsFloat() => this is double v ? v : 0.0;
		public string AsStr() => this is string v ? v : "";
		public LTVarValue? At(int index) => this is List<LTVarValue?> v ? v[index] : throw new InvalidCastException("can't index a nonlist value"); 
		public void Push(LTVarValue? value) {
			if (this is List<LTVarValue?> l) l.Add(value);
		}
		public void PopAt(int index) {
			if (this is List<LTVarValue?> l) l.RemoveAt(index);
		}
	}
	public string Name { get; set; } = name;
	public string Namespace { get; set; } = varNamespace;
	public string Class { get; set; } = varClass;
	public LTVarTypeComplex Type { get; set; } = varType;
	public int CollectionLength => Value switch {
		List<LTVarValue?> l => l.Count,
		null => 0,
		_ => 0
	};
	public bool Constant { get; set; } = isConstant;
	public bool IsNull => Value == null;
	public LTVarAccess Access { get; init; } = access;
	public Action? OnValueGet { get; set; } = null;
	public Action? OnValueSet { get; set; } = null;
	public LTVarValue? Value { get; set; } = new();
	public long? AsInt() => Value?.AsInt();
	public ulong? AsUInt() => (ulong?)AsInt();
	public double? AsFloat() => Value?.AsFloat();
	public string? AsStr() => Value?.AsStr();
	public LTVarValue? At(int index) => Value?.At(index);
	public void Push(LTVarValue? v) => Value?.Push(v);
	public void PopAt(int index) => Value?.PopAt(index);

	public const long BOOL_TRUE = 1;
	public const long BOOL_FALSE = 0;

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

	public static LTVar SimpleMut(LTVarTypeComplex type, string name, LTVarValue value, string _namespace, string _class) {
		LTVar v = new(name, _namespace, _class, type, false, LTVarAccess.Public);
		v.Value = value;
		return v;
	}

	public static LTVar SimpleConst(LTVarTypeComplex type, string name, LTVarValue value, string _namespace, string _class) {
		LTVar v = SimpleMut(type, name, value, _namespace, _class);
		v.Constant = true;
		return v;
	}

	public static LTVar SimpleBlank(LTVarTypeComplex type, string name, string _namespace, string _class, bool forceDefaultValue = false) {
		return new(name, _namespace, _class, type, forceDefaultValue, LTVarAccess.Public);
	}
}
