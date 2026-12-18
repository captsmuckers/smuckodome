extends RefCounted
## Golden cases: scripts/ui/credits.gd's text parts over the real CREDITS.txt files (C#: port/core/Credits/CreditsText.cs,
## tests: port/tests/Credits/CreditsTextTests.cs). other_lines(): every line worth showing (not the music block, not
## the CC BY model blocks, no "#" lines); cc_by_models(): the CC BY model rows; licence_text: the licence wording.
## The inputs ride along (each file's path and text), so the C# side parses exactly what Godot parsed.

const Credits = preload("res://scripts/ui/credits.gd")
const SRC := "scripts/ui/credits.gd"


func run(w) -> void:
	var files: Array = []
	for path in Credits.FILES:
		files.append({"path": path, "text": FileAccess.get_file_as_string(path) if FileAccess.file_exists(path) else ""})
	w.write_case("other_lines", SRC, [{"in": {"files": files}, "out": Credits.other_lines()}])
	w.write_case("cc_by_models", SRC, [{"in": {"files": files}, "out": Credits.cc_by_models()}])
	var lic: Array = []
	for k in ["CC BY 4.0", "CC BY 3.0", "CC0 1.0", "CC BY-SA 4.0", ""]:
		lic.append({"in": {"licence": k}, "out": str(Credits.LICENCE_TEXT.get(k, k))})
	w.write_case("licence_text", SRC, lic)
