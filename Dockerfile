# One image for the whole app: the Angular build is served by the ASP.NET Core API.
#   docker build -t ledgerlens .
#   docker run -p 8080:8080 ledgerlens                                  # demo mode
#   docker run -p 8080:8080 -e ANTHROPIC_API_KEY=... ledgerlens        # live mode

FROM node:22-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS api
WORKDIR /src
COPY api/LedgerLens.Api/LedgerLens.Api.csproj LedgerLens.Api/
RUN dotnet restore LedgerLens.Api/LedgerLens.Api.csproj
COPY api/LedgerLens.Api/ LedgerLens.Api/
RUN dotnet publish LedgerLens.Api/LedgerLens.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=api /app .
COPY --from=web /web/dist/web/browser ./wwwroot
# Hosts such as Render, Railway and Fly.io sit behind a proxy that sets X-Forwarded-For.
ENV Proxy__TrustForwardedHeaders=true
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER $APP_UID
# Render and Railway pass the port in $PORT; default to 8080 elsewhere.
ENTRYPOINT ["sh", "-c", "ASPNETCORE_HTTP_PORTS=${PORT:-8080} exec dotnet LedgerLens.Api.dll"]
