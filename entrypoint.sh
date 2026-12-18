#!/bin/sh
# =============================================================================
# entrypoint.sh - ClinicaDental
# Punto de entrada para producción en Render.
# Las migraciones de EF Core se aplican automáticamente al iniciar la app
# (configurado en Program.cs).
# =============================================================================
set -e

echo ">>> Entrypoint iniciado..."
echo ">>> Entorno: ${ASPNETCORE_ENVIRONMENT:-Production}"
echo ">>> Puerto: ${PORT:-8080}"

# Render inyecta la variable PORT; la app debe escuchar en ese puerto
export ASPNETCORE_URLS="http://0.0.0.0:${PORT:-8080}"

echo ">>> Iniciando la aplicación en ${ASPNETCORE_URLS}..."
exec dotnet ClinicaDental.dll
