using System.Diagnostics;
using System.Text;
using System.Text.Json;

static class StorePackages
{
    sealed record Row(string Name,string FullName,string Publisher,string Version,string Folder,bool Game,string AppId);
    public static async Task<string> Remove(Package item)
    {
        try{
            if(!item.IsStore || !(await Read(CancellationToken.None)).Contains(item))
                return "Пакет изменился. Обновите список.";
            const string script="""
                $ErrorActionPreference='Stop'
                $id=$env:CLEARSHELF_PACKAGE
                $p=@(Get-AppxPackage -PackageTypeFilter Main | Where-Object PackageFullName -eq $id)
                if($p.Count -ne 1 -or $p[0].NonRemovable -or $p[0].IsFramework -or $p[0].SignatureKind -ne 'Store'){exit 2}
                Remove-AppxPackage -Package $p[0].PackageFullName -ErrorAction Stop
                if(Get-AppxPackage | Where-Object PackageFullName -eq $id){exit 3}
                """;
            var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){
                UseShellExecute=false,CreateNoWindow=true
            };
            start.Environment["CLEARSHELF_PACKAGE"]=item.Id["AppX/".Length..];
            foreach(var arg in new[]{"-NoProfile","-NonInteractive","-EncodedCommand",Convert.ToBase64String(Encoding.Unicode.GetBytes(script))})
                start.ArgumentList.Add(arg);
            using var process=Process.Start(start)??throw new IOException();
            await process.WaitForExitAsync();
            return process.ExitCode==0?"Пакет удалён для текущего пользователя":"Windows не подтвердила удаление. Закройте приложение и обновите список.";
        }catch(Exception e) when(e is IOException or OperationCanceledException or System.ComponentModel.Win32Exception or JsonException){
            return "Не удалось проверить пакет. Обновите список.";
        }
    }

    public static async Task<List<Package>> Read(CancellationToken cancellation)
    {
        const string script="""
            $ErrorActionPreference='Stop'
            [Console]::OutputEncoding=[Text.Encoding]::UTF8
            $names=@{}
            Get-StartApps | ForEach-Object {
                $family=($_.AppID -split '!',2)
                if($family.Length -eq 2 -and !$names.ContainsKey($family[0])){$names[$family[0]]=$_}
            }
            $rows=@(Get-AppxPackage -PackageTypeFilter Main | Where-Object {!$_.IsFramework -and !$_.IsResourcePackage} | ForEach-Object {
                $label=$names[$_.PackageFamilyName]
                $inbox='^(Microsoft\.(549981C3F5F10|MSPaint|Microsoft3DViewer|MixedReality\.Portal|MicrosoftStickyNotes|WindowsCalculator|WindowsCamera|WindowsMaps|WindowsAlarms|WindowsSoundRecorder|WindowsStore|Windows\.Photos|WindowsNotepad|WindowsTerminal|ScreenSketch|Paint|MicrosoftPaint|People|BingWeather|BingNews|GetHelp|Getstarted|YourPhone|ZuneMusic|ZuneVideo|StorePurchaseApp|Xbox.*|GamingServices|GamingApp|MicrosoftSolitaireCollection|WindowsFeedbackHub|WindowsCommunicationsApps|3DBuilder|Office\.OneNote|MicrosoftOfficeHub|OutlookForWindows|Todos|PowerAutomateDesktop|WindowsScan|WindowsAppRuntime.*|SecHealthUI)|MicrosoftWindows\..*|MicrosoftTeams|Clipchamp\.Clipchamp)$'
                if(!$label -or $_.NonRemovable -or $_.IsDevelopmentMode -or $_.SignatureKind -ne 'Store' -or
                   $_.Name -match $inbox -or $_.InstallLocation -like "$env:windir\*"){return}
                $game=$_.InstallLocation -match '\\XboxGames\\' -or
                    ($_.InstallLocation -and [IO.File]::Exists((Join-Path $_.InstallLocation 'MicrosoftGame.config')))
                [pscustomobject]@{Name=$label.Name;AppId=$label.AppID;FullName=$_.PackageFullName;Publisher=$_.Publisher;Version=[string]$_.Version;Folder=$_.InstallLocation;Game=[bool]$game}
            })
            ConvertTo-Json -InputObject $rows -Compress
            """;
        var powershell=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var info=new ProcessStartInfo(powershell){
            CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,
            StandardOutputEncoding=Encoding.UTF8
        };
        foreach(var arg in new[]{"-NoProfile","-NonInteractive","-EncodedCommand",Convert.ToBase64String(Encoding.Unicode.GetBytes(script))})
            info.ArgumentList.Add(arg);
        using var process=Process.Start(info) ?? throw new IOException("AppX");
        using var deadline=CancellationTokenSource.CreateLinkedTokenSource(cancellation);
        deadline.CancelAfter(TimeSpan.FromSeconds(15));
        try{
            var output=process.StandardOutput.ReadToEndAsync(deadline.Token);
            var errors=process.StandardError.ReadToEndAsync(deadline.Token);
            await process.WaitForExitAsync(deadline.Token);
            await errors;
            if(process.ExitCode!=0)throw new IOException("AppX");
            return (JsonSerializer.Deserialize<Row[]>(await output)??[]).Select(row=>new Package(
                "AppX/"+row.FullName,row.Name,row.Publisher,row.Version,"Пользователь",0,"",row.Folder??"","",false,
                row.Game?"StoreGame":"Store",row.AppId??"")).ToList();
        }catch(OperationCanceledException){
            try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}
            throw;
        }
    }
}
