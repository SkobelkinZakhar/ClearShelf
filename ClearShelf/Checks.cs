static class Checks
{
    public static int Run()
    {
        const string exe=@"C:\Test Folder\ClearShelf.exe";
        if(Integration.Matches(null,exe) || Integration.Matches("",exe) ||
           !Integration.Matches($"\"{exe}\" --site",exe) ||
           !Integration.Matches($"\"{exe.ToUpperInvariant()}\" --manage",exe) ||
           Integration.Matches($"\"{exe}\" --site extra",exe) ||
           Integration.Matches("\"other.exe\" --site",exe))return 106;
        if(!Integration.ShouldRegister(null,null,exe,null,false) ||
           Integration.ShouldRegister(false,null,exe,null,false) ||
           Integration.ShouldRegister(null,null,exe,null,true) ||
           Integration.ShouldRegister(true,"\"other.exe\" --site",exe,null,false) ||
           !Integration.ShouldRegister(true,"\"old.exe\" --site",exe,"old.exe",false) ||
           Integration.ShouldRegister(true,$"\"{exe}\" --site",exe,null,false))return 107;
        if(Artwork.StorePath("Test.App_abc123!Main")!=@"shell:AppsFolder\Test.App_abc123!Main" ||
           Artwork.StorePath(@"Test_abc!..\file")!=null || Artwork.StorePath("")!=null)return 108;
        const string project="https://github.com/SkobelkinZakhar/ClearShelf";
        if(!Host.IsProjectLink(project) || !Host.IsProjectLink(project+"/releases/tag/v0.32.0") ||
           Host.IsProjectLink(project+"/releases/tag/v0.32.0?unexpected=1") ||
           Host.IsProjectLink(project+"/releases/tag/v0x32x0") || !Host.IsProjectLink(project+"/issues/new?template=bug.md") ||
           !Host.IsProjectLink(project+"/issues/new?template=idea.md") || Host.IsProjectLink(project+"/other") ||
           Host.IsProjectLink(project+"/issues/new?template=bug.md&body=data"))return 109;
        var off=new Choices(false,false,false);
        var on=new Choices(true,true,true);
        var changes=new List<bool>();
        Integration.Apply(off,off with {Tray=true},false,changes.Add,changes.Add);
        Integration.Apply(off,on,false,changes.Add,changes.Add);
        Integration.Apply(on,on,true,changes.Add,changes.Add);
        Integration.Apply(on,off,false,changes.Add,changes.Add);
        if(!changes.SequenceEqual(new[]{true,true,true,true,false,false}))return 105;
        if(!Task.Run(SiteBridge.Test).GetAwaiter().GetResult())return 103;
        _=new UninstallTools.Factory.RegistryFactory(Array.Empty<Guid>());
        var disk=new DiskScan(true);
        disk.Start(disk.SystemDrive,()=>{});
        disk.Update(@"C:\Games\Empty",true);
        if(!disk.Contains(@"C:\Games\Empty"))return 94;
        disk.Update(@"C:\Games",false);
        if(disk.Contains(@"C:\Games\Empty")||!disk.Contains(@"C:\Users"))return 95;
        var summary=System.Text.Json.JsonSerializer.SerializeToElement(disk.Progress());
        if(summary.GetProperty("size").GetInt64()!=(125L<<30))return 96;
        var pc = new Demo();
        var app = pc.Items[0];
        var orphan=app with {Name="Balatro", Id="Balatro_is1", Folder=@"C:\Games\Balatro\", Command=@"""C:\Games\Balatro\unins000.exe"""};
        pc.Missing=orphan.Plan()!.FileName;
        pc.MissingFolder=orphan.Folder;
        if(orphan.Inspect(pc) is not {Group:"leftovers",Available:false})return 51;
        if((orphan with {Folder=@"D:\Other"}).Inspect(pc) is not {Group:"apps",Available:false})return 52;
        if(Workflow.Execute(pc,orphan,_=>throw new Exception()).Result.Contains("диск"))return 53;
        var comet=app with {Name="Comet",Folder=@"C:\Example\Application",Command=@"""C:\Example\Application\123\Installer\setup.exe"" --uninstall"};
        pc.Missing=comet.Plan()!.FileName;
        pc.MissingFolder=comet.Folder;
        if(comet.Inspect(pc).Group!="leftovers")return 54;
        pc.MissingFolder=pc.Missing="";
        if(!comet.Inspect(pc).Available)return 55;
        var game=app with {Id="Steam App 123",Kind="Steam",Command=@"""D:\Steam\steam.exe"" steam://uninstall/123"};
        if(game.Inspect(pc) is not {Group:"games", Available:true})return 56;
        if((game with {Id="Steam App 234"}).Plan()!=null)return 57;
        foreach(var name in new[]{"Microsoft Visual C++ 2015-2022 Redistributable (x64)","Microsoft Windows Desktop Runtime - 8.0.4","Intel Graphics Driver"})
                    {
            var component=app with {Name=name};
            if(component.Inspect(pc).Group!="system" || component.Plan()!=null)return 58;
            if(component.Plan(true)!=null != component.OptionalComponent)return 72;
        }
        var backups=new BackupList(true);
        var ids=backups.Read().Select(x=>x.Key).ToArray();
        if(backups.Recycle(ids,_=>false)!=0||backups.Recycle(["wrong"],_=>true)!=0||
            backups.Recycle([ids[0]],_=>true)!=1||backups.Read().Count!=1)return 73;
        if(!BackupList.Valid("20260101-120000-32-AAAAAAAAAA-0123456789abcdef0123456789abcdef.reg")||BackupList.Valid("test.reg"))return 74;
        if((app with {Name="Hearthstone",Command=@"C:\Demo\Blizzard Uninstaller.exe"}).Platform()!="Battle.net"||
           (app with {Folder=@"D:\Epic Games\Example"}).Platform()!="Epic Games"||
           (app with {Folder=@"D:\GOG Games\Example"}).Platform()!="GOG")return 75;
        var cache=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"Package Cache",Demo.Product,"bundle.exe");
        var dependency=app with {Protected=true,HiddenPackage=true,Id=@"LocalMachine/Registry32\"+Demo.Product,Command="\""+cache+"\"  /uninstall"};
        if(dependency.Plan()!=null||dependency.Plan(true)==null||(dependency with{Id="wrong"}).Plan(true)!=null)return 83;
        foreach(var fixture in new[]{(@"D:\Riot Games\Example","Riot Games"),(@"D:\Ubisoft Game Launcher\games\Example","Ubisoft Connect"),(@"D:\EA Games\Example","EA"),(@"D:\XboxGames\Example","Xbox")})
            if((app with {Folder=fixture.Item1}).Platform()!=fixture.Item2)return 84;
        var temps=new BackupList(true,true);
        if(temps.Recycle(["bogus"],_=>true)!=0||temps.Recycle(["tmp"],_=>false)!=0||temps.Recycle(["tmp"],_=>true)!=1)return 85;
        if((app with{Command=@"C:\Demo\UninstallExamples.exe 03"}).Plan()==null ||
           (app with{Command=@"C:\Demo\setup.exe scenario=install"}).Plan()!=null)return 86;
        var helper=app with{Folder=@"C:\Apps\Example",Command=@"""C:\Apps\Example\uninstall\helper.exe"""};
        if(helper.Plan()==null||(helper with{Folder=@"C:\Other"}).Plan()!=null)return 87;
        var relative=app with{Command=@"""C:\Profile\Roaming\..\Local\Uninstall Example.exe"" /currentuser"};
        if(relative.Plan()?.FileName!=@"C:\Profile\Local\Uninstall Example.exe" ||
            (relative with{Command=@"""C:\Profile\..\Windows\Uninstall Example.exe"""}).Plan()!=null)return 88;
        if(Catalog.InstallDate("2024-02-29")!="2024-02-29" || Catalog.InstallDate("20991231")!="" ||
           Catalog.InstallDate("31.02.2024")!="")return 89;
        var root=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        var wizard=app with{Id=@"LocalMachine/Registry32\Example",Publisher="",Command=$"\"{root}\\Example\\maintenance.exe\" /U"};
        if(!wizard.RequiresReview || wizard.Plan()!=null || (wizard with{Id=@"CurrentUser/Default\Example"}).RequiresReview)return 90;
        var storeApp=app with{Id="AppX/Mock",Kind="Store",Command=""};
        if(!storeApp.Inspect(pc).Available || storeApp.Plan()!=null || Cleanup.Eligible(storeApp,pc))return 93;
        var center=app with {Id=@"CurrentUser/Default\GameCenter",Command=@"""C:\Demo\GameCenter\GameCenter.exe"" -uninstall -cp",Folder=@"C:\Demo\GameCenter"};
        pc.Missing=center.Plan()!.FileName; pc.MissingFolder=center.Folder;
        if(!Cleanup.Eligible(center,pc))return 76;
        pc.Missing=pc.MissingFolder="";
        if((app with {Name="Microsoft Visual Studio Code"}).Inspect(pc).Group!="apps")return 59;
        if(Catalog.DistinctRows([app,app with{Id="dup"},app with{Version="3.1"}]).Count!=2)return 60;
        var mock=Demo.ForScreen();
        var stale=mock.Items.Single(x=>x.Id=="old");
        if(!Cleanup.Eligible(stale,mock)||Cleanup.Eligible(stale with {HasChildren=true},mock)
            || Cleanup.Eligible(stale with {Installer=true},mock)||Cleanup.Eligible(stale with {Protected=true},mock)
            ||Cleanup.Eligible(app,mock))return 61;
        if(!Cleanup.Batch([stale],mock).Result.Single().Contains("Имитация")||mock.Items.Contains(stale)||mock.Calls!=0)return 62;
        if(Measure.SafeFolder(@"C:\")||Measure.SafeFolder(@"C:\Games")||!Measure.SafeFolder(@"C:\Games\Example"))return 63;
        foreach(var line in new[]{@"""C:\Program Files\Docker\Docker Desktop Installer.exe"" ""uninstall""",
            @"""C:\Games\Blizzard Uninstaller.exe"" --lang=ruRU --uid=hs_beta --displayname=""Hearthstone""",
            @"C:\Program Files\HP\Uninstall.exe",@"""C:\Cache\VS_RemoteTools.exe"" /uninstall",
            @"""C:\Apps\Windows10UpgraderApp.exe"" /SunValley /ForceUninstall"})
            if((app with{Command=line}).Plan()==null)return 64;
        if((app with{Id="Overwolf_xxx",Command=@"C:\Program Files\OWUninstaller.exe --uninstall-app=xxx"}).Plan()==null)return 65;
        if((app with{Id="Overwolf_xxx",Command=@"C:\Program Files\OWUninstaller.exe --uninstall-app=yyy"}).Plan()!=null)return 66;
        var drive=app with {Name="Microsoft OneDrive",Id=@"LocalMachine/Registry64\OneDriveSetup.exe",
            Command=@"""C:\Program Files\Microsoft OneDrive\26.213.1101.0009\OneDriveSetup.exe""  /uninstall  /allusers "};
        if(!drive.Inspect(pc).Available || (drive with {Command=drive.Command+" /silent"}).Plan()!=null)return 67;
        string prompt="";
        Workflow.Execute(pc,drive,text=>{prompt=text;return false;}).GetAwaiter().GetResult();
        if(pc.Calls!=0||!prompt.Contains("для всех пользователей"))return 68;
        var pair=Demo.ForScreen();
        var first=pair.Items.Single(item=>item.Id=="old");
        var second=first with {Id="old2",Name="Orbit Copy"};
        pair.Items.Add(second);
        if(Cleanup.Batch([first,app],pair).Result.Length!=2||!pair.Items.Contains(first))return 69;
        if(!Cleanup.Batch([first,second],pair).Result.All(r=>r.Contains("Имитация"))||pair.Items.Contains(second)||pair.Calls!=0)return 70;
        var assistant=app with {Name="Помощник по обновлению до Windows\u00a010",Id=@"LocalMachine/Registry32\{ABC}"};
        if(!WindowsEntry.Matches(assistant,"Помощник по обновлению до Windows 10","{ABC}_TitleTextBlock",true)
            || WindowsEntry.Matches(assistant,assistant.Name,"{XYZ}_TitleTextBlock",true)
            || WindowsEntry.Matches(assistant,assistant.Name+"1","{ABC}_TitleTextBlock",true))return 71;
        var msi = pc.Items[1];
        var protectedApp = pc.Items[2];
        if (app.Plan()?.FileName != @"C:\Aurora Studio\unins000.exe") return 11;
        if (msi.Plan()?.Arguments != "/x " + Demo.Product) return 12;
        if ((msi with { Id = "other" }).Plan() != null) return 13;
        if (protectedApp.Plan() != null || pc.Items[3].Plan() != null) return 14;
        foreach (var invalid in new[]{@"C:\Program Files\unins.exe", @"\\server\share\remove.exe", "cmd.exe /c remove",
            @"C:\..\setup.exe", @"setup.exe", "C:\\remove.exe\n", msi.Command + " /quiet"})
            if ((msi with { Command = invalid }).Plan() != null) return 15;
        if (Workflow.Filter(pc.Items,"north",0).Count()!=2) return 16;
        for (int group=1; group<=4; group++)
            if (Workflow.Filter(pc.Items,"",group).Count()!=1) return 17;
        if (Workflow.Execute(pc,app,_=>false).Result!="Пропущено" || pc.Calls!=0) return 18;
        Workflow.Execute(pc,protectedApp,_=>throw new Exception()).GetAwaiter().GetResult();
        Workflow.Execute(pc,app,_=>{ pc.Items[0]=app with { Version="9" }; return true; }).GetAwaiter().GetResult();
        if (pc.Calls!=0) return 19;
        pc.Items[0]=app;
        using var preview = new Shelf(pc,true);
        var table = preview.Controls[0].Controls.OfType<ListView>().Single();
        if (table.CheckBoxes || table.Items.Count != 4) return 26;
        using var window = new Shelf(pc);
        window.CreateControl();
        var list = window.Controls[0].Controls.OfType<ListView>().Single();
        var handle = list.Handle;
        if (list.Items.Count!=4) return 20;
        list.Items[0].Checked=true;
        if (list.CheckedItems.Count != 1) return 25;
        window.Render();
        if (list.Items.Cast<ListViewItem>().Any(i=>i.Checked)) return 21;
        if (!Workflow.Execute(pc,app,_=>true).Result.Contains(app.Folder)) return 22;
        if (!Workflow.Execute(pc,msi,_=>true).Result.Contains("исчезла")) return 23;
        return pc.Calls==2 && pc.Items.Count==2 ? 0 : 24;
    }
}











