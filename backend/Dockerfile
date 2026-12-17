# Build context is the repository root (see docker-compose.yml).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY backend/src/BrightPath.Api/BrightPath.Api.csproj backend/src/BrightPath.Api/
RUN dotnet restore backend/src/BrightPath.Api/BrightPath.Api.csproj
COPY backend/src/ backend/src/
RUN dotnet publish backend/src/BrightPath.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "BrightPath.Api.dll"]
