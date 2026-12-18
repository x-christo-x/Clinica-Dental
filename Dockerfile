# =============================================================================
# Dockerfile - ClinicaDental (ASP.NET Core MVC + EF Core + PostgreSQL)
# Multi-stage build optimizado para Render (producción)
# =============================================================================

# -----------------------------------------------------------------------------
# Etapa 1: Build / Publicación
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copiar solo los archivos de proyecto para restaurar dependencias (capa de cache)
COPY ["ClinicaDental.slnx", "./"]
COPY ["ClinicaDental/ClinicaDental.csproj", "ClinicaDental/"]
RUN dotnet restore "ClinicaDental/ClinicaDental.csproj"

# Copiar el resto del código fuente
COPY . .
WORKDIR "/src/ClinicaDental"
RUN dotnet build "ClinicaDental.csproj" -c Release -o /app/build

# Publicar para producción (self-contained = false, depende del runtime image)
FROM build AS publish
RUN dotnet publish "ClinicaDental.csproj" -c Release -o /app/publish /p:UseAppHost=true

# -----------------------------------------------------------------------------
# Etapa 2: Runtime (imagen ligera)
# -----------------------------------------------------------------------------
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS runtime
WORKDIR /app

# Variables de entorno por defecto para producción
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_URLS=http://0.0.0.0:8080 \
    DOTNET_SYSTEM_GLOBALIZATION_INVARIANT=1 \
    DOTNET_ROLL_FORWARD=MajorVersion

# Instalar curl para healthchecks y openssl si se necesita
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl ca-certificates \
    && rm -rf /var/lib/apt/lists/*

# Copiar los archivos publicados desde la etapa anterior
COPY --from=publish /app/publish .

# Puerto expuesto (Render inyecta PORT en tiempo de ejecución)
EXPOSE 8080

# Punto de entrada: primero ejecuta migraciones de EF Core, luego inicia la app
ENTRYPOINT ["sh", "/app/entrypoint.sh"]
CMD ["dotnet", "ClinicaDental.dll"]