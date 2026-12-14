FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY backend/SIM.GeprekRazen.Domain/SIM.GeprekRazen.Domain.csproj backend/SIM.GeprekRazen.Domain/
COPY backend/SIM.GeprekRazen.Application/SIM.GeprekRazen.Application.csproj backend/SIM.GeprekRazen.Application/
COPY backend/SIM.GeprekRazen.Infrastructure/SIM.GeprekRazen.Infrastructure.csproj backend/SIM.GeprekRazen.Infrastructure/
COPY backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj backend/SIM.GeprekRazen.Api/
RUN dotnet restore backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj

COPY backend/ backend/
RUN dotnet publish backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj \
    --configuration Release \
    --output /app/publish \
    --no-restore

FROM mcr.microsoft.com/dotnet/sdk:8.0 AS development
WORKDIR /src
COPY backend/ backend/
RUN dotnet restore backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj
ENV ASPNETCORE_URLS=http://+:8080
ENV DOTNET_USE_POLLING_FILE_WATCHER=1
EXPOSE 8080
ENTRYPOINT ["dotnet", "watch", "--project", "backend/SIM.GeprekRazen.Api/SIM.GeprekRazen.Api.csproj", "run", "--no-launch-profile", "--urls", "http://0.0.0.0:8080"]

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "SIM.GeprekRazen.Api.dll"]
