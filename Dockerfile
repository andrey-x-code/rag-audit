# syntax=docker/dockerfile:1
FROM mcr.microsoft.com/dotnet/sdk:10.0.404-noble AS build
WORKDIR /src
ARG PROJECT_NAME
COPY global.json Directory.Build.props Directory.Packages.props RagAudit.slnx ./
COPY src/RagAudit.Dashboard/*.csproj src/RagAudit.Dashboard/
COPY src/RagAudit.Datasets/*.csproj src/RagAudit.Datasets/
COPY src/RagAudit.Evaluation/*.csproj src/RagAudit.Evaluation/
COPY src/RagAudit.Evaluation.Api/*.csproj src/RagAudit.Evaluation.Api/
COPY src/RagAudit.Evaluation.Worker/*.csproj src/RagAudit.Evaluation.Worker/
COPY src/RagAudit.RagService/*.csproj src/RagAudit.RagService/
RUN dotnet restore "src/$PROJECT_NAME/$PROJECT_NAME.csproj"
COPY src/ ./src/
RUN dotnet publish "src/$PROJECT_NAME/$PROJECT_NAME.csproj" --configuration Release --no-restore --output /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-noble AS runtime
WORKDIR /app
LABEL org.opencontainers.image.source="https://github.com/andrey-x-code/rag-audit"
RUN apt-get update && apt-get install -y --no-install-recommends curl
COPY --from=build /app/publish ./
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
USER app
