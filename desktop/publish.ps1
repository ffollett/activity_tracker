param(
    [string]$Output = "$PSScriptRoot\dist\ActivityTracker"
)

$ErrorActionPreference = "Stop"
$project = Join-Path $PSScriptRoot "ActivityTracker.App\ActivityTracker.App.csproj"

dotnet publish $project `
    -c Release `
    -p:PublishProfile=Win64SelfContained `
    -o $Output

Write-Host "Hand this folder to coworkers (no .NET install): $Output"
Write-Host "They double-click ActivityTracker.exe"
