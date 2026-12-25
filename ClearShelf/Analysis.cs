using System.Diagnostics;
using System.Text.RegularExpressions;

record Assessment(string Group, string Explanation, string Issue, string Route)
{
    public bool Available => Issue.Length==0;
}

partial record Package
{
    static bool Match(string value,string pattern) =>
        Regex.IsMatch(value,pattern,RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    public string SteamId => Regex.Match(Id.Split('\\').Last(),@"^Steam App ([1-9][0-9]{0,9})$",RegexOptions.IgnoreCase).Groups[1].Value;

    public string SystemReason()
    {
        if(Protection!="")return Protection;
        if(Protected) return "Служебная запись, обновление или запрет удаления в реестре Windows";
        if(Match(Name,@"^(?:Security Update for |Update for |Hotfix for |Обновление (?:для|безопасности)|KB\d{6,}|Windows (?:SDK|Software Development Kit|Driver Package|App Runtime|Runtime)|Пакет драйверов Windows)"))
            return "Пакет Windows, обновление или комплект системных библиотек";
        if(Match(Name,@"^(?:Microsoft\s+)?(?:Visual C\+\+.*(?:Redistributable|Runtime|распространяемый)|\.NET(?: Core| Desktop| Windows Desktop| Framework)?(?:\s+[\d.]+)?(?:\s+|-)(?:Runtime|Host|Targeting|AppHost|SDK|Framework|Shared)|ASP\.NET Core|Windows Desktop Runtime|Edge WebView2 Runtime|WebView2 Runtime|DirectX\b|XNA Framework)"))
            return "Общая среда выполнения. От неё могут зависеть другие программы";
        if(Match(Name,@"\b(?:driver(?:s| package)?|драйвер(?:ы|ов)?|chipset software)\b"))
            return "Возможный драйвер оборудования";
        string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if(windows.Length>0 && (Folder.StartsWith(windows+"\\",StringComparison.OrdinalIgnoreCase) ||
            Command.TrimStart('"').StartsWith(windows+"\\",StringComparison.OrdinalIgnoreCase)
            && !Command.Contains("msiexec.exe",StringComparison.OrdinalIgnoreCase)))
            return "Файлы находятся в системной папке Windows";
        return "";
    }

    public Assessment Inspect(IComputer pc)
    {
        if(IsStore)return new(Kind=="StoreGame"?"games":"apps","Удаление пакета для текущего пользователя. Данные приложения могут быть потеряны.","","Пакет Microsoft Store");
        var reason=SystemReason();
        if(OptionalComponent && Plan(true) is {} optional)return new("system",CachedPackage()?"Скрытая зависимость. Издатель не предусматривает отдельное удаление. Основная программа может перестать работать.":reason,pc.Problem(optional),"Общий компонент");
        if(reason!="") return new("system",reason,"Защищено от удаления","Системный компонент");
        var cmd=Plan(reviewRegistered:true);
        var group=Platform()!="" ? "games":"apps";
        if(cmd==null && !Installer && Catalog.Local(Folder) && pc.Absent(Folder))
        {
            var match=Regex.Match(Command,@"^""([^""]+\.exe)""(?: |$)",RegexOptions.IgnoreCase);
            if(match.Success && match.Groups[1].Value.StartsWith(Folder.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)
                && pc.Absent(match.Groups[1].Value))
                return new("leftovers","Папка и указанный исполняемый файл отсутствуют.","Неизвестный формат. Только проверка записи.","Возможный остаток");
        }
        if(cmd==null && pc is WindowsComputer){
            var target=Regex.Match(Command,@"^""?([a-z]:\\[^""]+?\.exe)""?(?: +|$)",RegexOptions.IgnoreCase);
            if(target.Success && Catalog.Local(target.Groups[1].Value) && pc.Absent(target.Groups[1].Value))
                return new(group,"","Файл удаления отсутствует. Восстановите установщик или надстройку и повторите проверку.","Файл не найден");
        }
        if(cmd==null) return new(group,"",string.IsNullOrWhiteSpace(Command)
            ? "Издатель не указал способ удаления. Проверьте программу в параметрах Windows или в её лаунчере."
            : "Формат команды не распознан. ClearShelf не запускает её автоматически. Попробуйте удалить приложение через параметры Windows.","Только просмотр");
        var issue=pc.Problem(cmd);
        if(RequiresReview && issue=="")return new(group,"Проверьте команду издателя перед запуском. Может открыться мастер обслуживания.","","Через мастер издателя");
        if(issue.Length>0 && pc.Absent(cmd.FileName) && Catalog.Local(Folder)
            && Folder.Length>3 && pc.Absent(Folder))
            return new("leftovers","В реестре есть запись, но папка установки и файл удаления отсутствуют. Возможен перенос программы.",
                issue,"Вероятный остаток");
        var route=SteamId!=""?"Steam":cmd.FileName.EndsWith("msiexec.exe",StringComparison.OrdinalIgnoreCase)?"Windows Installer":"Деинсталлятор";
        if(issue.Length>0 && pc.Absent(cmd.FileName))issue+=". Установщик мог переместиться. Восстановите программу через официальный установщик или проверьте параметры Windows.";
        return new(group,"",issue,route);
    }

    internal static bool DefinitelyAbsent(string path)
    {
        if(!Catalog.Local(path))return false;
        try
        {
            var drive=new DriveInfo(path[..3]);
            if(drive.DriveType!=DriveType.Fixed || !drive.IsReady)return false;
            _=File.GetAttributes(path);
        }
        catch(FileNotFoundException){return true;}
        catch(DirectoryNotFoundException){return true;}
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or System.Security.SecurityException or NotSupportedException){return false;}
        return false;
    }

    public static string CheckFile(string file)
    {
        if(!Catalog.Local(file))return "Некорректный или сетевой путь";
        try
        {
            var drive=new DriveInfo(file[..3]);
            if(drive.DriveType is DriveType.NoRootDirectory or DriveType.Unknown) return "Диск не найден: "+drive.Name;
            if(drive.DriveType!=DriveType.Fixed) return "Запуск разрешён только с фиксированного диска: "+drive.Name;
            if(!drive.IsReady)return "Диск недоступен: "+drive.Name;
            var attributes=File.GetAttributes(file);
            return attributes.HasFlag(FileAttributes.Directory)?"Указана папка вместо файла":"";
        }
        catch(FileNotFoundException){return "Не найден файл деинсталлятора";}
        catch(DirectoryNotFoundException){return "Папка деинсталлятора не найдена";}
        catch(UnauthorizedAccessException){return "Windows запретила доступ к файлу";}
        catch(Exception e) when(e is IOException or ArgumentException or NotSupportedException or System.Security.SecurityException)
        {return "Не удалось проверить файл: "+e.Message;}
    }
}




