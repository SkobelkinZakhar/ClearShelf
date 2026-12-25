partial record Package
{
    public string FolderDate()
    {
        if(Date!="" || !Catalog.Local(Folder) || Folder.Length<=3 || Path.GetDirectoryName(Folder.TrimEnd('\\'))==null)return "";
        try{
            if(new DriveInfo(Folder[..3]).DriveType!=DriveType.Fixed)return "";
            var dir=new DirectoryInfo(Folder);
            if(!dir.Exists||dir.Attributes.HasFlag(FileAttributes.ReparsePoint))return "";
            var date=dir.CreationTime.Date;
            return date.Year>=1990&&date<=DateTime.Today?date.ToString("yyyy-MM-dd"):"";
        }catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException){return "";}
    }

    public string Platform()
    {
        if(Kind=="StoreGame")return "Xbox";
        if(IsStore)return "";
        if(SteamId!=""||Kind=="Steam")return "Steam";
        string id=Id.Split('\\').Last();
        if(Match(Name,@"^(Battle\.net|Epic Games Launcher|GOG Galaxy|Steam|VK Play Игровой центр)$"))return "";
        if(Match(Command,@"Blizzard Uninstaller\.exe")||Match(Folder,@"\\Battle\.net\\Games\\"))return "Battle.net";
        if(Match(id,@"^GOG.com Game|^\d+_is1$") && Match(Publisher+" "+Folder+" "+Id,@"GOG\.com|GOG Games|GOG Galaxy"))return "GOG";
        if(Match(Folder,@"\\Epic Games\\(?!Launcher|DirectXRedist)")||Match(Command,@"com.epicgames.launcher://apps/"))return "Epic Games";
        if(Match(Folder,@"\\(GOG Games|GOG Galaxy\\Games)\\"))return "GOG";
        if(Match(Command,@"--uninstall-product=(?!riot_client\b)[\w.-]+")||Match(Folder,@"\\Riot Games\\(?!Riot Client)"))return "Riot Games";
        if(Match(Folder,@"\\Ubisoft Game Launcher\\games\\")||Match(Command,@"uplay://uninstall/"))return "Ubisoft Connect";
        if(Match(Folder,@"\\(Origin Games|EA Games)\\"))return "EA";
        if(Match(Folder,@"\\XboxGames\\"))return "Xbox";
        if(Match(Folder,@"\\(Games|Игры|XboxGames|Ubisoft Game Launcher\\games|Origin Games|EA Games)\\"))return "Другие";
        return "";
    }

    public bool CachedPackage()
    {
        if(!HiddenPackage || !Id.StartsWith("LocalMachine/") || string.IsNullOrWhiteSpace(Publisher) || Match(Name,@"\b(driver|драйвер|update|обновление)\b") || Installer || !Guid.TryParseExact(Id.Split('\\').Last(),"B",out var guid))return false;
        var match=System.Text.RegularExpressions.Regex.Match(Command,@"^""([^""]+\.exe)"" +/uninstall$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        if(!match.Success || !Catalog.Local(match.Groups[1].Value))return false;
        var expected=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Package Cache",guid.ToString("B"));
        return expected.Equals(Path.GetDirectoryName(match.Groups[1].Value),StringComparison.OrdinalIgnoreCase);
    }
    public bool OptionalComponent=>CachedPackage()||(!Protected && Protection=="" &&
        SystemReason().StartsWith("Общая среда") && !Command.Contains(@"\Windows\",StringComparison.OrdinalIgnoreCase)
        && !Folder.Contains(@"\Windows\",StringComparison.OrdinalIgnoreCase));
    public string Category()=>OptionalComponent?"Зависимости":Match(Name,@"driver|драйвер")?"Драйверы":Publisher.StartsWith("Microsoft",StringComparison.OrdinalIgnoreCase)||
        Match(Name,@"\bWindows\b")?"Windows":"Другие";
}
