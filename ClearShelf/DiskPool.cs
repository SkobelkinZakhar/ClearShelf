sealed class DiskPool(bool demo)
{
    readonly Dictionary<string,DiskScan> scans=new();
    readonly object sync=new();
    DiskScan active=new(demo);
    DiskScan? worker;
    bool paused;
    public string SystemDrive=>active.SystemDrive;

    public void Start(string drive,bool reset=false){
        lock(sync){
            if(!active.Drives().Contains(drive))return;
            paused=false;
            if(reset && scans.Remove(drive,out var previous))previous.Stop();
            if(!scans.TryGetValue(drive,out var selected)){
                selected=new DiskScan(demo);
                scans.Add(drive,selected);
            }
            active=selected;
            if(!selected.Finished)Schedule(drive,selected);
            else Next();
        }
    }

    void Schedule(string drive,DiskScan scan){
        if(worker!=scan)worker?.Pause();
        worker=scan;
        if(scan.Started)scan.Resume();
        else scan.Start(drive,()=>{
            lock(sync){
                if(worker!=scan)return;
                worker=null;
                Next();
            }
        });
    }

    void Next(){
        if(paused || worker!=null)return;
        foreach(var drive in active.Drives()){
            if(!scans.TryGetValue(drive,out var scan)){
                scan=new DiskScan(demo);
                scans.Add(drive,scan);
            }
            if(scan.Finished)continue;
            Schedule(drive,scan);
            return;
        }
    }

    public void Stop(){
        lock(sync){
            paused=true;
            worker=null;
            foreach(var scan in scans.Values)scan.Stop();
        }
    }
    public void Pause(){lock(sync){paused=true;worker?.Pause();worker=null;}}
    public bool Contains(string path){lock(sync)return scans.Values.Any(scan=>scan.Contains(path));}
    public bool Reveal(string file){lock(sync)return scans.Values.Any(scan=>scan.Reveal(file));}
    public object Report(string[] paths){
        lock(sync)return active.Report(paths,scans.FirstOrDefault(x=>x.Value==worker).Key,paused);
    }
    public void Update(string path,bool created=false){
        lock(sync)if(scans.TryGetValue(Path.GetPathRoot(path)??"",out var scan))scan.Update(path,created);
    }
    public object Progress(){lock(sync)return scans.Values.Select(scan=>scan.Progress()).ToArray();}
    public object Summary(){lock(sync)return scans.Values.Select(scan=>scan.Summary()).ToArray();}
}
