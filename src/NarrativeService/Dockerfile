FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/NarrativeService/NarrativeService.csproj", "src/NarrativeService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/NarrativeService/NarrativeService.csproj"
COPY src/NarrativeService/. src/NarrativeService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/NarrativeService/NarrativeService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/NarrativeService/NarrativeService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "NarrativeService.dll"]
