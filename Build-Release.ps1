$project = Join-Path $PSScriptRoot "LethalCompanyMinimap.csproj"
$built = Join-Path (Split-Path $PSScriptRoot -Parent) "Build\bin\Release\LethalCompanyMinimap.dll"
$destDir = Join-Path (Split-Path $PSScriptRoot -Parent) "Release"
$dest = Join-Path $destDir "LethalCompanyMinimap.dll"

$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$msbuild = & $vswhere -latest -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\MSBuild.exe" | Select-Object -First 1
if (-not $msbuild) { throw "MSBuild was not found." }

& $msbuild $project /p:Configuration=Release /v:m
if ($LASTEXITCODE -ne 0) { throw "Release build failed." }

New-Item -ItemType Directory -Force -Path $destDir | Out-Null
Copy-Item $built $dest -Force
Write-Host "Wrote $dest"