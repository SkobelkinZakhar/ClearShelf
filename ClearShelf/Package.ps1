$ErrorActionPreference="Stop"
$release=(Invoke-RestMethod https://dotnetcli.blob.core.windows.net/dotnet/release-metadata/8.0/releases.json).releases[0]
$defines=@()
foreach($kind in "Desktop","Asp"){
    $name=if($kind -eq "Desktop"){"windowsdesktop"}else{"aspnetcore-runtime"}
    $asset=$release.$name.files | Where-Object { $_.rid -eq "win-x64" -and $_.url -like "*.exe" -and $_.url -notlike "*hosting*" } | Select-Object -First 1
    if(!$asset -or ([uri]$asset.url).Host -ne "builds.dotnet.microsoft.com"){throw "Unexpected .NET URL"}
    $out=Join-Path $env:RUNNER_TEMP "$kind.exe"
    Invoke-WebRequest $asset.url -OutFile $out
    if((Get-FileHash $out -Algorithm SHA512).Hash -ne $asset.hash){throw "Invalid .NET download"}
    $defines+="/D${kind}Url=$($asset.url)"
    $defines+="/D${kind}Hash=$((Get-FileHash $out).Hash)"
}
& "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" @defines Setup.iss
if($LASTEXITCODE){throw "Installer build failed"}
