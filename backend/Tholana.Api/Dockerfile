# Container image for the Tholana API. Used by Render (see render.yaml at the project root).
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Tholana.Api.csproj ./
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
# Render puts the app behind its own HTTPS proxy. This makes the API trust the forwarded address and scheme,
# so rate limits use the real client IP and HTTPS redirection does not loop.
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

# Render tells the app which port to listen on through the PORT variable (default 10000).
EXPOSE 10000
CMD ["sh", "-c", "ASPNETCORE_URLS=http://0.0.0.0:${PORT:-10000} exec dotnet Tholana.Api.dll"]
