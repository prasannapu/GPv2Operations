# Creates (if needed) and deploys the app to a Linux Azure App Service in an EXISTING
# resource group. Requires the Azure CLI (az) and deploy/app.zip from publish.ps1.
# Usage:  ./deploy/deploy-azure.ps1 -ResourceGroup Direct -AppName gpv2-incidents `
#             -AdminUsername admin -AdminPassword '<long-random-password>'

param(
    [Parameter(Mandatory = $true)][string]$ResourceGroup,
    [Parameter(Mandatory = $true)][string]$AppName,
    [Parameter(Mandatory = $true)][string]$AdminUsername,
    [Parameter(Mandatory = $true)][string]$AdminPassword,
    [string]$Location = 'eastus',
    [string]$PlanName = "$AppName-plan",
    [string]$Sku = 'B1'
)

$ErrorActionPreference = 'Stop'
$zipPath = Join-Path $PSScriptRoot 'app.zip'
if (-not (Test-Path $zipPath)) { throw "Missing $zipPath. Run ./deploy/publish.ps1 first." }
if ($AdminPassword.Length -lt 12) { throw 'AdminPassword must be at least 12 characters.' }

Write-Host 'Checking Azure sign-in...' -ForegroundColor Cyan
az account show *> $null
if ($LASTEXITCODE -ne 0) { az login }
if ($LASTEXITCODE -ne 0) { throw 'Azure sign-in failed.' }

Write-Host "Ensuring App Service plan '$PlanName' ($Sku, Linux)..." -ForegroundColor Cyan
az appservice plan create --name $PlanName --resource-group $ResourceGroup --location $Location --is-linux --sku $Sku --only-show-errors

Write-Host "Ensuring web app '$AppName' (.NET 10)..." -ForegroundColor Cyan
az webapp create --name $AppName --resource-group $ResourceGroup --plan $PlanName --runtime "DOTNETCORE:10.0" --only-show-errors

Write-Host 'Configuring application settings...' -ForegroundColor Cyan
az webapp config appsettings set --name $AppName --resource-group $ResourceGroup --settings `
    "Authentication__Username=$AdminUsername" `
    "Authentication__Password=$AdminPassword" `
    "ASPNETCORE_ENVIRONMENT=Production" `
    "ConnectionStrings__Default=Data Source=/tmp/gpv2-incidents.db" `
    "WEBSITES_ENABLE_APP_SERVICE_STORAGE=false" `
    "SCM_DO_BUILD_DURING_DEPLOYMENT=false" --only-show-errors | Out-Null

Write-Host 'Setting startup command...' -ForegroundColor Cyan
az webapp config set --name $AppName --resource-group $ResourceGroup --startup-file "dotnet IncidentIntelligence.Api.dll" --only-show-errors | Out-Null

Write-Host 'Enforcing HTTPS only...' -ForegroundColor Cyan
az webapp update --name $AppName --resource-group $ResourceGroup --https-only true --only-show-errors | Out-Null

Write-Host 'Deploying package...' -ForegroundColor Cyan
az webapp deploy --name $AppName --resource-group $ResourceGroup --src-path $zipPath --type zip --only-show-errors

Write-Host "Deployed. Open https://$AppName.azurewebsites.net" -ForegroundColor Green
