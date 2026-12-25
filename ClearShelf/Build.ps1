[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    if (!(Test-Path -LiteralPath 'node_modules/.bin/esbuild.cmd')) {
        throw 'Для сборки нужны локальные зависимости npm. Установите их командой npm ci.'
    }
    & npm.cmd run build
    if ($LASTEXITCODE -ne 0) { throw 'Сборка интерфейса завершилась с ошибкой.' }

    $vswhere = Join-Path ([Environment]::GetEnvironmentVariable('ProgramFiles(x86)')) 'Microsoft Visual Studio/Installer/vswhere.exe'
    $msbuild = if (Test-Path -LiteralPath $vswhere) {
        & $vswhere -latest -version "[17.0,18.0)" -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild/Current/Bin/MSBuild.exe' |
            Select-Object -First 1
    }
    if ($msbuild) {
        & $msbuild ClearShelf.csproj /restore /p:Configuration=Release /p:NuGetAudit=false /v:q
    } else {
        & dotnet build ClearShelf.csproj -c Release -p:NuGetAudit=false
    }
    if ($LASTEXITCODE -ne 0) { throw 'Сборка приложения завершилась с ошибкой.' }
    Get-Item -LiteralPath 'bin/Release/net8.0-windows10.0.18362.0/ClearShelf.exe' |
        Select-Object -ExpandProperty FullName
} finally {
    Pop-Location
}
