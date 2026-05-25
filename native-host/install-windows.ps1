param(
  [Parameter(Mandatory = $true)]
  [string]$ExtensionId
)

$ErrorActionPreference = "Stop"

$hostName = "com.example.open_current_tab_in_chrome_profile"
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$templatePath = Join-Path $scriptDir "$hostName.json"
$sourcePath = Join-Path $scriptDir "NativeHost.cs"
$hostPath = Join-Path $scriptDir "$hostName.exe"
$manifestPath = Join-Path $scriptDir "$hostName.installed.json"

if (-not (Test-Path -LiteralPath $sourcePath)) {
  throw "Native host source was not found: $sourcePath"
}

$compilerPath = Join-Path $env:WINDIR "Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path -LiteralPath $compilerPath)) {
  $compilerPath = Join-Path $env:WINDIR "Microsoft.NET\Framework\v4.0.30319\csc.exe"
}
if (-not (Test-Path -LiteralPath $compilerPath)) {
  throw "C# compiler was not found. Expected csc.exe under the .NET Framework directory."
}

$needsBuild = -not (Test-Path -LiteralPath $hostPath)
if (-not $needsBuild) {
  $needsBuild = (Get-Item -LiteralPath $sourcePath).LastWriteTimeUtc -gt (Get-Item -LiteralPath $hostPath).LastWriteTimeUtc
}

if ($needsBuild) {
  & $compilerPath /nologo /target:exe /out:$hostPath /reference:System.Web.Extensions.dll $sourcePath
  if ($LASTEXITCODE -ne 0) {
    throw "Failed to build Native Messaging Host executable."
  }
}

$manifest = Get-Content -LiteralPath $templatePath -Raw
$manifest = $manifest.Replace("__HOST_EXE_PATH__", ($hostPath.Replace("\", "\\")))
$manifest = $manifest.Replace("__EXTENSION_ID__", $ExtensionId)
[System.IO.File]::WriteAllText($manifestPath, $manifest, [System.Text.UTF8Encoding]::new($false))

$registryPath = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$hostName"
New-Item -Path $registryPath -Force | Out-Null
Set-Item -Path $registryPath -Value $manifestPath

Write-Host "Registered Native Messaging Host:"
Write-Host $registryPath
Write-Host $manifestPath
