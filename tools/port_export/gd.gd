extends RefCounted
## Golden cases: Core/Gd compat layer (C#: port/core/Gd/GdVar.cs, tests: port/tests/Gd/GdVarTests.cs, GdJsonTests.cs).
## Godot built-ins, no game script: int() / float() / truthiness / == on loose values, JSON.stringify / parse.
##   var_int, var_float, var_truthy, var_equal: GdVar.Int / Float / Truthy / Equal
##   json_stringify: JSON.stringify(v, indent) with the defaults (sort_keys = true, full_precision = false)
##   json_parse: JSON.parse_string(text) (written via JSON.new().parse(), which returns the same value without
##               printing an engine error on bad input: on error parse_string returns null)
## Values that JSON cannot carry are encoded: a float NaN / INF / -INF is {"__f": "nan" | "inf" | "-inf"}.

const SRC := "Godot 4.7.2 built-ins (int(), float(), bool(), ==, JSON)"


## Encode a value so the golden writer can store it (non-finite floats -> {"__f": ...}).
static func enc(v):
	if v is float:
		if is_nan(v):
			return {"__f": "nan"}
		if is_inf(v):
			return {"__f": "inf" if v > 0 else "-inf"}
		return v
	if v is Array:
		var out: Array = []
		for e in v:
			out.append(enc(e))
		return out
	if v is Dictionary:
		var out := {}
		for k in v:
			out[k] = enc(v[k])
		return out
	return v


## Key order of every dictionary in v, depth first: dict -> [[key, order(value)], ...], array -> [order(e), ...], else null.
static func order(v):
	if v is Dictionary:
		var out: Array = []
		for k in v:
			out.append([k, order(v[k])])
		return out
	if v is Array:
		var out: Array = []
		for e in v:
			out.append(order(e))
		return out
	return null


func _values() -> Array:
	return [
		0, 1, -1, 7, -7, 42, 255, 1000000, -1000000, 2147483647, -2147483648, 4294967296,
		9223372036854775807, -9223372036854775808,
		0.0, -0.0, 0.5, -0.5, 1.0, -1.0, 2.5, -2.5, 3.7, -3.7, 0.1, 1.0 / 3.0, 99.99999, 123456.789, 1e15, -1e15,
		1e18, -1e18, 9.0e18, 2.5e-7, 1e-300, NAN, INF, -INF,
		true, false, null,
		"", "0", "1", "-1", "+1", "42", "-42", " 42", "42 ", " 4 2 ", "4_2", "1,000", "12abc", "abc12", "abc", "a1b2c3",
		"3.7", "-3.7", "3.", ".5", "-.5", "0.0", "-0", "-0.0", "1e5", "1E5", "1e-5", "2.5e3", "1e400", "-1e400",
		"0x1F", "0b101", "0o17", "1-2", "--5", "-+5", "+-5", "5-", "- 5", "1.2.3", "1..2", "nan", "NaN", "inf",
		"-inf", "INF", "true", "false", "null", "١٢", "１２", "é5", "9223372036854775807", "-9223372036854775808",
		"123456789012", "0-5", "-0-5", "---5", "a-5", "1-", "5.-3", "00012", "-00012", "3.14159265358979", "\t7", "\n8", "Infinity",
		[], [0], [1, 2], [null], [[]], {}, {"a": 1}, {"": null}, {"k": []},
	]


func run(w) -> void:
	var vals := _values()
	var items: Array

	# int(x): float truncates toward zero, bool 0/1, String -> to_int(). null and containers error: not exported.
	# Doubles outside the int64 range are undefined in C++ (not exported).
	items = []
	for v in vals:
		if v == null or v is Array or v is Dictionary:
			continue
		if v is float and (is_nan(v) or is_inf(v) or absf(v) >= 9.2e18):
			continue
		if v is String and not _int_safe(v):
			continue
		var r: int = int(v)
		items.append({"id": "int(%s %s)" % [type_string(typeof(v)), JSON.stringify(enc(v))], "in": {"v": enc(v)}, "out": r})
	w.write_case("var_int", SRC, items)

	# float(x): ints widen, bool 0/1, String -> to_float() (Godot's own strtod: not always correctly rounded).
	items = []
	var fvals: Array = vals.duplicate()
	var g := RandomNumberGenerator.new()
	g.seed = 6061
	for k in 80:
		var t := ""
		for c in g.randi_range(1, 18):
			t += str(g.randi_range(0, 9))
		var p := g.randi_range(0, t.length())
		if p > 0 and p < t.length() and g.randf() < 0.7:
			t = t.substr(0, p) + "." + t.substr(p)
		if g.randf() < 0.3:
			t += ["e", "E"][k % 2] + str(g.randi_range(-40, 40))
		if g.randf() < 0.3:
			t = "-" + t
		fvals.append(t)
	for v in fvals:
		if v == null or v is Array or v is Dictionary:
			continue
		var r: float = float(v)
		items.append({"id": "float(%s %s)" % [type_string(typeof(v)), JSON.stringify(enc(v))], "in": {"v": enc(v)}, "out": enc(r)})
	w.write_case("var_float", SRC, items)

	# Truthiness: `if v:`.
	items = []
	for v in vals:
		var t := false
		if v:
			t = true
		items.append({"id": "truthy(%s %s)" % [type_string(typeof(v)), JSON.stringify(enc(v))], "in": {"v": enc(v)}, "out": t})
	w.write_case("var_truthy", SRC, items)

	# ==: every valid pair from a smaller table (same type, int vs float, null vs anything, containers deep-compared).
	var eq_vals: Array = [
		0, 1, -1, 3, 0.0, -0.0, 1.0, 3.0, 3.5, NAN, INF, true, false, null, "", "0", "1", "3", "a", "A", "é",
		[], [1], [1.0], [1, 2], [2, 1], ["1"], [[1]], [[1.0]], {}, {"a": 1}, {"a": 1.0}, {"a": 2}, {"b": 1},
		{"a": 1, "b": 2}, {"b": 2, "a": 1}, {"a": [1]},
	]
	items = []
	for a in eq_vals:
		for b in eq_vals:
			if not _comparable(a, b):
				continue
			var e: bool = a == b
			items.append({"id": "%s == %s" % [JSON.stringify(enc(a)), JSON.stringify(enc(b))],
				"in": {"a": enc(a), "b": enc(b)}, "out": e})
	w.write_case("var_equal", SRC, items)

	_json(w)


