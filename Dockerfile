# Builds the website and the server into one image. See docs/deployment.md.

# The website. It gets its own stage, so Node.js is not part of the final image.
FROM node:lts-slim AS frontend
WORKDIR /src/coderacer.client
COPY coderacer.client/package.json coderacer.client/package-lock.json ./
RUN npm ci
COPY coderacer.client/ ./
RUN npm run build

# The server. The finished website goes into wwwroot first, so publishing includes and compresses it.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend
WORKDIR /src/CodeRacer.Server
COPY CodeRacer.Server/CodeRacer.Server.csproj ./
RUN dotnet restore -p:SkipFrontend=true
COPY CodeRacer.Server/ ./
COPY --from=frontend /src/coderacer.client/dist/ ./wwwroot/
RUN dotnet publish -c Release -o /app --no-restore -p:SkipFrontend=true -p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
COPY --from=backend /app ./
USER $APP_UID
EXPOSE 10000
# The host chooses the port with PORT; 10000 is Render's default.
ENTRYPOINT ["sh", "-c", "exec dotnet CodeRacer.Server.dll --urls http://0.0.0.0:${PORT:-10000}"]
