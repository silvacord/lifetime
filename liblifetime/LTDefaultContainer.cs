namespace Kitbox.Lifetime;
public partial class LTInterpreter {
	private class _ {
		internal static (LTVar?, LTError?) sys_io_print(ref LTRuntimeContainer c, LTVarCollection a) {
			foreach (var v in a.Values) LogMsg(v.AsStr(), ref c);
			return (null, null);
		}
		internal static (LTVar?, LTError?) sys_io_print_line(ref LTRuntimeContainer c, LTVarCollection a) {
			foreach (var v in a.Values) LogMsg(v.AsStr(), ref c, true);
			return (null, null);
		}
		internal static (LTVar?, LTError?) sys_io_read_line(ref LTRuntimeContainer c, LTVarCollection a)
			=> (LTVar.SimpleMut(LTVarType.str, "_answer", c.InputHandler(a[0].AsStr()), "sys", "io"), null);

		internal static (LTVar?, LTError?) sys_tools_is_null(ref LTRuntimeContainer c, LTVarCollection a)
			=> (LTVar.SimpleConst(LTVarType.boolean, "_ret", a[0].IsNull ? LTVar.BOOL_TRUE : LTVar.BOOL_FALSE, "sys", "tools"), null);
		internal static (LTVar?, LTError?) sys_tools_split_str(ref LTRuntimeContainer c, LTVarCollection a) {
			var str = a[0].AsStr();
			var separator = a[1].AsStr();
			var list = LTVar.SimpleBlank(new(LTVarType.list, [LTVarType.str]), "_list", "sys", "tools", true);
			if (str == null || separator == null) return (list, null);
			foreach (var s in str.Split(separator))
				list.Push(s);
			return (list, null);
		}
		internal static (LTVar?, LTError?) sys_tools_int32_to_str(ref LTRuntimeContainer c, LTVarCollection a)
			=> (LTVar.SimpleMut(LTVarType.str, "_num", (a[0].AsInt() ?? 0).ToString(), "sys", "tools"), null);
		
		internal static (LTVar?, LTError?) sys_dev_bindns(ref LTRuntimeContainer c, LTVarCollection a) {
			c.bindedNamespaces.Add(a[0].AsStr());
			return (null, null);
		}
		internal static (LTVar?, LTError?) sys_dev_unbindns(ref LTRuntimeContainer c, LTVarCollection a) {
			if (c.bindedNamespaces.Contains(a[0].AsStr()))
				c.bindedNamespaces.Remove(a[0].AsStr());
			return (null, null);
		}

		internal static (LTVar?, LTError?) Isys_fl_open(ref LTRuntimeContainer c, LTVarCollection a, FileAccess access) {
			string? name = a[0].AsStr();
			if (name is null)
				return (null, "File name is null");
			if (!File.Exists(a[0].AsStr()))
				return (null, "File not found: " + name);

			c.Handles.Add(File.Open(name, FileMode.Open, access));
			return (LTVar.SimpleConst(LTVarType.i32, "_handleinx", c.Handles.Count-1, "sys", "fl"), null);
		}

		internal static (LTVar?, LTError?) sys_fl_open_r(ref LTRuntimeContainer c, LTVarCollection a) => Isys_fl_open(ref c, a, FileAccess.Read);
		internal static (LTVar?, LTError?) sys_fl_open_w(ref LTRuntimeContainer c, LTVarCollection a) => Isys_fl_open(ref c, a, FileAccess.Write);
		internal static (LTVar?, LTError?) sys_fl_open_rw(ref LTRuntimeContainer c, LTVarCollection a) => Isys_fl_open(ref c, a, FileAccess.ReadWrite);
		internal static (LTVar?, LTError?) sys_fl_close(ref LTRuntimeContainer c, LTVarCollection a) {
			int handleInx = (int)a[0].AsInt(); // not scary anymore (although maybe cuz it can be null)
			if (handleInx >= c.Handles.Count)
				return (null, $"Invalid handle index: {handleInx} (>= {c.Handles.Count} handles in container)");
			if (c.Handles[handleInx] == null)
				return (null, "Handle is closed already");

			c.Handles[handleInx]!.Close();
			c.Handles[handleInx] = null;
			return (null, null);
		}
		internal static (LTVar?, LTError?) sys_fl_read_as_str(ref LTRuntimeContainer c, LTVarCollection a) {
			int handleInx = (int)a[0].AsInt();
			if (handleInx >= c.Handles.Count)
				return (null, $"Invalid handle index: {handleInx} (>= {c.Handles.Count} handles in container)");

			// misnomer to call a FileStream a handle but imo it kinda makes sense
			FileStream? handle = c.Handles[handleInx];
			if (handle == null)
				return (null, "Handle is closed");
			if (!handle.CanRead)
				return (null, "Can't read from nonreadable handle");

			string content;
			long currentPos = handle.Position;
			handle.Position = 0;
			using (StreamReader s = new(handle, leaveOpen: true))
				content = s.ReadToEnd();
			handle.Position = currentPos;

			return (LTVar.SimpleConst(LTVarType.str, "_filecontent", content, "sys", "fl"), null);
		}
		internal static (LTVar?, LTError?) sys_fl_enum_dir(ref LTRuntimeContainer c, LTVarCollection a) {
			if (!Directory.Exists(a[0].AsStr()))
				return (null, $"Directory '{a[0].AsStr()}' does not exist");
			var list = LTVar.SimpleBlank(new(LTVarType.list, [LTVarType.str]), "_files", "sys", "fl", true);
			foreach (var f in Directory.EnumerateFiles(a[0].AsStr()))
				list.Push(Path.GetFileName(f));
			return (list, null);
		}
		
