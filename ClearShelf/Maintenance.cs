using System.Diagnostics;
using System.Net.NetworkInformation;

static class Maintenance
{
    static readonly Dictionary<string,string> Links=new(){
        ["startup"]="ms-settings:startupapps",["security"]="windowsdefender:",
        ["network"]="ms-settings:network-status",["update"]="ms-settings:windowsupdate",
        ["store"]="ms-windows-store://downloadsandupdates",["disk"]="ms-settings:storagesense",
        ["privacy"]="ms-settings:privacy",["apps"]="ms-settings:appsfeatures"
    };
    public static async Task<string> Updates(){
        string exe=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"Microsoft\WindowsApps\winget.exe");
        try{
            using var tool=Process.Start(new ProcessStartInfo(exe,"list --upgrade-available --source winget --disable-interactivity"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=System.Text.Encoding.UTF8
            });
            if(tool==null)return "WinGet недоступен.";
            var output=tool.StandardOutput.ReadToEndAsync();
            var errors=tool.StandardError.ReadToEndAsync();
            using var timeout=new CancellationTokenSource(TimeSpan.FromSeconds(60));
            try{await tool.WaitForExitAsync(timeout.Token);}
            catch(OperationCanceledException){if(!tool.HasExited)tool.Kill();return "Проверка заняла больше минуты. Повторите позже.";}
            var lines=(await output).Split('\n').Where(s=>s.Trim().Length>1&&!s.Contains('█')&&!s.Contains('▒'));
            string text=string.Join("\n",lines).Trim();
            if(tool.ExitCode!=0 && text=="")return "Проверка не завершена. "+await errors;
            return text==""?"WinGet не вернул данные":text;
        }catch(Exception e) when(e is IOException or InvalidOperationException or System.ComponentModel.Win32Exception){return "WinGet недоступен. Проверьте обновления в Microsoft Store.";}
    }

    public static bool Open(string key){
        if(!Links.TryGetValue(key,out var link))return false;
        try{Process.Start(new ProcessStartInfo(link){UseShellExecute=true});return true;}
        catch(System.ComponentModel.Win32Exception){return false;}
    }
    public static Dictionary<string,string> Status(bool demo){
        if(demo)return new(){["network"]="Wi-Fi · 300 Мбит/с",["hardware"]="8 потоков · 16 ГБ",["disk"]="C: · 96 ГБ свободно",["security"]="Брандмауэр включён"};
        Dictionary<string,string> data=new();
        try{
            data["network"]=string.Join(", ",NetworkInterface.GetAllNetworkInterfaces()
                .Where(n=>n.NetworkInterfaceType!=NetworkInterfaceType.Loopback && n.OperationalStatus==OperationalStatus.Up)
                .Select(n=>n.Name+" · "+n.Speed/1000000+" Мбит/с"));
        }catch(NetworkInformationException){}
        try{
            var pc=new Microsoft.VisualBasic.Devices.ComputerInfo();
            data["hardware"]=$"{Environment.ProcessorCount} логич. процессоров · ОЗУ {pc.AvailablePhysicalMemory/1073741824d:F1} из {pc.TotalPhysicalMemory/1073741824d:F1} ГБ свободно";
        }catch(Exception){}
        try{
            dynamic policy=Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2")!)!;
            int profiles=policy.CurrentProfileTypes;
            var active=new[]{1,2,4}.Where(p=>(profiles&p)!=0).ToArray();
            if(active.Length>0)data["security"]=active.All(p=>(bool)policy.FirewallEnabled[p])?"Брандмауэр включён для активных профилей":"Брандмауэр выключен для части профилей";
        }catch(Exception){}
        foreach(var drive in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed && d.IsReady))
            try{data["disk"]=data.GetValueOrDefault("disk")+$"{drive.Name} {drive.AvailableFreeSpace/1073741824d:F1} ГБ свободно · ";}catch(IOException){}
        try{
            dynamic wmi=System.Runtime.InteropServices.Marshal.BindToMoniker("winmgmts:root\\cimv2");
            foreach(dynamic disk in wmi.ExecQuery("SELECT Model,Status FROM Win32_DiskDrive"))
                data["health"]=data.GetValueOrDefault("health")+(string)disk.Model+" · "+(string)disk.Status+"  ";
        }catch(Exception){}
        return data;
    }
}
