FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY EventPlatform.csproj .
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/wwwroot/uploads
ENV ASPNETCORE_ENVIRONMENT=Production
# Render/Railway inject PORT; default 8080 for local docker
CMD ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} dotnet EventPlatform.dll"]
