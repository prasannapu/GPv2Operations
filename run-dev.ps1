# Starts the Incident Intelligence Copilot API and web app together.
# Usage:  ./run-dev.ps1

$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot

Write-Host 'Starting Incident Intelligence API on http://localhost:5080 ...' -ForegroundColor Cyan
Start-Process -FilePath 'dotnet' -ArgumentList 'run', '--project', 'src/IncidentIntelligence.Api' -WorkingDirectory $root

Write-Host 'Starting web app on http://localhost:5199 ...' -ForegroundColor Cyan
Start-Process -FilePath 'npm.cmd' -ArgumentList 'run', 'dev' -WorkingDirectory (Join-Path $root 'web')

Write-Host ''
Write-Host 'Both services are starting in separate windows.' -ForegroundColor Green
Write-Host '  API:  http://localhost:5080/swagger'
Write-Host '  Web:  http://localhost:5199'
