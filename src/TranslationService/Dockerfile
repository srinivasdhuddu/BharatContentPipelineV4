FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/TranslationService/TranslationService.csproj", "src/TranslationService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/TranslationService/TranslationService.csproj"
COPY src/TranslationService/. src/TranslationService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/TranslationService/TranslationService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/TranslationService/TranslationService.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "TranslationService.dll"]
