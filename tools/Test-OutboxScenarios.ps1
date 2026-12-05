<#
  Faz 5.2 — Outbox + RabbitMQ uçtan uca kontrol
    Senaryo 4: Bildirim servisi kapalıyken mesaj kuyrukta bekler, servis açılınca işlenir.
    Senaryo 5: İmzalı webhook'lar → sadece "Processed" olanlar için bildirim oluşur.
  Ön koşul: docker compose up -d çalışıyor ve API açık (Ctrl+F5). Worker açık ya da kapalı olabilir.
  Proje kökünden:
    powershell -ExecutionPolicy Bypass -File tools\Test-OutboxScenarios.ps1
#>
$ErrorActionPreference = "Stop"
Set-Location (Split-Path $PSScriptRoot -Parent)

$api = "https://localhost:7180"
$queueName = "notification.payment-completed"
$workerProcess = "AlacakTakip.NotificationWorker"

# Parolalar .env'den okunur (koda yazılmaz)
$envVars = @{}
Get-Content .env | Where-Object { $_ -match '^\s*([^#=]+)=(.*)$' } | ForEach-Object { $envVars[$Matches[1].Trim()] = $Matches[2].Trim() }
$saPassword = $envVars["MSSQL_SA_PASSWORD"]
$rabbitAuth = @{
    Authorization = "Basic " + [Convert]::ToBase64String(
        [Text.Encoding]::ASCII.GetBytes("$($envVars["RABBITMQ_USER"]):$($envVars["RABBITMQ_PASSWORD"])"))
}

$script:failures = 0
function Check([bool]$Condition, [string]$Message) {
    if ($Condition) { Write-Host "  [OK]   $Message" -ForegroundColor Green }
    else { Write-Host "  [HATA] $Message" -ForegroundColor Red; $script:failures++ }
}

function Invoke-Sql([string]$Query) {
    $out = docker exec alacaktakip-mssql /opt/mssql-tools18/bin/sqlcmd -S localhost -U sa -P $saPassword -C -I -d AlacakTakip -h -1 -W -Q "SET NOCOUNT ON; $Query"
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd hatası: $out" }
    return (($out | Where-Object { "$_".Trim() -ne "" }) | Select-Object -First 1).Trim()
}

function Get-NotificationCount { [int](Invoke-Sql "SELECT COUNT(*) FROM notification.Notifications") }
function Get-PendingOutboxCount { [int](Invoke-Sql "SELECT COUNT(*) FROM OutboxMessages WHERE ProcessedAt IS NULL") }

# Yönetim API'si istatistikleri ~5 sn gecikmeyle günceller
function Get-QueueReady {
    $queues = Invoke-RestMethod -Uri "http://localhost:15672/api/queues?columns=name,messages_ready" -Headers $rabbitAuth
    $queue = $queues | Where-Object { $_.name -eq $queueName }
    if (-not $queue) { throw "Kuyruk bulunamadı: $queueName (worker en az bir kez çalışmış olmalı)" }
    if ($null -eq $queue.messages_ready) { return 0 }
    return [int]$queue.messages_ready
}

function Wait-Until([scriptblock]$Condition, [int]$TimeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (& $Condition) { return $true }
        Start-Sleep -Seconds 1
    }
    return $false
}

$login = Invoke-RestMethod -Method Post -Uri "$api/api/auth/login" -ContentType "application/json" -Body '{"username":"maker","password":"Maker123!"}'
$auth = @{ Authorization = "Bearer $($login.accessToken)" }
$customerId = (Invoke-RestMethod -Uri "$api/api/customers" -Headers $auth).items[0].id

# ---------------------------------------------------------------------------------------------
Write-Host "`n=== Senaryo 4: Worker kapalıyken mesaj kuyrukta bekler ===" -ForegroundColor Cyan

Get-Process -Name $workerProcess -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Seconds 3
Check (-not (Get-Process -Name $workerProcess -ErrorAction SilentlyContinue)) "Bildirim servisi kapatıldı"

$notificationsBefore = Get-NotificationCount
$readyBefore = Get-QueueReady

$payment = Invoke-RestMethod -Method Post -Uri "$api/api/payments" `
    -Headers ($auth + @{ "Idempotency-Key" = "outbox-test-$([guid]::NewGuid().ToString('N'))" }) `
    -ContentType "application/json" `
    -Body (@{ customerId = $customerId; amount = 100; currency = "TRY" } | ConvertTo-Json)
Check ($payment.status -eq "Completed") "Tahsilat kesinleşti (Tahsilat: $($payment.id))"

Check (Wait-Until { (Get-PendingOutboxCount) -eq 0 } 15) "API mesajı outbox'tan RabbitMQ'ya yayınladı"
Check (Wait-Until { (Get-QueueReady) -ge $readyBefore + 1 } 30) "Mesaj kuyrukta bekliyor (Ready: $(Get-QueueReady))"
Check ((Get-NotificationCount) -eq $notificationsBefore) "Worker kapalıyken bildirim oluşmadı"

Write-Host "  Bildirim servisi başlatılıyor (yeni pencere açılacak)..." -ForegroundColor DarkGray
Start-Process -FilePath "dotnet" -ArgumentList "run --project src/AlacakTakip.NotificationWorker" | Out-Null

Check (Wait-Until { (Get-NotificationCount) -eq $notificationsBefore + 1 } 90) "Worker açılınca bekleyen mesajı işledi (+1 bildirim)"
Check (Wait-Until { (Get-QueueReady) -eq 0 } 30) "Kuyruk boşaldı (Ready: $(Get-QueueReady))"

# ---------------------------------------------------------------------------------------------
Write-Host "`n=== Senaryo 5: Webhook → bildirim ===" -ForegroundColor Cyan

$notificationsBefore = Get-NotificationCount
& "$PSScriptRoot\Send-TestWebhooks.ps1"

# Script'te iki olay Processed olur: 1) geçerli imza, 8) 10 eşzamanlı istekten biri. Diğerleri Duplicate/401/Failed/Ignored.
Check (Wait-Until { (Get-NotificationCount) -eq $notificationsBefore + 2 } 30) "2 Processed webhook → 2 bildirim"
Start-Sleep -Seconds 5
Check ((Get-NotificationCount) -eq $notificationsBefore + 2) "Duplicate/Failed/Ignored olaylar için bildirim oluşmadı (toplam +$((Get-NotificationCount) - $notificationsBefore))"

# ---------------------------------------------------------------------------------------------
Write-Host "`n=== Genel tutarlılık ===" -ForegroundColor Cyan
Check ((Get-PendingOutboxCount) -eq 0) "Outbox'ta yayınlanmamış mesaj yok"
Check ([int](Invoke-Sql "SELECT COUNT(*) - COUNT(DISTINCT MessageId) FROM notification.Notifications") -eq 0) "Hiçbir mesaj için ikinci bildirim yok (inbox)"

Write-Host ""
if ($script:failures -eq 0) {
    Write-Host "TÜM KONTROLLER GEÇTİ. Commit atabilirsin." -ForegroundColor Green
} else {
    Write-Host "$($script:failures) kontrol başarısız. Çıktıyı gönder." -ForegroundColor Red
    exit 1
}
