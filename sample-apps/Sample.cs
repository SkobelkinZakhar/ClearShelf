using System;
using System.IO;
using Microsoft.Win32;
using System.Windows.Forms;
using System.Reflection;
using System.Linq;
class Sample {
 [STAThread] static int Main(string[] args){
  try{
   string self=Assembly.GetExecutingAssembly().Location;
   string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ClearShelf","Samples-01");
   if(args.Length==0){MessageBox.Show("ClearShelf test application "+Path.GetFileNameWithoutExtension(self));return 0;}
   int i;
   if(args.Length!=1||!int.TryParse(args[0],out i)||i<1||i>20||args[0]!=i.ToString("00")||self!=Path.Combine(root,"UninstallSamples.exe"))return 1;
   var dir=Path.Combine(root,args[0]);
   var app=Path.Combine(dir,"Sample"+args[0]+".exe");
   var id="ClearShelf.Sample."+args[0];
   using(var parent=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall",true))
   using(var key=parent.OpenSubKey(id)){
    if(key==null||key.SubKeyCount!=0||(string)key.GetValue("InstallLocation")!=dir||
       (string)key.GetValue("UninstallString")!="\""+self+"\" "+args[0]||
       (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0||
       (File.GetAttributes(root)&FileAttributes.ReparsePoint)!=0||
       (File.GetAttributes(app)&FileAttributes.ReparsePoint)!=0||
       !File.ReadAllBytes(self).SequenceEqual(File.ReadAllBytes(app)))return 2;
    File.Delete(app);
    parent.DeleteSubKey(id);
    if(!Directory.EnumerateFileSystemEntries(dir).Any())Directory.Delete(dir,false);
   }
   return 0;
  }catch(Exception){return 3;}
 }
}
