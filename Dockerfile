FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY ["portal/portal.csproj", "portal/"]
RUN dotnet restore "portal/portal.csproj"

COPY . .
WORKDIR /src/portal
RUN dotnet publish "portal.csproj" --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 10000
ENTRYPOINT ["sh", "-c", "exec dotnet portal.dll --urls http://0.0.0.0:${PORT:-10000}"]
