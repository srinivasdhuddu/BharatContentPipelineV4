# DEPLOY.0 — canonical 4-stage template.
# Deviation: `base` layers ffmpeg on top of the aspnet runtime — required by
# the RenderIR → mp4 backend.  Documented in docs/dockerfile-template.md §"When to deviate".

FROM mcr.microsoft.com/dotnet/aspnet:10.0-preview AS base
WORKDIR /app
EXPOSE 8080
RUN apt-get update \
 && apt-get install -y --no-install-recommends ffmpeg \
 && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:10.0-preview AS build
WORKDIR /src
COPY ["src/CinematicRenderService/CinematicRenderService.csproj", "src/CinematicRenderService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/CinematicRenderService/CinematicRenderService.csproj"
COPY . .
RUN dotnet build "src/CinematicRenderService/CinematicRenderService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/CinematicRenderService/CinematicRenderService.csproj" \
    -c Release -o /app/publish \
    /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "CinematicRenderService.dll"]
