param([Parameter(Mandatory=$true)][string]$Source)
$ErrorActionPreference='Stop'
$root=Join-Path $env:LOCALAPPDATA 'ClearShelf\Samples-01'
$parent='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall'
if(Test-Path -LiteralPath $root){throw 'Samples already exist'}
foreach($i in 1..20){if(Test-Path -LiteralPath (Join-Path $parent ('ClearShelf.Sample.{0:00}' -f $i))){throw 'Entry exists'}}
New-Item -ItemType Directory -Path $root | Out-Null
$helper=Join-Path $root 'UninstallSamples.exe'
Copy-Item -LiteralPath $Source -Destination $helper
foreach($i in 1..20){
 $id=$i.ToString('00')
 $dir=(New-Item -ItemType Directory -Path (Join-Path $root $id)).FullName
 $app=Join-Path $dir "Sample$id.exe"
 Copy-Item -LiteralPath $helper -Destination $app
 $key=Join-Path $parent "ClearShelf.Sample.$id"
 New-Item -Path $key | Out-Null
 $values=@{DisplayName="000 ClearShelf Test $id";DisplayVersion="1.0.$i";Publisher="ClearShelf Test";InstallLocation=$dir;DisplayIcon=$app;InstallDate=(Get-Date -Format yyyyMMdd);UninstallString=('"'+$helper+'" '+$id)}
 foreach($name in $values.Keys){New-ItemProperty -LiteralPath $key -Name $name -Value $values[$name] -PropertyType String | Out-Null}
}
Get-ItemProperty "$parent\ClearShelf.Sample.*" | Where-Object {Test-Path -LiteralPath $_.DisplayIcon} | Measure-Object | Select-Object Count
