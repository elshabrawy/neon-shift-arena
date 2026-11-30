# Neon Shift game server (UDP 9050). Build from the repo root:
#   docker build -t neonshift-server .
#   docker run -d --name neonshift --restart unless-stopped -p 9050:9050/udp -v neonshift-data:/data neonshift-server
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY shared/NeonShift.Core/ shared/NeonShift.Core/
COPY shared/NeonShift.Protocol/ shared/NeonShift.Protocol/
COPY server/NeonShift.Server/ server/NeonShift.Server/
RUN rm -rf shared/*/bin shared/*/obj server/*/bin server/*/obj \
 && dotnet publish server/NeonShift.Server -c Release -o /app

FROM mcr.microsoft.com/dotnet/runtime:10.0
WORKDIR /app
COPY --from=build /app .
ENV NEONSHIFT_DATA=/data NEONSHIFT_PORT=9050
VOLUME /data
EXPOSE 9050/udp
ENTRYPOINT ["dotnet", "NeonShift.Server.dll"]
