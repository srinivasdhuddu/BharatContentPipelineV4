FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

# KAN-34 — FirstMovieCinematic3DDispatcher shells out to `ffmpeg` to mux the
# silent Blender mp4 with the per-beat voice wav. Install via apt so the
# binary is present in the runtime image (was previously missing -> dispatcher
# threw 'No such file or directory' for ffmpeg after the third real shot).
RUN apt-get update \
 && apt-get install -y --no-install-recommends ffmpeg \
 && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/OrchestratorService/OrchestratorService.csproj", "src/OrchestratorService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/OrchestratorService/OrchestratorService.csproj"
COPY . .
RUN dotnet build "src/OrchestratorService/OrchestratorService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/OrchestratorService/OrchestratorService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "OrchestratorService.dll"]
