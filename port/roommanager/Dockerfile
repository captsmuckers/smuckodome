# SmuckoDome room manager + Unity dedicated server rooms in one container.
# Build from the port/ folder (the manager compiles port/core/RoomManager, Gd and Net/LaunchArgs.cs):
#   docker build -f port/roommanager/Dockerfile -t smuckodome-server port
# Run (host networking: the manager hands out a range of UDP ports and sees real client addresses):
#   docker run -d --name smuckodome --network host -v smuckodome-data:/srv/smuckodome/data \
#     -e UPDATE_REPO=owner/repo smuckodome-server
# Without host networking, publish the manager port, every room port and the status port, and set STATUS=local
# (Docker's userland proxy can make outside clients look like 172.17.0.1, a private address):
#   docker run -d -p 7884:7884/udp -p 7885-7887:7885-7887/udp -p 7888:7888 -e PORT=7884 -e ROOMS=7885-7887 \
#     -e HTTP_PORT=7888 -e STATUS=local -v smuckodome-data:/srv/smuckodome/data smuckodome-server
# The server build (SmuckoDomeServer-linux-x64.zip) is not baked in: the auto-update downloads it into the data
# volume on first start (UPDATE_REPO), or copy it there yourself. A new zip restarts the manager on it; running rooms
# keep going on the old build. Logs go to stdout and data/server.log; each room logs to data/logs/room-PORT.log.

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY core/RoomManager core/RoomManager
COPY core/Gd core/Gd
COPY core/Net/LaunchArgs.cs core/Net/LaunchArgs.cs
COPY roommanager/SmuckoDome.RoomManager.csproj roommanager/
COPY roommanager/src roommanager/src
RUN dotnet publish roommanager/SmuckoDome.RoomManager.csproj -c Release -r linux-x64 -o /out

FROM debian:bookworm-slim
# ca-certificates + libssl3: HTTPS to GitHub; libstdc++6: the Unity server; tini: reaps rooms that outlive a manager
# restart and passes docker stop on to the whole process group.
RUN apt-get update && apt-get install -y --no-install-recommends ca-certificates libssl3 libstdc++6 tini \
 && rm -rf /var/lib/apt/lists/* \
 && useradd --create-home --uid 10001 smucko
WORKDIR /srv/smuckodome
COPY --from=build /out/SmuckoDomeRoomManager ./
COPY roommanager/linux/start-server.sh ./
RUN chmod +x SmuckoDomeRoomManager start-server.sh && mkdir -p data && chown smucko:smucko data
USER smucko
ENV DATA=/srv/smuckodome/data
VOLUME /srv/smuckodome/data
EXPOSE 9960-9979/udp 9980/tcp
ENTRYPOINT ["tini", "-g", "--", "/srv/smuckodome/start-server.sh"]
