FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/StyleService/StyleService.csproj", "src/StyleService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/StyleService/StyleService.csproj"
COPY src/StyleService/. src/StyleService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/StyleService/StyleService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/StyleService/StyleService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "StyleService.dll"]
