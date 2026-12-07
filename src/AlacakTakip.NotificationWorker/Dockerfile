# syntax=docker/dockerfile:1

# ---------- Derleme ----------
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY global.json Directory.Build.props ./
COPY src/AlacakTakip.NotificationWorker/AlacakTakip.NotificationWorker.csproj src/AlacakTakip.NotificationWorker/
RUN dotnet restore src/AlacakTakip.NotificationWorker/AlacakTakip.NotificationWorker.csproj

COPY src/AlacakTakip.NotificationWorker/ src/AlacakTakip.NotificationWorker/
RUN dotnet publish src/AlacakTakip.NotificationWorker/AlacakTakip.NotificationWorker.csproj \
    -c Release -o /app/publish --no-restore /p:UseAppHost=false

# ---------- Çalışma ----------
# Worker HTTP sunmaz: ASP.NET'siz, daha küçük runtime imajı yeterli.
FROM mcr.microsoft.com/dotnet/runtime:10.0 AS runtime
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "AlacakTakip.NotificationWorker.dll"]