extends RefCounted
## Shared by the phase-4 mode exporters (tools/port_export/mode_*.gd). Not an area (the leading "_" keeps
## tools/port_export.gd from running it).
##
## A mode's game.gd extends round_mode.gd / mode.gd, names the Net autoload and preloads engine scripts, so it does
## not compile under --script. Like rounds.gd, an exporter builds ONE flat script out of the REAL source text: the
## constants, vars and functions it names are cut out of the file (every line kept as written), plus shims for the
## engine-side parts (a fake `game`, `Net`, player bodies...). Any piece missing from the sources fails the export
## loudly, so a renamed function cannot silently leave stale golden data.

var err := ""


## The full text of `func name(` (or `static func name(`) up to the next top-level line.
static func func_src(src: String, fname: String) -> String:
	var lines := src.split("\n")
	for i in lines.size():
		if lines[i].begins_with("func %s(" % fname) or lines[i].begins_with("static func %s(" % fname):
			var out := PackedStringArray([lines[i]])
			var j := i + 1
			while j < lines.size() and (lines[j] == "" or lines[j].begins_with("\t") or lines[j].begins_with("#")):
				out.append(lines[j])
				j += 1
			while out.size() > 1 and (out[out.size() - 1].strip_edges() == "" or out[out.size() - 1].begins_with("#")):
				out.remove_at(out.size() - 1)
			return "\n".join(out)
	return ""


## A top-level `const NAME ...` / `var NAME ...`, including continuation lines while brackets are open.
static func decl(src: String, kw: String, name: String) -> String:
	var lines := src.split("\n")
	for i in lines.size():
		var l: String = lines[i]
		if not (l.begins_with("%s %s " % [kw, name]) or l.begins_with("%s %s:" % [kw, name]) or l.begins_with("%s %s=" % [kw, name]) or l == "%s %s" % [kw, name]):
			continue
		var out := PackedStringArray([l])
		var depth := _depth(l)
		var j := i + 1
		while depth > 0 and j < lines.size():
			out.append(lines[j])
			depth += _depth(lines[j])
			j += 1
		return "\n".join(out)
	return ""


static func _depth(l: String) -> int:
	var d := 0
	var q := ""
	var k := 0
	while k < l.length():
		var c := l[k]
		if q != "":
			if c == "\\":
				k += 1
			elif c == q:
				q = ""
		elif c == "\"" or c == "'":
			q = c
		elif c == "#":
			break
		elif c in "([{":
			d += 1
		elif c in ")]}":
			d -= 1
		k += 1
	return d


func need(s: String, what: String) -> String:
	if s == "":
		err += "missing %s; " % what
	return s


func swap(s: String, a: String, b: String, what: String) -> String:
	if not a in s:
		err += "no '%s' in %s; " % [a, what]
	return s.replace(a, b)


## Cut pieces out of `path` (res://...). spec: {"consts": [...], "vars": [...], "funcs": [...],
## "swaps": {fname: [[from, to], ...]}, "rename": {fname: new_name}}. Returns the source text.
func cut(path: String, spec: Dictionary) -> String:
	var src := FileAccess.get_file_as_string(path)
	if src == "":
		err += "cannot read %s; " % path
		return ""
	var parts := PackedStringArray()
	for c in spec.get("consts", []):
		parts.append(need(decl(src, "const", c), "%s const %s" % [path, c]))
	for v in spec.get("vars", []):
		parts.append(need(decl(src, "var", v), "%s var %s" % [path, v]))
	var swaps: Dictionary = spec.get("swaps", {})
	var rename: Dictionary = spec.get("rename", {})
	for f in spec.get("funcs", []):
		var s := need(func_src(src, f), "%s func %s" % [path, f])
		for pair in swaps.get(f, []):
			s = swap(s, pair[0], pair[1], "%s %s" % [path, f])
		if rename.has(f):
			s = s.replace("func %s(" % f, "func %s(" % rename[f])
		parts.append(s)
	return "\n\n\n".join(parts)


## Compile the pieces into one script (prefix = "extends RefCounted" + shims). null (and err) on failure.
func build(who: String, pieces: Array) -> GDScript:
	if err != "":
		printerr("port_export %s: the sources changed shape: %s fix tools/port_export/%s.gd" % [who, err, who])
		return null
	var scr := GDScript.new()
	scr.source_code = "\n\n\n".join(PackedStringArray(pieces)) + "\n"
	if scr.reload() != OK:
		printerr("port_export %s: the composite script did not compile" % who)
		return null
	return scr


static func v3(v: Vector3) -> Array:
	return [v.x, v.y, v.z]


static func v2(v: Vector2) -> Array:
	return [v.x, v.y]
