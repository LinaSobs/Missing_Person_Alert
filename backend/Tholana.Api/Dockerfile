# Container image for the Tholana API. Build context is ./backend so the API can reference
# the shared persistence project. Used by Render (see render.yaml at the project root).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy project files first so Docker can cache the NuGet restore layer.
COPY Tholana.Api/Tholana.Api.csproj Tholana.Api/
COPY Tholana.Persistence/Tholana.Persistence.csproj Tholana.Persistence/
COPY Tholana.Migrations.SqlServer/Tholana.Migrations.SqlServer.csproj Tholana.Migrations.SqlServer/
COPY Tholana.Migrations.MySql/Tholana.Migrations.MySql.csproj Tholana.Migrations.MySql/
RUN dotnet restore Tholana.Api/Tholana.Api.csproj

COPY . .
RUN dotnet publish Tholana.Api/Tholana.Api.csproj -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 10000
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-10000} exec dotnet Tholana.Api.dll"]
