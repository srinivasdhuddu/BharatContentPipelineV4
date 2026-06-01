FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/ContentService/ContentService.csproj", "src/ContentService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/ContentService/ContentService.csproj"
COPY src/ContentService/. src/ContentService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/ContentService/ContentService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/ContentService/ContentService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "ContentService.dll"]
