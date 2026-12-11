<#
.SYNOPSIS
  Pretends to be the Sprouty ESP32: sends sensor readings to the API like the real device.

.DESCRIPTION
  Use it for demos and testing when the real device is not available.
  Get SensorId and DeviceCode from the plant page ("Device connection") or from GET /api/plants/{id}.
  The backend must be running (Visual Studio, https profile, Ctrl+F5).

.EXAMPLE
  .\tools\device-simulator.ps1 -SensorId 0337983a-... -DeviceCode SPR-853b... -Scenario live

.EXAMPLE
  .\tools\device-simulator.ps1
  (no ids: uses the plant you used last time, saved on this computer only)

.NOTES
  Scenarios (values fit Basil / Mint / Generic; the cactus would call 55 % moisture "too wet"):
    healthy         every reading inside the ideal ranges
    dry-then-water  the soil dries out (NeedsWater + notification), then gets watered (happy update)
    hot             the room heats up until the plant says it is too warm
    live            keeps running like a real device until you press Q: the soil dries a little with every
                    reading, and you change the room with keys: W = water, D = dark on/off, H = hot on/off,
                    R = back to normal, Q = quit. When the soil gets very dry it is watered automatically.
  Light is sent RAW like the real LDR: 0..4095, higher = darker (1638 is about 60 % light).
  Works in Windows PowerShell 5.1 and PowerShell 7.
#>
param(
    [string] $SensorId,
    [string] $DeviceCode,
    [ValidateSet('healthy', 'dry-then-water', 'hot', 'live')] [string] $Scenario = 'live',
    [string] $BaseUrl = 'https://localhost:7092',
    [int] $IntervalSeconds = 5
)

$ErrorActionPreference = 'Stop'

# The local development certificate: PowerShell 5.1 has no -SkipCertificateCheck.
$extra = @{}
if ($PSVersionTable.PSVersion.Major -ge 7) {
    $extra['SkipCertificateCheck'] = $true
} else {
    [System.Net.ServicePointManager]::SecurityProtocol = [System.Net.SecurityProtocolType]::Tls12
    [System.Net.ServicePointManager]::ServerCertificateValidationCallback = { $true }
}

# Remember the last plant on this computer only (never in the repository), so next time no ids are needed.
$savedFile = Join-Path $env:USERPROFILE '.sprouty-simulator.json'
if (-not $SensorId -or -not $DeviceCode) {
    if (Test-Path $savedFile) {
        $saved = Get-Content $savedFile -Raw | ConvertFrom-Json
        if (-not $SensorId) { $SensorId = $saved.SensorId }
        if (-not $DeviceCode) { $DeviceCode = $saved.DeviceCode }
        Write-Host "Using the plant saved last time (sensor $SensorId)." -ForegroundColor DarkGray
    } else {
        Write-Host 'Give -SensorId and -DeviceCode once (copy them from the plant page, "Device connection").' -ForegroundColor Yellow
        exit 1
    }
}

function Send-Reading($reading) {
    $url = "$($BaseUrl.TrimEnd('/'))/api/sensors/$SensorId/readings"
    $body = $reading | ConvertTo-Json -Compress
    try {
        return Invoke-RestMethod -Method Post -Uri $url -Headers @{ 'X-Device-Code' = $DeviceCode } -ContentType 'application/json' -Body $body @extra
    }
    catch {
        $code = $null
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        Write-Host "Request failed (HTTP $code): $($_.Exception.Message)" -ForegroundColor Red
        if ($code -eq 401) { Write-Host 'Check the DeviceCode (copy it from the plant page).' -ForegroundColor Yellow }
        if ($code -eq 404) { Write-Host 'Check the SensorId (copy it from the plant page).' -ForegroundColor Yellow }
        if (-not $code) { Write-Host 'Is the backend running on the https profile (Ctrl+F5)?' -ForegroundColor Yellow }
        return $null
    }
}

