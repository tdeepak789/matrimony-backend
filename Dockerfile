FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Matrimony.sln ./
COPY src/Matrimony.Domain/*.csproj src/Matrimony.Domain/
COPY src/Matrimony.Application/*.csproj src/Matrimony.Application/
COPY src/Matrimony.Infrastructure/*.csproj src/Matrimony.Infrastructure/
COPY src/Matrimony.Api/*.csproj src/Matrimony.Api/
COPY tests/Matrimony.UnitTests/*.csproj tests/Matrimony.UnitTests/
COPY tests/Matrimony.IntegrationTests/*.csproj tests/Matrimony.IntegrationTests/
RUN dotnet restore Matrimony.sln
COPY . .
RUN dotnet publish src/Matrimony.Api -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
# Runs as the non-root user provided by the base image.
USER $APP_UID
ENTRYPOINT ["dotnet", "Matrimony.Api.dll"]
