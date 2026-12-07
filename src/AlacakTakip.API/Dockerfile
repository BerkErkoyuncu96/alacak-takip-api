# syntax=docker/dockerfile:1

# ---------- Derleme ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Önce sadece proje dosyaları: kod değişse de paket katmanı önbellekten gelir.
COPY global.json Directory.Build.props ./
COPY src/AlacakTakip.Domain/AlacakTakip.Domain.csproj                 src/AlacakTakip.Domain/
COPY src/AlacakTakip.Application/AlacakTakip.Application.csproj       src/AlacakTakip.Application/
COPY src/AlacakTakip.Infrastructure/AlacakTakip.Infrastructure.csproj src/AlacakTakip.Infrastructure/
COPY src/AlacakTakip.API/AlacakTakip.API.csproj                       src/AlacakTakip.API/
RUN dotnet restore src/AlacakTakip.API/AlacakTakip.API.csproj

COPY src/ src/
RUN dotnet publish src/AlacakTakip.API/AlacakTakip.API.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Çalışma ----------
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app

# Serilog dosya logları için yazılabilir klasör (uygulama root olmayan kullanıcıyla çalışır).
RUN mkdir -p /app/logs && chown $APP_UID /app/logs

COPY --from=build /app/publish .

USER $APP_UID
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "AlacakTakip.API.dll"]