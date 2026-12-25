using Microsoft.VisualBasic.FileIO;
using System.Diagnostics;

record DiskRequest(string Action,string[] Paths,string? Name);
static class DiskActions
{
    internal static bool Reviewable(string path){
        try{return Allowed(path);}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException){return false;}
    }
    static bool Allowed(string path)
    {
        if(path.Split('\\').Any(part=>part.Equals("$Recycle.Bin",StringComparison.OrdinalIgnoreCase) ||
            part.Equals("Recycler",StringComparison.OrdinalIgnoreCase)))return false;
        if(!Catalog.Local(path) || Path.GetFullPath(path)!=path || path.Length<=3)return false;
        string[] blocked=[Environment.SystemDirectory,Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),AppContext.BaseDirectory.TrimEnd('\\')];
        if(blocked.Any(b=>b.Length>0 && (path+"\\").StartsWith(b+"\\",StringComparison.OrdinalIgnoreCase)))return false;
        for(string? current=path;current?.Length>3;current=Path.GetDirectoryName(current)){
            if((File.GetAttributes(current)&(FileAttributes.ReparsePoint|FileAttributes.System))!=0)return false;
        }
        return true;
    }

    public static string Run(DiskPool pool,DiskRequest request)
    {
        int count=0;
        try{
            var paths=request.Paths.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
            if(paths.Length>400)return "За один раз можно выбрать до 400 объектов.";
            if(paths.Length==0 || paths.Any(path=>!pool.Contains(path)))return "Обновите анализ диска.";
            var first=paths[0];
            if(request.Action=="open" && Directory.Exists(first)){
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),$"\"{first}\""){UseShellExecute=false});
                return "Папка открыта";
            }
            if(request.Action=="show"){
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"..","explorer.exe"),$"/select,\"{first}\""){UseShellExecute=false});
                return "Открыто в Проводнике";
            }
            if(paths.Any(p=>!Allowed(p)))return "Выбор содержит защищённый путь.";
            if(request.Action=="mkdir"){
                var name=request.Name?.Trim();
                if(!Directory.Exists(first)||string.IsNullOrEmpty(name)||name.EndsWith('.')||
                    name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return "Проверьте имя папки.";
                var target=Path.Combine(first,name);
                if(Path.Exists(target))return "Имя уже занято.";
                Directory.CreateDirectory(target);
                pool.Update(target,true);
                return "Папка создана";
            }
            if(request.Action!="trash")return "Неизвестная операция";
            var profile=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if(paths.Any(p=>p.Length<=3 || (profile+"\\").StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase) ||
                (AppContext.BaseDirectory).StartsWith(p+"\\",StringComparison.OrdinalIgnoreCase)))return "Защищённая папка";
            foreach(var path in paths.OrderBy(p=>p.Length)){
                if(!Path.Exists(path))continue;
                if(!Allowed(path)||!pool.Contains(path))break;
                if(Directory.Exists(path))FileSystem.DeleteDirectory(path,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
                else FileSystem.DeleteFile(path,UIOption.OnlyErrorDialogs,RecycleOption.SendToRecycleBin,UICancelOption.ThrowException);
                pool.Update(path);
                count++;
            }
            return "В корзине · "+count;
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or OperationCanceledException or System.ComponentModel.Win32Exception){
            return "Операция прервана. Обработано · "+count;
        }
    }
}

