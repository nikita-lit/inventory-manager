FROM mcr.microsoft.com/dotnet/runtime:10.0 AS base
USER $APP_UID
WORKDIR /app

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG BUILD_CONFIGURATION=Release
WORKDIR /src
COPY ["Directory.Build.props", "Directory.Packages.props", "./"]
COPY ["src/IM.Worker/IM.Worker.csproj", "src/IM.Worker/"]
RUN dotnet restore "src/IM.Worker/IM.Worker.csproj"
COPY ["src/IM.Worker/", "src/IM.Worker/"]
RUN dotnet publish "src/IM.Worker/IM.Worker.csproj" -c $BUILD_CONFIGURATION --no-restore -o /app/publish /p:UseAppHost=false

FROM base AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "IM.Worker.dll"]
