# Build context attendu : la racine du repo
# docker build -f src/services/Moderation/Moderation.Api/Dockerfile -t collector-moderation .

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json .
COPY src/Directory.Build.props src/Directory.Build.props
COPY src/shared/Collector.Backup/Collector.Backup.csproj src/shared/Collector.Backup/
COPY src/shared/Collector.Contracts/Collector.Contracts.csproj src/shared/Collector.Contracts/
COPY src/shared/Collector.Messaging/Collector.Messaging.csproj src/shared/Collector.Messaging/
COPY src/shared/Collector.Observability/Collector.Observability.csproj src/shared/Collector.Observability/
COPY src/services/Moderation/Moderation.Api/Moderation.Api.csproj src/services/Moderation/Moderation.Api/
RUN dotnet restore src/services/Moderation/Moderation.Api/Moderation.Api.csproj -r linux-x64

COPY src/shared/ src/shared/
COPY src/services/Moderation/Moderation.Api/ src/services/Moderation/Moderation.Api/
RUN dotnet publish src/services/Moderation/Moderation.Api/Moderation.Api.csproj -c Release -r linux-x64 --self-contained false -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
# apt lui-même a une CVE connue (TOCTOU lors d'une install, CVE-2026-109518) : le cache GHA par
# service (voir build-and-push dans pipeline.yml) peut réutiliser une couche de base plus ancienne
# que le dernier correctif publié par Microsoft, donc on force la mise à jour ici.
RUN apt-get update && apt-get upgrade -y apt && rm -rf /var/lib/apt/lists/*
RUN useradd --create-home appuser
COPY --from=build /app .
# Modèle de contrôle des photos (Apache 2.0, ADR 0037) : version et empreinte figées.
# Dans /app, qui existe déjà : un dossier créé par ADD prendrait les droits 644 du fichier et serait illisible pour appuser.
ADD --checksum=sha256:bdc941491cd09ae75c5f40b038a5cd64482fa4e2b5297747323c5cda31303920 --chmod=644 \
    https://huggingface.co/onnx-community/nsfw_image_detection-ONNX/resolve/1ceb3c7fe1e9f3f2507e6df577437f23a9149fd5/onnx/model_int8.onnx \
    /app/photos.onnx
ENV PhotoAnalysis__ModelPath=/app/photos.onnx
USER appuser

ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "Moderation.Api.dll"]
