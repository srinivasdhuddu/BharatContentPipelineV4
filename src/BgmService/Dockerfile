FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/BgmService/BgmService.csproj", "src/BgmService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/BgmService/BgmService.csproj"
COPY src/BgmService/. src/BgmService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/BgmService/BgmService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/BgmService/BgmService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "BgmService.dll"]
