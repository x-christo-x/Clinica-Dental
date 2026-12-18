# Stage 1: Build & Publish
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src

# Copy csproj and restore dependencies first for better layer caching
COPY ["ClinicaDental/ClinicaDental.csproj", "./"]
RUN dotnet restore "ClinicaDental/ClinicaDental.csproj"

# Copy the rest of the project and publish
COPY . .
RUN dotnet publish "ClinicaDental/ClinicaDental.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Stage 2: Runtime
FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_ENVIRONMENT=Production
ENV ASPNETCORE_HTTP_PORTS=8080

EXPOSE 8080

ENTRYPOINT ["dotnet", "ClinicaDental.dll"]