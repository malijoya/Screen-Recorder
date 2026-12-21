param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64"
)

$ErrorActionPreference = "Stop"

dotnet publish "src/ScreenForge.App/ScreenForge.App.csproj" `
    -c $Configuration `
    -r $Runtime `
    --self-contained true `
    -p:PublishSingleFile=false `
    -o "publish/$Runtime"

Write-Host "Published ScreenForge to publish/$Runtime"
