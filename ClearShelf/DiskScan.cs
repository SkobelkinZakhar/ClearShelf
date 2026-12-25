sealed class DiskScan(bool demo)
{
    sealed class Branch(string path,Branch? parent)
    {
        public readonly string PathName=path;
        public readonly Branch? Parent=parent;
        public long Bytes,Files;
        public readonly List<Branch> Children=[];
        public readonly List<FileRow> Direct=[];
    }
    record FileRow(string Name,long Size,DateTime Modified);
    readonly PriorityQueue<FileRow,long> oldFiles=new();
    public bool Contains(string path){
        lock(sync){
            if(path.Length<=3)return false;
            if(tree.ContainsKey(path))return true;
            return tree.TryGetValue(Path.GetDirectoryName(path)??"",out var parent)
                && parent.Direct.Any(f=>f.Name==Path.GetFileName(path));
        }
    }
    public bool Reveal(string file){
        lock(sync){
            if(demo || !oldFiles.UnorderedItems.Any(x=>x.Element.Name==file) || !File.Exists(file))return false;
            var explorer=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(explorer,$"/select,\"{file}\""){UseShellExecute=false});
            return true;
        }
    }
    readonly object sync=new();
    readonly Dictionary<string,Branch> tree=new(StringComparer.OrdinalIgnoreCase);
    CancellationTokenSource? cancel;
    string root="";
    string state="";
    int skipped;
    long capacity,free;
    public string SystemDrive=>demo?@"C:\":Path.GetPathRoot(Environment.SystemDirectory)!;
    public string[] Drives()=>demo?[@"C:\",@"D:\"]:DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed && d.IsReady).Select(d=>d.Name).ToArray();

    public void Stop(){
        lock(sync){
            cancel?.Cancel();
            if(state=="Сканирование")state="Остановлено";
        }
    }

    public bool Started {get{lock(sync)return root!="";}}
    public bool Finished {get{lock(sync)return state is "Готово" or "Ошибка чтения диска";}}
    public void Start(string drive,Action complete){
        if(!Drives().Contains(drive))return;
        lock(sync){
            Stop();
            cancel=new();
            var token=cancel.Token;
            root=drive;
            tree.Clear();
            oldFiles.Clear();
            skipped=0;
            state="Сканирование";
            var start=new Branch(root,null);
            tree.Add(root,start);
            if(demo){
                capacity=512L<<30;
                free=180L<<30;
                foreach(var name in drive==SystemDrive?new[]{"Games","Users","Windows"}:new[]{"Media","Projects"}){
                    var child=new Branch(Path.Combine(root,name),start){Bytes=(100L-start.Children.Count*25L)<<30,Files=1250};
                    child.Direct.Add(new("Demo.dat",child.Bytes,DateTime.UtcNow));
                    tree.Add(child.PathName,child);
                    start.Children.Add(child);
                    start.Bytes+=child.Bytes;
                    start.Files+=child.Files;
                }
                oldFiles.Enqueue(new(Path.Combine(root,"Example.zip"),800L<<20,DateTime.UtcNow.AddDays(-200)),800L<<20);
                state="Готово";
                Task.Run(complete);
                return;
            }
            capacity=free=0;
            Task.Run(()=>{try{Scan(start,token);}finally{if(!token.IsCancellationRequested)complete();}});
        }
    }

    void Scan(Branch start,CancellationToken token){
        try{
            var drive=new DriveInfo(start.PathName);
            var total=drive.TotalSize;
            var available=drive.AvailableFreeSpace;
            lock(sync){
                if(token.IsCancellationRequested)return;
                capacity=total;
                free=available;
            }
            var cutoff=DateTime.UtcNow.AddDays(-180);
            var stack=new Stack<Branch>();
            stack.Push(start);
            while(stack.TryPop(out var folder)){
                running.Wait(token);
                try{
                    var directory=new DirectoryInfo(folder.PathName);
                    if(directory.Attributes.HasFlag(FileAttributes.ReparsePoint))continue;
                    foreach(var entry in directory.EnumerateFileSystemInfos()){
                        running.Wait(token);
                        if(entry.Attributes.HasFlag(FileAttributes.ReparsePoint)){
                            lock(sync)if(!token.IsCancellationRequested)skipped++;
                            continue;
                        }
                        lock(sync){
                            if(token.IsCancellationRequested)return;
                            if(entry is DirectoryInfo){
                                var child=new Branch(entry.FullName,folder);
                                if(tree.TryAdd(entry.FullName,child)){
                                    folder.Children.Add(child);
                                    stack.Push(child);
                                }
                            }else if(entry is FileInfo f){
                                for(Branch? p=folder;p!=null;p=p.Parent){
                                    p.Bytes+=f.Length;
                                    p.Files++;
                                }
                                if(f.Length>=500L*1024*1024 && f.LastWriteTimeUtc<cutoff &&
                                    (f.Attributes & (FileAttributes.Hidden|FileAttributes.System))==0){
                                    oldFiles.Enqueue(new(f.FullName,f.Length,f.LastWriteTimeUtc),f.Length);
                                    if(oldFiles.Count>100)oldFiles.Dequeue();
                                }
                                folder.Direct.Add(new(f.Name,f.Length,f.LastWriteTimeUtc));
                            }
                        }
                    }
                }catch(Exception e) when(e is IOException or UnauthorizedAccessException){
                    lock(sync)if(!token.IsCancellationRequested)skipped++;
                }
                if(stack.Count%64==0)Thread.Yield();
            }
            lock(sync)if(!token.IsCancellationRequested)state="Готово";
        }catch(OperationCanceledException){}
        catch(Exception){lock(sync)if(!token.IsCancellationRequested)state="Ошибка чтения диска";}
    }


    readonly ManualResetEventSlim running=new(true);
    public void Pause(){
        lock(sync)if(state=="Сканирование"){
            running.Reset();
            state="Пауза";
        }
    }
    public void Resume(){
        lock(sync)if(state=="Пауза"){
            state="Сканирование";
            running.Set();
        }
    }
    public object Summary(){
        lock(sync)return new{root,state,skipped,scanned=tree[root].Files,size=tree[root].Bytes,
            old=oldFiles.UnorderedItems.Select(x=>x.Element).OrderByDescending(x=>x.Size).ToArray()};
    }
    public object Report(string[] paths,string? scanning,bool paused){
        lock(sync){
            var nodes=paths.Prepend(root).Distinct().Where(tree.ContainsKey).Select(path=>{
                var node=tree[path];
                return new{path,size=node.Bytes,node.Files,
                    folders=node.Children.OrderByDescending(c=>c.Bytes).Select(c=>new{path=c.PathName,size=c.Bytes,c.Files}).ToArray(),
                    direct=node.Direct.Sum(f=>f.Size),count=node.Direct.Count,
                    filesHere=paths.Contains(path+"|files")?node.Direct.OrderByDescending(f=>f.Size).ToArray():[]};
            }).ToArray();
            return new{scanning,paused,drives=Drives(),root,state,capacity,free,skipped,scanned=tree[root].Files,nodes};
        }
    }
}
