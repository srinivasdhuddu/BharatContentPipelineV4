FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/AssetIntelligenceService/AssetIntelligenceService.csproj", "src/AssetIntelligenceService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/AssetIntelligenceService/AssetIntelligenceService.csproj"
COPY src/AssetIntelligenceService/. src/AssetIntelligenceService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/AssetIntelligenceService/AssetIntelligenceService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/AssetIntelligenceService/AssetIntelligenceService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "AssetIntelligenceService.dll"]