		internal static (LTVar?, LTError?) sys_test_ret_true(ref LTRuntimeContainer c, LTVarCollection a)
			=> (LTVar.SimpleConst(LTVarType.boolean, "_v", LTVar.BOOL_TRUE, "sys", "test"), null);
		internal static (LTVar?, LTError?) sys_test_ret_false(ref LTRuntimeContainer c, LTVarCollection a)
			=> (LTVar.SimpleConst(LTVarType.boolean, "_v", LTVar.BOOL_FALSE, "sys", "test"), null);
		internal static (LTVar?, LTError?) sys_test_print_line_arr(ref LTRuntimeContainer c, LTVarCollection a) {
			for (int i = 0; i < a[0].CollectionLength; i++) LogMsg(a[0].At(i)?.AsStr(), ref c, true);
			return (null, null);
		}

		internal static (LTVar?, LTError?) sys_rt_lt_ver(ref LTRuntimeContainer c, LTVarCollection a)
			=> (LTVar.SimpleConst(LTVarType.str, "_ver", LTInfo.Version, "sys", "rt"), null);
		
		internal static (LTVar?, LTError?) sys_error_get_message(ref LTRuntimeContainer c, LTVarCollection a) {
			if (c.caughtError == null) return (null, "Function called outside of catch statement");
			return (LTVar.SimpleConst(LTVarType.str, "_msg", c.caughtError.Message, "sys", "error"), null);
		}
		internal static (LTVar?, LTError?) sys_error_get_line_num(ref LTRuntimeContainer c, LTVarCollection a) {
			if (c.caughtError == null) return (null, "Function called outside of catch statement");
			return (LTVar.SimpleConst(LTVarType.i32, "_msg", c.caughtError.Line.Number, "sys", "error"), null);
		}
		internal static (LTVar?, LTError?) sys_error_get_line_content(ref LTRuntimeContainer c, LTVarCollection a) {
			if (c.caughtError == null) return (null, "Function called outside of catch statement");
			return (LTVar.SimpleConst(LTVarType.str, "_msg", c.caughtError.Line.Content, "sys", "error"), null);
		}
		
