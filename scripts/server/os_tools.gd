extends RefCounted
## Platform bits for the server GUI: start with the OS, firewall rules, folders, addresses.

const APP_NAME := "SmuckoDome Server"
const RUN_KEY := "HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run"


## Where the server keeps server.cfg, server.log and content.pck: next to the exe
## (or user://server when running from source).
static func base_dir() -> String:
	if OS.has_feature("editor"):
		var d := ProjectSettings.globalize_path("user://server")
		DirAccess.make_dir_recursive_absolute(d)
		return d
	return OS.get_executable_path().get_base_dir()


static func _launch_cmd() -> String:
	var exe := OS.get_executable_path()
	if OS.has_feature("editor"):
		return "\"%s\" --path \"%s\" -- --server-gui --minimized" % [exe, ProjectSettings.globalize_path("res://")]
	return "\"%s\" -- --minimized" % exe


static func _autostart_desktop() -> String:
	return OS.get_environment("HOME").path_join(".config/autostart/smuckodome-server.desktop")


static func autostart_supported() -> bool:
	return OS.get_name() in ["Windows", "Linux", "FreeBSD"]


## PowerShell with the script base64-encoded: no quoting can break, even with spaces in paths.
static func _ps(script: String, out: Array = []) -> int:
	var enc := Marshalls.raw_to_base64(script.to_utf16_buffer())
	return OS.execute("powershell", ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-EncodedCommand", enc], out, true)


static func _ps_quote(s: String) -> String:
	return "'" + s.replace("'", "''") + "'"


const RUN_PS := "HKCU:\\Software\\Microsoft\\Windows\\CurrentVersion\\Run"


static func autostart_enabled() -> bool:
	match OS.get_name():
		"Windows":
			return _ps("if (Get-ItemProperty -Path %s -Name %s -ErrorAction SilentlyContinue) { exit 0 } else { exit 1 }" \
				% [_ps_quote(RUN_PS), _ps_quote(APP_NAME)]) == 0
		"Linux", "FreeBSD":
			return FileAccess.file_exists(_autostart_desktop())
	return false


## Returns "" on success, otherwise what went wrong.
static func set_autostart(on: bool) -> String:
	match OS.get_name():
		"Windows":
			var out: Array = []
			var key := _ps_quote(RUN_PS)
			var code: int
			if on:
				code = _ps("New-ItemProperty -Path %s -Name %s -Value %s -PropertyType String -Force | Out-Null; exit 0" \
					% [key, _ps_quote(APP_NAME), _ps_quote(_launch_cmd())], out)
			else:
				code = _ps("Remove-ItemProperty -Path %s -Name %s -ErrorAction SilentlyContinue; exit 0" % [key, _ps_quote(APP_NAME)], out)
			return "" if code == 0 else "Windows said: %s" % "".join(PackedStringArray(out)).strip_edges()
		"Linux", "FreeBSD":
			if on:
				DirAccess.make_dir_recursive_absolute(_autostart_desktop().get_base_dir())
				var f := FileAccess.open(_autostart_desktop(), FileAccess.WRITE)
				if f == null:
					return "Can't write " + _autostart_desktop()
				f.store_string("[Desktop Entry]\nType=Application\nName=%s\nExec=%s\nX-GNOME-Autostart-enabled=true\n" % [APP_NAME, _launch_cmd()])
				f.close()
			elif FileAccess.file_exists(_autostart_desktop()):
				DirAccess.remove_absolute(_autostart_desktop())
			return ""
	return "Not supported on " + OS.get_name()


## Opens the needed ports in Windows Firewall (shows the admin prompt).
static func open_firewall(udp_lo: int, udp_hi: int, tcp: int) -> String:
	if OS.get_name() != "Windows":
		return "Only needed on Windows. (On Linux: allow UDP %d-%d and TCP %d in your firewall, if you run one.)" % [udp_lo, udp_hi, tcp]
	var cmd := "netsh advfirewall firewall delete rule name=\"SmuckoDome (game UDP)\" & " \
		+ "netsh advfirewall firewall delete rule name=\"SmuckoDome (updates TCP)\" & " \
		+ "netsh advfirewall firewall add rule name=\"SmuckoDome (game UDP)\" dir=in action=allow protocol=UDP localport=%d-%d & " % [udp_lo, udp_hi] \
		+ "netsh advfirewall firewall add rule name=\"SmuckoDome (updates TCP)\" dir=in action=allow protocol=TCP localport=%d" % tcp
	var ps := "Start-Process cmd -Verb RunAs -WindowStyle Hidden -ArgumentList %s" % _ps_quote("/c " + cmd)
	var enc := Marshalls.raw_to_base64(ps.to_utf16_buffer())
	OS.create_process("powershell", ["-NoProfile", "-WindowStyle", "Hidden", "-EncodedCommand", enc])
	return ""


## This PC's address on the home network. Skips virtual adapters (WSL / Hyper-V / VPNs / Docker)
## and prefers the usual home ranges: 192.168.x first, then 10.x, then 172.16-31.x.
const VIRTUAL := ["vethernet", "wsl", "hyper-v", "virtualbox", "vmware", "docker", "tailscale", "zerotier",
	"hamachi", "loopback", "bluetooth", "vpn", "tap", "tun", "virbr", "br-", "veth"]


static func _private_rank(a: String) -> int:
	if a.begins_with("192.168."):
		return 0
	if a.begins_with("10."):
		return 1
	if a.begins_with("172.") and int(a.get_slice(".", 1)) >= 16 and int(a.get_slice(".", 1)) <= 31:
		return 2
	return -1


static func lan_addresses() -> Array:
	var real: Array = []
	var virt: Array = []
	for itf in IP.get_local_interfaces():
		var label := (str(itf.get("friendly", "")) + " " + str(itf.get("name", ""))).to_lower()
		var is_virtual := false
		for v in VIRTUAL:
			if v in label:
				is_virtual = true
		for a in itf.get("addresses", []):
			if _private_rank(a) >= 0:
				(virt if is_virtual else real).append(a)
	var pick: Array = real if not real.is_empty() else virt
	pick.sort_custom(func(x, y): return _private_rank(x) < _private_rank(y) or (_private_rank(x) == _private_rank(y) and x < y))
	return pick
