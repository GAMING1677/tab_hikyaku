$ErrorActionPreference = "Stop"

$hostName = "com.example.open_current_tab_in_chrome_profile"
$registryPath = "HKCU:\Software\Google\Chrome\NativeMessagingHosts\$hostName"

if (Test-Path -LiteralPath $registryPath) {
  Remove-Item -LiteralPath $registryPath -Recurse -Force
  Write-Host "Removed Native Messaging Host registration: $registryPath"
} else {
  Write-Host "Native Messaging Host was not registered: $registryPath"
}
