# Builds the React frontend, publishes the .NET API, bundles the SPA into wwwroot,
# and produces deploy/app.zip ready to deploy to Azure App Service.
# Usage:  ./deploy/publish.ps1

param(
    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$web = Join-Path $root 'web'
$apiProject = Join-Path $root 'src\IncidentIntelligence.Api\IncidentIntelligence.Api.csproj'
$publishDir = Join-Path $PSScriptRoot 'publish'
$zipPath = Join-Path $PSScriptRoot 'app.zip'

Write-Host 'Building React frontend...' -ForegroundColor Cyan
Push-Location $web
try {
    if (Test-Path (Join-Path $web 'package-lock.json')) { npm ci } else { npm install }
    if ($LASTEXITCODE -ne 0) { throw 'npm install/ci failed.' }
    npm run build
    if ($LASTEXITCODE -ne 0) { throw 'npm run build failed.' }
} finally {
    Pop-Location
}

Write-Host 'Publishing .NET API...' -ForegroundColor Cyan
if (Test-Path $publishDir) { Remove-Item -Recurse -Force $publishDir }
dotnet publish $apiProject -c $Configuration -o $publishDir
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed.' }

Write-Host 'Bundling SPA into wwwroot...' -ForegroundColor Cyan
$wwwroot = Join-Path $publishDir 'wwwroot'
New-Item -ItemType Directory -Force -Path $wwwroot | Out-Null
Copy-Item -Path (Join-Path $web 'dist\*') -Destination $wwwroot -Recurse -Force

Write-Host 'Creating deployment zip...' -ForegroundColor Cyan
if (Test-Path $zipPath) { Remove-Item -Force $zipPath }
# Use tar (bsdtar) instead of Compress-Archive: Compress-Archive writes Windows-style
# backslash entry paths, which Linux App Service (Kudu zipdeploy) extracts incorrectly.
Push-Location $publishDir
try {
    tar.exe -a -c -f $zipPath *
    if ($LASTEXITCODE -ne 0) { throw 'Failed to create the deployment zip.' }
} finally {
    Pop-Location
}

Write-Host "Done. Deployment package: $zipPath" -ForegroundColor Green
