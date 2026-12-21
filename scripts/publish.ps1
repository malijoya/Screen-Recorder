param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

# Close any running ScreenForge instances so publish isn't blocked by locked DLLs.
$processes = Get-Process -Name ScreenForge -ErrorAction SilentlyContinue
if ($processes) {
    Write-Host "Closing $($processes.Count) running ScreenForge process(es) to release build artifacts..."
    $processes | Stop-Process -Force
}

dotnet publish "src/ScreenForge.App/ScreenForge.App.csproj" `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=false `
    -o "publish/$Runtime"

Write-Host "Published ScreenForge to publish/$Runtime"
