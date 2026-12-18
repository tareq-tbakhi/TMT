# One Dockerfile for every service. Build from the server/ folder, for example:
#   docker build --build-arg PROJECT=services/Organizations/Medaigency.Organizations.Api -t medaigency/organizations .
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
ARG PROJECT
WORKDIR /src
COPY . .
RUN dotnet publish "$PROJECT" -c Release -o /app \
    && mv "/app/$(basename "$PROJECT")" /app/entrypoint

# Chiseled image: no shell, no package manager, runs as a non-root user.
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled
WORKDIR /app
COPY --from=build /app .
ENTRYPOINT ["/app/entrypoint"]
