# 1. Setup 
# dotnet restore & build
FROM mcr.microsoft.com/dotnet/sdk AS build
# Menentukan Directory
WORKDIR /src
# Menyalin file project API
COPY ["src/KodaStore.Api/KodaStore.Api.csproj", "src/KodaStore.Api/"]
# Menyalin file project Application
COPY ["src/KodaStore.Application/KodaStore.Application.csproj", "src/KodaStore.Application/"]
# Menyalin file project Domain
COPY ["src/KodaStore.Domain/KodaStore.Domain.csproj", "src/KodaStore.Domain/"]
# Menyalin file project Infrastructure
COPY ["src/KodaStore.Infrastructure/KodaStore.Infrastructure.csproj", "src/KodaStore.Infrastructure/"]

# Install semua Nuget Package yg dibutuhkan
RUN dotnet restore "src/KodaStore.Api/KodaStore.Api.csproj"

# Copy source code backend
COPY src/ ./src/

# Melakukkan Publish
RUN dotnet publish "src/KodaStore.Api/KodaStore.Api.csproj" -c Release -o /app/publish --no-restore

# 2. Runtime App
FROM mcr.microsoft.com/dotnet/aspnet AS runtime

USER root
RUN apt-get update \ 
    && apt-get install -y --no-install-recommends libgssapi-krb5-2 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /app/publish .

# Menenteukan prot yg digunakan ASP.NET CORE
ENV ASPNETCORE_HTTP_PORTS=9099
# akan ada di container
EXPOSE 9099
# Menjalankan aplikasi sebagai non-root user
USER $APP_UID
# Container akan menentukan dan menjalankan
ENTRYPOINT [ "dotnet", "KodaStore.Api.dll" ]