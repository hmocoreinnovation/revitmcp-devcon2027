<#
.SYNOPSIS
    Builds the Revit MCP Model Health Check Demo (Bridge Add-in + MCP Server)
    and optionally installs the Revit 2026 Add-in manifest.

.EXAMPLE
    .\Build-Demo.ps1
    .\Build-Demo.ps1 -InstallAddin
#>
param(
    [switch]$InstallAddin,
    [string]$RevitYear = "2026"
)

$ErrorActionPreference = "Stop"
$root = if ($PSScriptRoot) { $PSScriptRoot } else { (Get-Location).Path }

$bridgeProj = Join-Path $root "src\RevitMcpBridge\RevitMcpBridge.csproj"
$serverProj = Join-Path $root "src\RevitMcpServer\RevitMcpServer.csproj"
$publishDir = Join-Path $root "dist\RevitMcpServer"

Write-Host "=== 1. Building RevitMcpBridge (Revit $RevitYear Add-in) ===" -ForegroundColor Cyan
$revitProc = Get-Process -Name "Revit" -ErrorAction SilentlyContinue
if ($revitProc) {
    Write-Warning "Autodesk Revit is currently running (PID $($revitProc.Id)). Close Revit before rebuilding if RevitMcpBridge.dll is locked."
}

dotnet build "$bridgeProj" -c Release
if ($LASTEXITCODE -ne 0) { throw "RevitMcpBridge build failed." }

Write-Host "`n=== 2. Publishing RevitMcpServer (MCP Stdio Server) ===" -ForegroundColor Cyan
Get-Process -Name "RevitMcpServer" -ErrorAction SilentlyContinue | Stop-Process -Force -ErrorAction SilentlyContinue
Start-Sleep -Milliseconds 300

dotnet publish "$serverProj" -c Release -o "$publishDir" -r win-x64 --self-contained false
if ($LASTEXITCODE -ne 0) { throw "RevitMcpServer publish failed." }

$bridgeDll = Join-Path $root "src\RevitMcpBridge\bin\Release\net8.0-windows\RevitMcpBridge.dll"
$serverExe = Join-Path $publishDir "RevitMcpServer.exe"

Write-Host "`n=== 3. Build Outputs ===" -ForegroundColor Green
Write-Host "  Revit Bridge DLL : $bridgeDll"
Write-Host "  MCP Server EXE   : $serverExe"

if ($InstallAddin) {
    $addinsDir = Join-Path $env:APPDATA "Autodesk\Revit\Addins\$RevitYear"
    New-Item -ItemType Directory -Force -Path $addinsDir | Out-Null

    $manifestTemplate = Get-Content (Join-Path $root "manifests\RevitMcpBridge.addin") -Raw
    $manifestContent = $manifestTemplate.Replace("{{BRIDGE_DLL_PATH}}", $bridgeDll)

    $destAddin = Join-Path $addinsDir "RevitMcpBridge.HealthDemo.addin"
    Set-Content -Path $destAddin -Value $manifestContent -Encoding UTF8
    Write-Host "`nInstalled Revit Add-in manifest to:" -ForegroundColor Green
    Write-Host "  $destAddin"
}
else {
    Write-Host "`nTip: Run '.\Build-Demo.ps1 -InstallAddin' to automatically register the Revit $RevitYear .addin manifest." -ForegroundColor Yellow
}

$escapedExe = $serverExe.Replace('\', '\\')
Write-Host "`n=== MCP Client Configuration Snippet ===" -ForegroundColor Cyan
Write-Host @"
{
  "mcpServers": {
    "revit-health-demo": {
      "command": "$escapedExe",
      "args": []
    }
  }
}
"@
