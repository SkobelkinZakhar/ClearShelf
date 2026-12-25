using System.Diagnostics;
using System.Text;
using System.Text.Json;

static class StorePackages
{
    sealed record Row(string Name,string FullName,string Publisher,string Version,string Folder,bool Game);
    public static async Task<List<Package>> Read(CancellationToken cancellation)
    {
        const string script="""
            $ErrorActionPreference='Stop'
            [Console]::OutputEncoding=[Text.Encoding]::UTF8
            $names=@{}
            Get-StartApps | ForEach-Object {
                $family=($_.AppID -split '!',2)
                if($family.Length -eq 2 -and !$names.ContainsKey($family[0])){$names[$family[0]]=$_.Name}
            }
            $rows=@(Get-AppxPackage -PackageTypeFilter Main | Where-Object {!$_.IsFramework -and !$_.IsResourcePackage} | ForEach-Object {
                $label=$names[$_.PackageFamilyName]
                if(!$label){$label=$_.Name}
                $game=$_.InstallLocation -match '\\XboxGames\\' -or
                    ($_.InstallLocation -and [IO.File]::Exists((Join-Path $_.InstallLocation 'MicrosoftGame.config')))
                [pscustomobject]@{Name=$label;FullName=$_.PackageFullName;Publisher=$_.Publisher;Version=[string]$_.Version;Folder=$_.InstallLocation;Game=[bool]$game}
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
                row.Game?"StoreGame":"Store")).ToList();
        }catch(OperationCanceledException){
            try{if(!process.HasExited)process.Kill();}catch(InvalidOperationException){}
            throw;
        }
    }
}
