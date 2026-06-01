FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/MotionDirectorService/MotionDirectorService.csproj", "src/MotionDirectorService/"]
COPY ["src/SharedLibrary/SharedLibrary.csproj", "src/SharedLibrary/"]
RUN dotnet restore "src/MotionDirectorService/MotionDirectorService.csproj"
COPY src/MotionDirectorService/. src/MotionDirectorService/
COPY src/SharedLibrary/. src/SharedLibrary/
RUN dotnet build "src/MotionDirectorService/MotionDirectorService.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "src/MotionDirectorService/MotionDirectorService.csproj" -c Release -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENTRYPOINT ["dotnet", "MotionDirectorService.dll"]
