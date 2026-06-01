FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/IntelligenceService/IntelligenceService.csproj", "src/IntelligenceService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/IntelligenceService/IntelligenceService.csproj"
COPY src/IntelligenceService/. src/IntelligenceService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/IntelligenceService/IntelligenceService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/IntelligenceService/IntelligenceService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
  CMD wget -qO- http://localhost:8080/health || exit 1
ENTRYPOINT ["dotnet", "IntelligenceService.dll"]
