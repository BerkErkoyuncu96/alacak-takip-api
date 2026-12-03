<#
  Faz 4.2 — imzalı webhook test senaryosu.
  API çalışırken proje kökünden çalıştır:
    powershell -ExecutionPolicy Bypass -File tools\Send-TestWebhooks.ps1
#>
$ErrorActionPreference = "Stop"
$api = "https://localhost:7180"

# Gizli anahtarı user-secrets'tan oku (kopyala-yapıştır gerekmesin)
$secretLine = dotnet user-secrets list --project src/AlacakTakip.API | Where-Object { $_ -like "Webhooks:PaymentProvider:Secret*" }
if (-not $secretLine) { throw "Webhooks:PaymentProvider:Secret user-secrets'ta bulunamadı." }
$secret = ($secretLine -split " = ", 2)[1].Trim()

function New-Signature([string]$SigningSecret, [long]$Timestamp, [string]$Body) {
    $hmac = New-Object System.Security.Cryptography.HMACSHA256 (,[Text.Encoding]::UTF8.GetBytes($SigningSecret))
    $hash = $hmac.ComputeHash([Text.Encoding]::UTF8.GetBytes("$Timestamp.$Body"))
    return "sha256=" + (($hash | ForEach-Object { $_.ToString("x2") }) -join "")
}

function New-PaymentEvent([string]$CustomerId, [string]$Type = "payment.succeeded", [decimal]$Amount = 250) {
    $eventId = "evt_" + [guid]::NewGuid().ToString("N").Substring(0, 20)
    return @{
        eventId    = $eventId
        type       = $Type
        occurredAt = [DateTimeOffset]::UtcNow.ToString("o")
        data       = @{ customerId = $CustomerId; amount = $Amount; currency = "TRY"; reference = "DEMO" }
    } | ConvertTo-Json -Compress
}

# Body imzalanır; SendBody gönderilir (ikisi farklıysa gövde yolda değiştirilmiş demektir)
function Send-Webhook {
    param(
        [string]$Body,
        [long]$Timestamp = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds(),
        [string]$SigningSecret = $secret,
        [string]$SendBody = $Body
    )
    $headers = @{ "X-Signature" = (New-Signature $SigningSecret $Timestamp $Body); "X-Timestamp" = "$Timestamp" }
    try {
        $response = Invoke-WebRequest -Method Post -Uri "$api/api/webhooks/payments" -Headers $headers `
            -ContentType "application/json" -Body ([Text.Encoding]::UTF8.GetBytes($SendBody)) -UseBasicParsing
        return "{0} {1}" -f [int]$response.StatusCode, $response.Content
    }
    catch {
        return "{0} {1}" -f [int]$_.Exception.Response.StatusCode, $_.ErrorDetails.Message
    }
}

# Bir cari seç
$login = Invoke-RestMethod -Method Post -Uri "$api/api/auth/login" -ContentType "application/json" -Body '{"username":"maker","password":"Maker123!"}'
$customerId = (Invoke-RestMethod -Uri "$api/api/customers" -Headers @{ Authorization = "Bearer $($login.accessToken)" }).items[0].id
Write-Host "Cari: $customerId`n" -ForegroundColor Cyan

$body = New-PaymentEvent -CustomerId $customerId

Write-Host "1) Geçerli imza -> 200 Processed" -ForegroundColor Yellow
Send-Webhook -Body $body

Write-Host "`n2) Aynı olay tekrar (sağlayıcı yeniden denedi) -> 200 Duplicate" -ForegroundColor Yellow
Send-Webhook -Body $body

Write-Host "`n3) Gövde yolda değiştirilmiş (tutar 999999) -> 401 InvalidSignature" -ForegroundColor Yellow
$fresh = New-PaymentEvent -CustomerId $customerId
Send-Webhook -Body $fresh -SendBody ($fresh -replace '"amount":250', '"amount":999999')

Write-Host "`n4) Yanlış anahtarla imzalanmış -> 401 InvalidSignature" -ForegroundColor Yellow
Send-Webhook -Body (New-PaymentEvent -CustomerId $customerId) -SigningSecret "sahte-anahtar"

Write-Host "`n5) 10 dakika önceki zaman damgası (replay) -> 401 Expired" -ForegroundColor Yellow
Send-Webhook -Body (New-PaymentEvent -CustomerId $customerId) -Timestamp ([DateTimeOffset]::UtcNow.AddMinutes(-10).ToUnixTimeSeconds())

Write-Host "`n6) Bilinmeyen cari -> 200 Failed (sağlayıcı boşuna yeniden denemesin)" -ForegroundColor Yellow
Send-Webhook -Body (New-PaymentEvent -CustomerId ([guid]::NewGuid().ToString()))

Write-Host "`n7) Desteklenmeyen olay türü -> 200 Ignored" -ForegroundColor Yellow
Send-Webhook -Body (New-PaymentEvent -CustomerId $customerId -Type "payment.refunded")

Write-Host "`n8) Aynı olay 10 kez EŞZAMANLI -> 1 Processed, 9 Duplicate" -ForegroundColor Yellow
$raceBody = New-PaymentEvent -CustomerId $customerId -Amount 10
$raceTimestamp = [DateTimeOffset]::UtcNow.ToUnixTimeSeconds()
$raceSignature = New-Signature $secret $raceTimestamp $raceBody

Add-Type -AssemblyName System.Net.Http
$client = New-Object System.Net.Http.HttpClient
$tasks = 1..10 | ForEach-Object {
    $request = New-Object System.Net.Http.HttpRequestMessage([System.Net.Http.HttpMethod]::Post, "$api/api/webhooks/payments")
    $request.Headers.Add("X-Signature", $raceSignature)
    $request.Headers.Add("X-Timestamp", "$raceTimestamp")
    $request.Content = New-Object System.Net.Http.StringContent($raceBody, [Text.Encoding]::UTF8, "application/json")
    $client.SendAsync($request)
}
[System.Threading.Tasks.Task]::WaitAll([System.Threading.Tasks.Task[]]$tasks)
$tasks |
    ForEach-Object { ($_.Result.Content.ReadAsStringAsync().Result | ConvertFrom-Json).status } |
    Group-Object | Select-Object @{ n = "Sonuc"; e = { $_.Name } }, Count | Format-Table -AutoSize
Write-Host "Yarış olayı: $(($raceBody | ConvertFrom-Json).eventId)"