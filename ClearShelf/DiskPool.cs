sealed class DiskPool(bool demo)
{
    readonly Dictionary<string,DiskScan> scans=new();
    readonly object sync=new();
    DiskScan active=new(demo);
    public string SystemDrive=>active.SystemDrive;
    public void Start(string drive,bool reset=false){
        lock(sync){
            if(!active.Drives().Contains(drive))return;
            active.Pause();
            if(reset && scans.Remove(drive,out var previous))previous.Stop();
            if(scans.TryGetValue(drive,out var saved)){
                active=saved;
                active.Resume();
                return;
            }
            active=new DiskScan(demo);
            active.Start(drive);
            scans.Add(drive,active);
        }
    }
    public void Stop(){lock(sync)foreach(var scan in scans.Values)scan.Stop();}
    public void Pause(){lock(sync)active.Pause();}
    public bool Contains(string path){lock(sync)return active.Contains(path);}
    public bool Reveal(string file){lock(sync)return scans.Values.Any(scan=>scan.Reveal(file));}
    public object Report(string[] paths){lock(sync)return active.Report(paths);}
    public object Summary(){lock(sync)return scans.Values.Select(scan=>scan.Summary()).ToArray();}
}
