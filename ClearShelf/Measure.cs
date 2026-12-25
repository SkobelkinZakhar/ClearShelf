static class Measure
{
    public static bool SafeFolder(string path)
    {
        path=path.TrimEnd('\\');
        if(!Catalog.Local(path)||path.Split('\\').Length<3 || path.Contains("..") || path.Contains('*')||path.Contains('?'))return false;
        string[] blocked=[Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)];
        if(blocked.Any(b=>b.Equals(path,StringComparison.OrdinalIgnoreCase)))return false;
        var profile=blocked[1];
        if(profile.Length>0 && path.StartsWith(profile+"\\",StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith(blocked[2]+"\\",StringComparison.OrdinalIgnoreCase)
            && !path.StartsWith(blocked[3]+"\\",StringComparison.OrdinalIgnoreCase))return false;
        return !path.StartsWith(blocked[0]+"\\",StringComparison.OrdinalIgnoreCase);
    }

    public static long? Folder(string path,CancellationToken cancel)
    {
        try
        {
            if(!SafeFolder(path)||new DriveInfo(path[..3]).DriveType!=DriveType.Fixed)return null;
            var root=new DirectoryInfo(path);
            for(var p=root;p!=null;p=p.Parent)
                if(!p.Exists||p.Attributes.HasFlag(FileAttributes.ReparsePoint))return null;
            var pending=new Stack<DirectoryInfo>();
            pending.Push(root);
            long size=0;
            while(pending.TryPop(out var dir))
            {
                cancel.ThrowIfCancellationRequested();
                foreach(var f in dir.EnumerateFileSystemInfos())
                {
                    cancel.ThrowIfCancellationRequested();
                    if(f.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
                    if(f is DirectoryInfo sub)pending.Push(sub);
                    else if(f is FileInfo file)size+=file.Length;
                }
            }
            return size;
        }
        catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or System.Security.SecurityException){return null;}
    }
}
