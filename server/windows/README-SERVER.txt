SMUCKODOME: WINDOWS SERVER
=================================

What runs here
  A room manager (start-server.bat). Friends open the game, type this server's address, see the lobbies,
  join one or create their own. Every lobby is its own background process, so lobbies can't lag each other.
  Empty lobbies close themselves after 5 minutes.

One-time setup
  0. Friends get the game from the release's client folder (SmuckoDome.exe, or the Linux build).
     They only ever download that once; new mini-games arrive automatically.
  1. Put this folder somewhere permanent, e.g. C:\SmuckoDome
  2. Right-click open-firewall.bat, "Run as administrator".
  3. On the router, forward to this PC:  UDP 9960-9979  and  TCP 9980
  4. Double-click start-server.bat.

DNS name (e.g. gaming.yourdomain.com)
  Point an A record at your home IP. Friends type that name into the game's Server box.
  If the domain is on Cloudflare, the record must be "DNS only" (grey cloud): Cloudflare's proxy drops game UDP.
  Game traffic (UDP) can't go through an Nginx Proxy Manager *proxy host*; forward those ports on the router
  (or use NPM "Streams", one per UDP port).
  Downloads CAN go through NPM: make a proxy host  gaming.yourdomain.com -> http://THIS-PC:9980  with SSL,
  then put  https://gaming.yourdomain.com/content.pck  in a file named content-url.txt next to start-server.bat
  and restart it. Then TCP 9980 doesn't need to be open to the internet.

Updating the game
  Automatic: every time you start the server, the manager checks the latest GitHub release
  (github.com/captsmuckers/smuckodome) and installs a newer content.pck by itself.
  So to update: close the start-server window and start it again.
  It only ever moves forward, and checks the download against GitHub's checksum.
  Turn it off with an empty file named no-auto-update.txt next to start-server.bat.
  By hand: copy the new content.pck over the old one (or run tools/deploy.sh from the dev machine).
  The manager restarts itself within 5 s. Lobbies already in progress finish on the old version;
  friends' games download the new version automatically the next time they open the lobby list.

Start with Windows
  Task Scheduler > Create Task > "Run whether user is logged on or not", trigger "At startup",
  action: start-server.bat, "Start in": this folder.

Check it from another PC
  SmuckoDome.console.exe --headless -- --browse=gaming.yourdomain.com      (lists lobbies)
  or open  http://gaming.yourdomain.com:9980/version  in a browser.
