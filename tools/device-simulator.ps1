<#
.SYNOPSIS
  Pretends to be the Sprouty ESP32: sends sensor readings to the API like the real device.

.DESCRIPTION
  Use it for demos and testing when the real device is not available.
  Get SensorId and DeviceCode from the plant page ("Device connection") or from GET /api/plants/{id}.
  The backend must be running (Visual Studio, https profile, Ctrl+F5).

.EXAMPLE
  .\tools\device-simulator.ps1 -SensorId 0337983a-... -DeviceCode SPR-853b... -Scenario dry-then-water

.NOTES
  Scenarios (values fit Basil / Mint / Generic; the cactus would call 55 % moisture "too wet"):
    healthy         every reading inside the ideal ranges
    dry-then-water  the soil dries out (NeedsWater + notification), then gets watered (happy update)
    hot             the room heats up until the plant says it is too warm
  Light is sent RAW like the real LDR: 0..4095, higher = darker (1638 is about 60 % light).
  Works in Windows PowerShell 5.1 and PowerShell 7.
#>
param(
    [Parameter(Mandatory = $true)] [string] $SensorId,
    [Parameter(Mandatory = $true)] [string] $DeviceCode,
    [ValidateSet('healthy', 'dry-then-water', 'hot')] [string] $Scenario = 'dry-then-water',
    [string] $BaseUrl = 'https://localhost:7092',
    [int] $IntervalSeconds = 3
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