		internal static (LTVar?, LTError?) sys_math_sin(ref LTRuntimeContainer c, LTVarCollection a) {
			double? angle = a[0].AsFloat();
			if (angle == null)
				return (null, "Cannot take the sine of null");
			return (LTVar.SimpleConst(LTVarType.f64, "_sin", Math.Sin((double)angle), "sys", "math"), null);
		}
		internal static (LTVar?, LTError?) sys_math_cos(ref LTRuntimeContainer c, LTVarCollection a) {
			double? angle = a[0].AsFloat();
			if (angle == null)
				return (null, "Cannot take the cosine of null");
			return (LTVar.SimpleConst(LTVarType.f64, "_cos", Math.Cos((double)angle), "sys", "math"), null);
		}
		internal static (LTVar?, LTError?) sys_math_tg(ref LTRuntimeContainer c, LTVarCollection a) {
			double? angle = a[0].AsFloat();
			if (angle == null)
				return (null, "Cannot take the tangent of null");
			return (LTVar.SimpleConst(LTVarType.f64, "_tg", Math.Tan((double)angle), "sys", "math"), null);
		}
		internal static (LTVar?, LTError?) sys_math_sqrt(ref LTRuntimeContainer c, LTVarCollection a) {
			double? num = a[0].AsFloat();
			if (num == null)
				return (null, "Cannot take the square root of null");
			if (num < 0)
				return (null, "Number cannot be negative");
			return (LTVar.SimpleConst(LTVarType.f64, "_sqrt", Math.Sqrt((double)num), "sys", "math"), null);
		}
		internal static (LTVar?, LTError?) sys_math_pow(ref LTRuntimeContainer c, LTVarCollection a) {
			double? bottom = a[0].AsFloat();
			double? top = a[1].AsFloat();
			if (bottom == null)
				return (null, "Bottom value cannot be null");
			if (top == null)
				return (null, "Top value cannot be null");
			return (LTVar.SimpleConst(LTVarType.f64, "_pow", Math.Pow((double)bottom, (double)top), "sys", "math"), null);
		}
	}
	public static LTRuntimeContainer DefaultContainer() => LTRuntimeContainer.Create([
		// class: !sys->io
		new("print", "sys", "io", LTVarType.obj, LTVarAccess.Public, [], true, _.sys_io_print),
		new("print_line", "sys", "io", LTVarType.obj, LTVarAccess.Public, [], true, _.sys_io_print_line),
		new("read_line", "sys", "io", LTVarType.str, LTVarAccess.Public, [(LTVarType.str, "question")], false, _.sys_io_read_line),
		// class: !sys->tools
		new("is_null", "sys", "tools", LTVarType.boolean, LTVarAccess.Public, [(LTVarType.obj, "object")], false, _.sys_tools_is_null),
		new("split_str", "sys", "tools", new(LTVarType.list, [LTVarType.str]), LTVarAccess.Public, [(LTVarType.str, "string"), (LTVarType.str, "separator")], false, _.sys_tools_split_str),
		new("int32_to_str", "sys", "tools", LTVarType.str, LTVarAccess.Public, [(LTVarType.i32, "number")], false, _.sys_tools_int32_to_str),
		//new("create_array", "sys", "tools", [LTVarType.obj], LTVarAccess.Public, [], true, _.sys_tools_split_str),
		// class: !sys->dev
		new("bindns", "sys", "dev", LTVarType.obj, LTVarAccess.Public, [(LTVarType.str, "namespace")], false, _.sys_dev_bindns),
		new("unbindns", "sys", "dev", LTVarType.obj, LTVarAccess.Public, [(LTVarType.str, "namespace")], false, _.sys_dev_unbindns),
		// class: !sys->fl
		new("open_r", "sys", "fl", LTVarType.i32, LTVarAccess.Public, [(LTVarType.str, "filename")], false, _.sys_fl_open_r),
		new("open_w", "sys", "fl", LTVarType.i32, LTVarAccess.Public, [(LTVarType.str, "filename")], false, _.sys_fl_open_w),
		new("open_rw", "sys", "fl", LTVarType.i32, LTVarAccess.Public, [(LTVarType.str, "filename")], false, _.sys_fl_open_rw),
		new("close", "sys", "fl", LTVarType.obj, LTVarAccess.Public, [(LTVarType.i32, "handle")], false, _.sys_fl_close),
		new("read_as_str", "sys", "fl", LTVarType.str, LTVarAccess.Public, [(LTVarType.i32, "handle")], false,  _.sys_fl_read_as_str),
		new("enum_dir", "sys", "fl", new(LTVarType.list, [LTVarType.str]), LTVarAccess.Public, [(LTVarType.str, "path")], false, _.sys_fl_enum_dir),
		// class: !sys->test
		new("ret_true", "sys", "test", LTVarType.boolean, LTVarAccess.Public, [], false, _.sys_test_ret_true),
		new("ret_false", "sys", "test", LTVarType.boolean, LTVarAccess.Public, [], false, _.sys_test_ret_false),
		new("print_line_arr", "sys", "test", LTVarType.obj, LTVarAccess.Public, [(new(LTVarType.list, [LTVarType.str]), "arr")], false, _.sys_test_print_line_arr),
		// class: !sys->rt
		new("lt_ver", "sys", "rt", LTVarType.str, LTVarAccess.Public, [], false, _.sys_rt_lt_ver),
		// class: !sys->error
		new("get_message", "sys", "error", LTVarType.str, LTVarAccess.Public, [], false, _.sys_error_get_message),
		new("get_line_num", "sys", "error", LTVarType.i32, LTVarAccess.Public, [], false, _.sys_error_get_line_num),
		new("get_line_content", "sys", "error", LTVarType.str, LTVarAccess.Public, [], false, _.sys_error_get_line_content),
		// class: !sys->math
		new("sin", "sys", "math", LTVarType.f64, LTVarAccess.Public, [(LTVarType.f64, "angle")], false, _.sys_math_sin),
		new("cos", "sys", "math", LTVarType.f64, LTVarAccess.Public, [(LTVarType.f64, "angle")], false, _.sys_math_cos),
		new("tg", "sys", "math", LTVarType.f64, LTVarAccess.Public, [(LTVarType.f64, "angle")], false, _.sys_math_tg),
		new("sqrt", "sys", "math", LTVarType.f64, LTVarAccess.Public, [(LTVarType.f64, "num")], false, _.sys_math_sqrt),
		new("pow", "sys", "math", LTVarType.f64, LTVarAccess.Public, [(LTVarType.f64, "bottom"), (LTVarType.f64, "top")], false, _.sys_math_pow),
	], []);
}
