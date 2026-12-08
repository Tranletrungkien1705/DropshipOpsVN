# Giai đoạn 1: Build Frontend React + Vite -> wwwroot
FROM node:20-alpine AS frontend
WORKDIR /src/clientapp
COPY clientapp/package*.json ./
RUN npm ci --no-audit --no-fund
COPY clientapp/ ./
RUN npm run build

# Giai đoạn 2: Build Backend .NET 8 tối ưu RAM cho Render Free (512MB)
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS backend
WORKDIR /src
COPY DropshipOpsVN.csproj ./
COPY Platform/VinaCore.Core/VinaCore.Core.csproj ./Platform/VinaCore.Core/
RUN dotnet restore DropshipOpsVN.csproj -m:1 /nr:false /p:UseSharedCompilation=false
COPY . ./
COPY --from=frontend /src/wwwroot ./wwwroot
RUN dotnet publish DropshipOpsVN.csproj -c Release -p:LangVersion=12.0 -o /app/publish --no-restore \
    -m:1 /nr:false /p:UseSharedCompilation=false

# Giai đoạn 3: Runtime nhẹ gọn, chạy với user không đặc quyền (non-root) và lắng nghe PORT
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app

RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core && rm -rf /var/lib/apt/lists/*

ENV ASPNETCORE_ENVIRONMENT=Production
ENV PORT=8080
ENV DOTNET_PROCESSOR_COUNT=1
ENV DOTNET_GCServer=0
ENV DOTNET_GCHeapHardLimit=0x10000000
ENV DOTNET_TieredPGO=0
ENV DOTNET_hostBuilder__reloadConfigOnChange=false

COPY --from=backend /app/publish ./
RUN mkdir -p /app/data && chown -R app:app /app

USER app
EXPOSE 8080
ENTRYPOINT ["dotnet", "DropshipOpsVN.dll"]