## Pairs GDScript's == accepts. Others (int vs bool, int vs String, Array vs Dictionary...) are runtime errors.
func _comparable(a, b) -> bool:
	var ta := typeof(a)
	var tb := typeof(b)
	if ta == tb or ta == TYPE_NIL or tb == TYPE_NIL:
		return true
	return (ta == TYPE_INT or ta == TYPE_FLOAT) and (tb == TYPE_INT or tb == TYPE_FLOAT)


## to_int() overflow prints an engine error (and saturates): keep the exported strings inside int64.
func _int_safe(s: String) -> bool:
	var digits := 0
	for c in s:
		if c >= "0" and c <= "9":
			digits += 1
	return digits < 19 or s == "9223372036854775807" or s == "-9223372036854775808"


func _json(w) -> void:
	var g := RandomNumberGenerator.new()
	g.seed = 5150
	var items: Array = []

	var specimens: Array = [
		null, true, false, 0, 1, -1, 42, 9223372036854775807, -9223372036854775808, 4294967296,
		0.0, -0.0, 1.0, -1.0, 0.5, 2.5, 0.1, 0.2, 0.3, 1.0 / 3.0, 2.0 / 3.0, 123456.789, 1e10, 1e15, 1e16, 1e17,
		1e20, 1e21, 1e100, 1e300, 2.5e-7, 1e-5, 1e-10, 1e-20, 1.5e-30, 1e-31, 3e-32, 1.234e-32, 9.99e-33, 1e-33, 1e-34, 1.5e-35, 1e-300, 2.2250738585072014e-308, 1.7976931348623157e308, 3.14159265358979,
		99.99999999999999, 12345678.9, 0.000123456789, -273.15, 100.0, 1234567890123.0,
		"", "a", "hello world", "quote \" here", "back\\slash", "slash / here", "new\nline", "tab\there",
		"cr\rlf", "\b\f", "del \u007f", "é", "日本語", "😀 emoji", "mixed é 😀 \" \\ \n",
		[], {}, [[]], [{}], {"a": {}}, [1, 2.0, "3", null, true],
		{"b": 1, "a": 2, "c": [3, 4.5]},
		{"z": 1, "Z": 2, "a": 3, "A": 4, "_": 5, "10": 6, "9": 7, "": 8},
		{"é": 1, "e": 2, "😀": 3, "ｚ": 4, "z": 5, "日": 6},
		{"name": "Smucko", "coins": 150, "owned": ["hat_cone", "shades"], "outfit": {"head": "hat_cone"},
			"chips": 0, "rev": 3, "ratio": 0.75},
		{"nested": {"deep": {"deeper": [1, [2, [3, {"x": 1.5}]]]}}, "list": [{"b": 2, "a": 1}, {}]},
	]
	for k in 120:   # random floats of every magnitude, and random ints
		var f := g.randf() * pow(10.0, g.randi_range(-12, 22))
		if g.randf() < 0.3:
			f = -f
		specimens.append(f)
		specimens.append(g.randi_range(-2000000000, 2000000000) * (1 if k % 3 else 4294967))
	var mixed: Array = []
	for k in 30:
		var d := {}
		for j in g.randi_range(0, 6):
			var key := ""
			for c in g.randi_range(1, 4):
				key += "abcXYZ_09é"[g.randi_range(0, 9)]
			match g.randi_range(0, 4):
				0: d[key] = g.randi_range(-100, 100)
				1: d[key] = g.randf_range(-1000.0, 1000.0)
				2: d[key] = [g.randi_range(0, 9), g.randf(), "s"]
				3: d[key] = {"x": g.randi_range(0, 5)}
				4: d[key] = key
		mixed.append(d)
	specimens.append_array(mixed)

	for i in specimens.size():
		var v = specimens[i]
		for indent in ["", "\t", "  "]:
			items.append({"id": "stringify#%d indent=%s" % [i, JSON.stringify(indent)], "in": {"v": v, "indent": indent},
				"out": JSON.stringify(v, indent)})
	w.write_case("json_stringify", SRC, items)

	items = []
	var texts: Array = [
		"", " ", "null", "true", "false", "0", "-0", "1", "-1", "42", "3.5", "-3.5", "1e5", "1E5", "1e+5", "1e-5",
		"2.5E-3", "0.1", "0.30000000000000004", "123456789012345678", "9223372036854775807", "9007199254740993",
		"1.7976931348623157e308", "1e-300", "1e400", "-1e400", "  3  ", "3 4", "01", "1.", ".5", "+1", "-", "--1",
		"0x10", "NaN", "Infinity", "nul", "tru", "True", "\"\"", "\"abc\"", "\"unterminated", "\"a\\\"b\"",
		"\"a\\\\b\"", "\"\\/\"", "\"\\b\\f\\n\\r\\t\"", "\"\\u00e9\"", "\"\\u65e5\\u672c\"", "\"\\ud83d\\ude00\"",
		"\"\\ud83d\"", "\"\\x41\"", "\"tab\there\"", "\"é 😀\"", "[]", "{}", "[1,2,3]", "[1, 2.5, \"x\", null, true]",
		"[1,]", "[,1]", "[1 2]", "[", "]", "{", "}", "{\"a\":1}", "{\"a\" 1}", "{\"a\":}", "{a:1}", "{'a':1}",
		"{\"a\":1,}", "{\"b\":1,\"a\":2}", "{\"a\":1,\"a\":2}", "{\"a\":1,\"b\":2,\"a\":3}", "{1:2}",
		"{\"a\":{\"b\":{\"c\":[1,{\"d\":null}]}}}", "[[[[[]]]]]", "[\n  1,\n  2\n]", "{\n\t\"k\": \"v\"\n}",
		"\t\n {\"x\" : [ ] } \r\n", "[1]x", "{}{}", "/* c */ 1", "// c\n1",
		"{\"name\":\"Smucko\",\"coins\":150.0,\"owned\":[\"hat_cone\"],\"outfit\":{\"head\":\"hat_cone\"},\"rev\":3}",
	]
	var deep := ""
	for i in 1500:
		deep += "["
	for i in 1500:
		deep += "]"
	texts.append(deep)
	var ok_deep := ""
	for i in 40:   # (the C# test harness reads JSON up to depth 64)
		ok_deep += "["
	for i in 40:
		ok_deep += "]"
	texts.append(ok_deep)
	for k in 100:   # random numbers as text: pins the number parser (Godot's own strtod)
		var digits := ""
		for c in g.randi_range(1, 19):
			digits += str(g.randi_range(0, 9))
		var t := digits
		if g.randf() < 0.6:
			var p := g.randi_range(0, digits.length())
			t = digits.substr(0, p) + "." + digits.substr(p) if p > 0 and p < digits.length() else digits
		if g.randf() < 0.3:
			t += "e" + str(g.randi_range(-30, 30))
		if g.randf() < 0.3:
			t = "-" + t
		texts.append(t)
	for t in mixed:   # our own output parses back
		texts.append(JSON.stringify(t))
		texts.append(JSON.stringify(t, "\t"))
	for i in texts.size():
		var text: String = texts[i]
		var j := JSON.new()
		var err := j.parse(text)
		var v = j.data if err == OK else null
		items.append({"id": "parse#%d %s" % [i, JSON.stringify(text.left(40))], "in": {"text": text},
			"out": {"value": enc(v), "type": type_string(typeof(v)), "order": order(v)}})
	w.write_case("json_parse", SRC, items)

	# Nesting limit: "[" * d + "]" * d parses for d up to Godot's max depth, then fails (null). Found by bisection.
	var lo := 1
	var hi := 4096
	while lo < hi:
		var mid := (lo + hi + 1) / 2
		if _nest_ok(mid):
			lo = mid
		else:
			hi = mid - 1
	items = []
	for d in [1, 2, 64, lo - 1, lo, lo + 1, lo + 2, 4096]:
		for dicts in [false, true]:
			items.append({"id": "depth %d (dicts=%s)" % [d, dicts], "in": {"depth": d, "dicts": dicts},
				"out": _nest_ok(d, dicts)})
	w.write_case("json_depth", SRC, items)


## Does a d-deep nest parse? Arrays: [[[]]] (d brackets); dicts: {"a":{"a":{}}} (d braces).
func _nest_ok(d: int, dicts := false) -> bool:
	var t := ""
	for i in d - 1:
		t += "{\"a\":" if dicts else "["
	t += "{" if dicts else "["
	for i in d:
		t += "}" if dicts else "]"
	return JSON.new().parse(t) == OK
