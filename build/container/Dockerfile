# Image of the server for amd64 and arm64 (ADR 0039). The program is published before, see make-context.sh, so nothing
# runs in here and both architectures get exactly the same files.
# "chiseled" has no shell and no package manager and runs as the user "app" (1654); "extra" adds the languages and time
# zones that sorting names and showing local times need.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled-extra

COPY LICENSE LICENSING.md /licenses/
COPY LICENSES /licenses/LICENSES
COPY app /app
# Belongs to the user of the server, so that a new volume can be written to.
COPY --chown=1654:1654 data /data

WORKDIR /app
# A container is a server that nobody sits at (design "Anmeldung"): longer passwords, and no computer is known without a sign-in.
ENV RUNNERSDESK_SERVER__MODE=server
# The server takes passwords only over HTTPS, which a reverse proxy in front of the container has to provide (ADR 0049). Only its headers tell
# the original protocol and the address of the caller, so without this nobody could sign in.
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
# ASPNETCORE_HTTP_PORTS comes from the base image and would only cause a warning, because the server sets its own port.
ENV RUNNERSDESK_DATA=/data ASPNETCORE_HTTP_PORTS=
EXPOSE 5080
USER 1654
ENTRYPOINT ["dotnet", "RunnersDesk.Server.dll"]
