# syntax=docker/dockerfile:1
# ASP.NET Core 10 API. Built from the repository root (see .dockerignore): docker compose -f deploy/docker-compose.yml build api

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
# Restore first, from the project files only, so a code change doesn't download every package again.
COPY GymManagementAPI/GymManagementAPI.csproj GymManagementAPI/
COPY GymManagementBLL/GymManagementBLL.csproj GymManagementBLL/
COPY GymManagementDAL/GymManagementDAL.csproj GymManagementDAL/
RUN dotnet restore GymManagementAPI/GymManagementAPI.csproj
COPY GymManagementAPI/ GymManagementAPI/
COPY GymManagementBLL/ GymManagementBLL/
COPY GymManagementDAL/ GymManagementDAL/
RUN dotnet publish GymManagementAPI/GymManagementAPI.csproj -c Release -o /app --no-restore /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
# curl: the container health check. fonts-dejavu-core: ClosedXML measures column widths for Excel exports.
RUN apt-get update \
 && apt-get install -y --no-install-recommends curl fonts-dejavu-core \
 && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app .
# /data holds uploads, payment screenshots and the Data Protection keys (a Docker volume, backed up nightly).
RUN mkdir -p /data/uploads /data/private-uploads /data/keys /app/logs && chown -R app:app /data /app/logs
ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_NOLOGO=1
USER app
EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=90s --retries=3 \
  CMD curl -fsS http://localhost:8080/health > /dev/null || exit 1
ENTRYPOINT ["dotnet", "GymManagementAPI.dll"]
