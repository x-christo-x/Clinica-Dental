# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Keep the project file at the same nested path it has in the repository.
# The Docker build context must be the repository root.
COPY ["ClinicaDental/ClinicaDental.csproj", "ClinicaDental/"]
RUN dotnet restore "ClinicaDental/ClinicaDental.csproj"

# Copy the rest of the project and publish
COPY . .
RUN dotnet publish "ClinicaDental/ClinicaDental.csproj" --no-restore -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080

# Render injects PORT at runtime; the entrypoint binds Kestrel to that port.
COPY entrypoint.sh /app/entrypoint.sh
RUN chmod +x /app/entrypoint.sh

EXPOSE 8080

ENTRYPOINT ["/app/entrypoint.sh"]
