using Microsoft.Win32;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

static class Cleanup
{
    const string Branch=@"Software\Microsoft\Windows\CurrentVersion\Uninstall";
    public static string Backups=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearShelf","Backups");
    public static bool Eligible(Package item,IComputer pc)
    {
        if(item.HasChildren || item.Installer || item.SystemReason()!="" || item.SteamId!="" ||
           item.Inspect(pc).Group!="leftovers" || item.Plan() is not {} cmd)return false;
        var folder=item.Folder.TrimEnd('\\');
        if(!cmd.FileName.StartsWith(folder+"\\",StringComparison.OrdinalIgnoreCase) || folder.Length<5)return false;
        if(!Catalog.Local(folder)||folder.Contains("..")||folder.IndexOfAny(['*','?','/'])>=0)return false;
        if(pc is Demo)return true;
        var ids=item.Id.Split('\\');
        return ids.Length==2 && ids[0] is "LocalMachine/Registry32" or "LocalMachine/Registry64" or "CurrentUser/Default"
            && ids[1].Length>0 && !ids[1].Any(char.IsControl) && ids[1].IndexOfAny(['"','/',']','['])<0
            && !Guid.TryParse(ids[1],out _);
    }

    public static string Fingerprint(Package p)=>Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(p)));
    public static async Task<string[]> Batch(Package[] items,IComputer pc)
    {
        string[] All(string message)=>items.Select(_=>message).ToArray();
        if(items.Length is <1 or >400 || items.Distinct().Count()!=items.Length || items.Any(p=>!Eligible(p,pc)))
            return All("Список изменился или содержит защищённую запись. Обновите список.");
        if(pc is Demo demo)return items.Select(p=>demo.Items.Remove(p)?"Имитация очистки завершена":"Список изменился").ToArray();
        if(pc is not WindowsComputer)return All("Просмотр");
        var exe=Environment.ProcessPath!;
        if(string.Equals(Path.GetFileName(exe),"Browser.exe",StringComparison.OrdinalIgnoreCase))exe=Path.Combine(AppContext.BaseDirectory,"ClearShelf.exe");
        if(!Path.GetFileName(exe).Equals("ClearShelf.exe",StringComparison.OrdinalIgnoreCase))return All("Запустите ClearShelf.exe");
        try
        {
            var info=new ProcessStartInfo(exe){UseShellExecute=true};
            info.ArgumentList.Add("--clean-batch");
            info.ArgumentList.Add(System.Security.Principal.WindowsIdentity.GetCurrent().User!.Value);
            foreach(var item in items)info.ArgumentList.Add(Fingerprint(item));
            if(items.Any(p=>p.Id.StartsWith("LocalMachine/")))info.Verb="runas";
            using var child=Process.Start(info)??throw new InvalidOperationException();
            await child.WaitForExitAsync();
            if(child.ExitCode==2)return All("Отменено");
            if(child.ExitCode==6)return All("Выбран другой профиль администратора. Очистите пользовательские записи отдельно.");
            if(child.ExitCode==4)return All("Список изменился. Обновите список.");
            var current=pc.Read(out var errors);
            return items.Select(p=>current.Any(x=>x.Id==p.Id)?"Запись осталась. Проверьте права и возможность создать копию.":
                errors>0?"Результат не подтверждён":child.ExitCode==0?"Запись удалена. Копия в "+Backups:"Запись отсутствует после частичной очистки").ToArray();
        }
        catch(System.ComponentModel.Win32Exception e){return All(e.NativeErrorCode==1223?"Отменено":e.Message);}
    }

    public static int Worker(string sid,string[] hashes)
    {
        try
        {
            if(hashes.Length is <1 or >400 || hashes.Distinct().Count()!=hashes.Length)return 4;
            if(System.Security.Principal.WindowsIdentity.GetCurrent().User?.Value!=sid)return 6;
            var pc=new WindowsComputer();
            var map=pc.Read(out _).ToDictionary(Fingerprint);
            if(hashes.Any(h=>!map.TryGetValue(h,out var item)||!Eligible(item,pc)))return 4;
            using var dialog=new Form{Text="ClearShelf · Очистка",ClientSize=new Size(610,420),StartPosition=FormStartPosition.CenterScreen,Font=new Font("Segoe UI",10),Padding=new Padding(16)};
            var cancel=new Button{Text="Отмена",DialogResult=DialogResult.Cancel,AutoSize=true};
            var accept=new Button{Text="Очистить выбранные",DialogResult=DialogResult.OK,AutoSize=true};
            var actions=new FlowLayoutPanel{Dock=DockStyle.Bottom,Height=44,FlowDirection=FlowDirection.RightToLeft};
            actions.Controls.AddRange([cancel,accept]);
            dialog.CancelButton=cancel;
            dialog.Controls.Add(new TextBox{Dock=DockStyle.Fill,ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,
                Text=string.Join("\r\n\r\n",hashes.Select(h=>map[h].Name+" · "+map[h].Scope+"\r\n"+map[h].Id))});
            dialog.Controls.Add(new Label{Dock=DockStyle.Top,Height=96,Text=$"Удалить записи из списка Windows ({hashes.Length})?\r\nФайлы останутся на месте. Копии сохраняются в {Backups}"});
            dialog.Controls.Add(actions);
            dialog.ActiveControl=cancel;
            if(dialog.ShowDialog()!=DialogResult.OK)return 2;
            int result=0;
            foreach(var hash in hashes)
                if(CleanOne(pc,map[hash],hash)!=0)result=5;
            return result;
        }
        catch(Exception){return 5;}
    }

    static int CleanOne(WindowsComputer pc,Package p,string hash)
    {
        try
        {
            Package? Find()=>Catalog.Read(out _,only:p.Id).SingleOrDefault(item=>item==p && Eligible(item,pc));
            if(Find()==null)return 4;
            var ids=p.Id.Split('\\');
            bool machine=ids[0].StartsWith("LocalMachine/");
            var view=ids[0].EndsWith("Registry32")?RegistryView.Registry32:machine?RegistryView.Registry64:RegistryView.Default;
            var flag=view==RegistryView.Registry32?"/reg:32":"/reg:64";
            var path=(machine?"HKLM":"HKCU")+"\\"+Branch+"\\"+ids[1];
            Directory.CreateDirectory(Backups);
            var file=Path.Combine(Backups,$"{DateTime.Now:yyyyMMdd-HHmmss}-{flag[^2..]}-{hash[..10]}-{Guid.NewGuid():N}.reg");
            var export=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"reg.exe")){UseShellExecute=false,CreateNoWindow=true};
            foreach(var arg in new[]{"export",path,file,flag})export.ArgumentList.Add(arg);
            using var backup=Process.Start(export);
            if(backup==null||!backup.WaitForExit(30000)||backup.ExitCode!=0||!File.Exists(file)||new FileInfo(file).Length<80)return 3;
            if(Find()==null)return 4;
            using var root=RegistryKey.OpenBaseKey(machine?RegistryHive.LocalMachine:RegistryHive.CurrentUser,view);
            using var parent=root.OpenSubKey(Branch,true);
            if(parent==null)return 4;
            using(var key=parent.OpenSubKey(ids[1]))
                if(key==null || key.SubKeyCount!=0 || key.GetValue("DisplayName")?.ToString()?.Trim()!=p.Name ||
                   key.GetValue("UninstallString")?.ToString()?.Trim()!=p.Command || !Eligible(p,pc))return 4;
            parent.DeleteSubKey(ids[1],true);
            return 0;
        }
        catch(Exception){return 5;}
    }
}


