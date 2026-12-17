# Deploys deploy/app.zip to a Linux Azure App Service using a publish profile
# (the *.PublishSettings file you download from the Azure portal -> "Get publish profile").
#
# Linux App Service does NOT support MSDeploy / Web Deploy, so this uses Kudu Zip Deploy
# with the credentials from the profile (same endpoint Visual Studio uses for Linux).
#
# Usage:
#   ./deploy/publish.ps1
#   ./deploy/deploy-publishprofile.ps1 -PublishProfile "C:\path\gpv2-incidents.PublishSettings"

param(
    [Parameter(Mandatory = $true)][string]$PublishProfile,
    [string]$ZipPath = (Join-Path $PSScriptRoot 'app.zip')
)

$ErrorActionPreference = 'Stop'
if (-not (Test-Path -LiteralPath $PublishProfile)) { throw "Publish profile not found: $PublishProfile" }
if (-not (Test-Path -LiteralPath $ZipPath)) { throw "Missing $ZipPath. Run ./deploy/publish.ps1 first." }

[xml]$xml = Get-Content -Raw -LiteralPath $PublishProfile
$profiles = @($xml.publishData.publishProfile)
$profile = $profiles | Where-Object { $_.publishMethod -in @('ZipDeploy', 'MSDeploy') } | Select-Object -First 1
if (-not $profile) { $profile = $profiles | Select-Object -First 1 }
if (-not $profile) { throw 'No publish profile entry found in the file.' }

$user = [string]$profile.userName
$pass = [string]$profile.userPWD
$scmHost = ([string]$profile.publishUrl -split ':')[0]
$endpoint = "https://$scmHost/api/zipdeploy?isAsync=true"
Write-Host "Deploying to $scmHost ..." -ForegroundColor Cyan

$headersFile = Join-Path $env:TEMP ("zipdeploy-" + [Guid]::NewGuid().ToString('N') + ".headers")
curl.exe -sS -X POST --user "$user`:$pass" -H "Content-Type: application/zip" --data-binary "@$ZipPath" -D $headersFile "$endpoint"
if ($LASTEXITCODE -ne 0) { throw "Upload failed (curl exit $LASTEXITCODE)." }

$locationMatch = Get-Content -LiteralPath $headersFile | Select-String -Pattern '^location:\s*(.+)$' | Select-Object -First 1
Remove-Item -LiteralPath $headersFile -ErrorAction SilentlyContinue
if (-not $locationMatch) {
    Write-Host 'No status URL returned; the deployment may have completed synchronously.' -ForegroundColor Yellow
    return
}

$statusUrl = $locationMatch.Matches[0].Groups[1].Value.Trim()
Write-Host 'Waiting for deployment to finish...' -ForegroundColor Cyan
for ($i = 0; $i -lt 80; $i++) {
    Start-Sleep -Seconds 3
    $code = curl.exe -s -o NUL -w "%{http_code}" --user "$user`:$pass" "$statusUrl"
    if ($code -eq '200') { Write-Host 'Deployment complete.' -ForegroundColor Green; return }
    if ($code -eq '202') { continue }
    throw "Deployment polling failed with status $code."
}
throw 'Deployment did not finish in time.'
