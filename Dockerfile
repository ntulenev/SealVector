FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /work
COPY . .
RUN --mount=type=cache,target=/root/.nuget/packages \
    dotnet publish src/Playground/Playground.csproj -c Release -o /out /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /out/ .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Playground.dll"]
