SMUCKODOME: WINDOWS SERVER
=================================

What runs here
  A room manager (start-server.bat). Friends open the game, type this server's address, see the lobbies,
  join one or create their own. Every lobby is its own background process, so lobbies can't lag each other.
  Empty lobbies close themselves after 5 minutes.

One-time setup
  0. Friends get the game from GitHub releases (SmuckoDome.exe, or the Linux build).
     They only ever download that once; new mini-games arrive automatically.
  1. Put this folder somewhere permanent, e.g. C:\SmuckoDome
  2. Double-click "SmuckoDome Server.exe". It shows players, lobbies, the version and live logs.
  3. In its Settings page:
       - "Open ports in Windows Firewall" (Windows asks for permission once)
       - "Start with Windows" so it comes back after a reboot (it starts minimized to the tray)
  4. On the router, forward to this PC:  UDP 9960-9979  and  TCP 9980

  Closing the window keeps the server running in the tray (change that in Settings).
  "Stop server" (or the tray menu) shuts down the server and every lobby.
  Prefer no window? start-server.bat runs the same server in a console instead.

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
  So to update: Stop server, start it again (or reboot). "Check for updates" on the dashboard
  does the same and restarts by itself if there's something new.
  It only ever moves forward, and checks the download against GitHub's checksum.
  Turn it off in Settings (or, for start-server.bat, with an empty no-auto-update.txt next to it).
  By hand: copy the new content.pck over the old one (or run tools/deploy.sh from the dev machine).
  The manager restarts itself within 5 s. Lobbies already in progress finish on the old version;
  friends' games download the new version automatically the next time they open the lobby list.

Start with Windows
  Settings > "Start with Windows" (adds it to your Windows startup, minimized to the tray).
  To run it even when nobody is logged in, use Task Scheduler with start-server.bat instead.

Check it from another PC
  "SmuckoDome Server.console.exe" --headless -- --browse=gaming.yourdomain.com      (lists lobbies)
  or open  http://gaming.yourdomain.com:9980/version  in a browser.