if ($Scenario -eq 'live') {
    $moisture = 62.0; $temperature = 23.0; $humidity = 55.0; $dark = $false; $hot = $false
    $lastStatus = ''; $n = 0
    Write-Host "Sprouty live device -> sensor $SensorId, one reading every $IntervalSeconds s" -ForegroundColor Green
    Write-Host 'Keys: W = water   D = dark on/off   H = hot on/off   R = normal   Q = quit' -ForegroundColor Green
    while ($true) {
        $n++
        $temperature = if ($hot) { 33 + (Get-Random -Minimum -5 -Maximum 6) / 10 } else { 23 + (Get-Random -Minimum -5 -Maximum 6) / 10 }
        $humidity = [math]::Max(40, [math]::Min(65, $humidity + (Get-Random -Minimum -10 -Maximum 11) / 10))
        $light = if ($dark) { 3700 } else { 1638 + (Get-Random -Minimum -60 -Maximum 61) }
        $reading = [ordered]@{ moisture = [math]::Round($moisture, 1); temperature = [math]::Round($temperature, 1); humidity = [math]::Round($humidity, 1); light = $light }
        $response = Send-Reading $reading
        if ($response) {
            if ($n -eq 1) { @{ SensorId = $SensorId; DeviceCode = $DeviceCode } | ConvertTo-Json | Set-Content $savedFile }
            $s = $response.status
            $line = '[{0:HH:mm:ss}] moisture {1}%  temp {2}C  humidity {3}%  light {4}%  ->  {5}' -f (Get-Date), $reading.moisture, $reading.temperature, $reading.humidity, $response.reading.lightLevel, $s.status
            if ($s.status -ne $lastStatus) { Write-Host "$line   NEW: $($s.message)" -ForegroundColor Cyan; $lastStatus = $s.status }
            else { Write-Host $line }
        }
        # the soil dries a little with every reading; very dry soil gets watered automatically
        $moisture = $moisture - 2.5
        if ($moisture -lt 12) { $moisture = 65; Write-Host '(auto) Watered the plant.' -ForegroundColor Yellow }
        # wait, reacting to keys
        $until = (Get-Date).AddSeconds($IntervalSeconds)
        while ((Get-Date) -lt $until) {
            $key = $null
            try { if ([Console]::KeyAvailable) { $key = [Console]::ReadKey($true).Key } } catch { }
            switch ($key) {
                'W' { $moisture = 65; Write-Host 'Watered the plant.' -ForegroundColor Yellow }
                'D' { $dark = -not $dark; Write-Host ("Dark: {0}" -f $dark) -ForegroundColor Yellow }
                'H' { $hot = -not $hot; Write-Host ("Hot: {0}" -f $hot) -ForegroundColor Yellow }
                'R' { $moisture = 62; $dark = $false; $hot = $false; Write-Host 'Back to normal.' -ForegroundColor Yellow }
                'Q' { Write-Host 'Stopped.' -ForegroundColor Green; exit 0 }
            }
            Start-Sleep -Milliseconds 200
        }
    }
}

function New-Reading([double] $moisture, [double] $temperature, [double] $humidity, [double] $light) {
    return [ordered]@{ moisture = $moisture; temperature = $temperature; humidity = $humidity; light = $light }
}

switch ($Scenario) {
    'healthy' {
        $steps = @(
            (New-Reading 58 23 55 1638), (New-Reading 57 23.5 54 1600),
            (New-Reading 56 24 55 1700), (New-Reading 55 24 56 1650)
        )
    }
    'dry-then-water' {
        $steps = @(
            (New-Reading 60 23 55 1638), (New-Reading 48 23 55 1638), (New-Reading 38 24 54 1638),
            (New-Reading 25 24 54 1638), (New-Reading 15 24 53 1638),
            # watered
            (New-Reading 62 23 56 1638), (New-Reading 61 23 56 1638)
        )
    }
    'hot' {
        $steps = @(
            (New-Reading 55 24 55 1638), (New-Reading 55 28 52 1638), (New-Reading 55 32 48 1638),
            (New-Reading 55 36 45 1638), (New-Reading 55 26 52 1638)
        )
    }
}

$url = "$($BaseUrl.TrimEnd('/'))/api/sensors/$SensorId/readings"
$headers = @{ 'X-Device-Code' = $DeviceCode }

Write-Host "Sprouty device simulator -> $url ($Scenario, $($steps.Count) readings)" -ForegroundColor Green

$i = 0
foreach ($reading in $steps) {
    $i++
    $body = $reading | ConvertTo-Json -Compress
    try {
        $response = Invoke-RestMethod -Method Post -Uri $url -Headers $headers -ContentType 'application/json' -Body $body @extra
        $s = $response.status
        Write-Host ("[{0}/{1}] moisture {2}%  temp {3}C  humidity {4}%  light {5}%  ->  {6}: {7}" -f `
            $i, $steps.Count, $reading.moisture, $reading.temperature, $reading.humidity,
            $response.reading.lightLevel, $s.status, $s.message)
    }
    catch {
        $code = $null
        if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        Write-Host "[$i/$($steps.Count)] Request failed (HTTP $code): $($_.Exception.Message)" -ForegroundColor Red
        if ($code -eq 401) { Write-Host 'Check the DeviceCode (copy it from the plant page).' -ForegroundColor Yellow }
        if ($code -eq 404) { Write-Host 'Check the SensorId (copy it from the plant page).' -ForegroundColor Yellow }
        if (-not $code) { Write-Host 'Is the backend running on the https profile (Ctrl+F5)?' -ForegroundColor Yellow }
        exit 1
    }

    if ($i -lt $steps.Count) { Start-Sleep -Seconds $IntervalSeconds }
}

Write-Host 'Done. Open the plant page and the notifications page to see the result.' -ForegroundColor Green
