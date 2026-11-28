SUBURBAN DISASTER: WINDOWS SERVER
=================================

What runs here
  A room manager (start-server.bat). Friends open the game, type this server's address, see the lobbies,
  join one or create their own. Every lobby is its own background process, so lobbies can't lag each other.
  Empty lobbies close themselves after 5 minutes.

One-time setup
  1. Put this folder somewhere permanent, e.g. C:\SuburbanDisaster
  2. Download Godot 4.7.2 for Windows (64-bit) from godotengine.org. In the zip there are two exes:
     use the one ending in _console.exe. Copy it here and rename it to godot.exe
  3. Right-click open-firewall.bat, "Run as administrator".
  4. On the router, forward to this PC:  UDP 7777-7787  and  TCP 7790
  5. Double-click start-server.bat.

DNS name (e.g. gaming.yourdomain.com)
  Point an A record at your home IP. Friends type that name into the game's Server box.
  If the domain is on Cloudflare, the record must be "DNS only" (grey cloud): Cloudflare's proxy drops game UDP.
  Game traffic (UDP) can't go through an Nginx Proxy Manager *proxy host*; forward those ports on the router
  (or use NPM "Streams", one per UDP port).
  Downloads CAN go through NPM: make a proxy host  gaming.yourdomain.com -> http://THIS-PC:7790  with SSL,
  then put  https://gaming.yourdomain.com/content.pck  in a file named content-url.txt next to start-server.bat
  and restart it. Then TCP 7790 doesn't need to be open to the internet.

Updating the game
  Copy the new content.pck over the old one (or run tools/deploy.sh from the dev machine).
  The manager restarts itself within 5 s. Lobbies already in progress finish on the old version;
  friends' games download the new version automatically the next time they open the lobby list.

Start with Windows
  Task Scheduler > Create Task > "Run whether user is logged on or not", trigger "At startup",
  action: start-server.bat, "Start in": this folder.

Check it from another PC
  godot --headless --path . -- --browse=gaming.yourdomain.com      (lists lobbies)
  or open  http://gaming.yourdomain.com:7790/version  in a browser.
