# Build:  docker build -t woundai-api .
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY src/WoundAI.Core/ src/WoundAI.Core/
COPY src/WoundAI.Api/ src/WoundAI.Api/
RUN dotnet publish src/WoundAI.Api -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
# Persist these:
VOLUME ["/app/storage", "/data"]
ENV ConnectionStrings__Default="Data Source=/data/woundai.db"
EXPOSE 8080
ENTRYPOINT ["dotnet", "WoundAI.Api.dll"]
