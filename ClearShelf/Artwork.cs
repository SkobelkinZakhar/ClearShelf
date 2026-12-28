using System.Runtime.InteropServices;
using System.Drawing.Imaging;
using System.Text.RegularExpressions;

static class Artwork
{
    [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
    static extern uint ExtractIconEx(string file,int index,out IntPtr large,IntPtr small,uint count);
    [DllImport("user32.dll")]
    static extern bool DestroyIcon(IntPtr handle);

    [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItemImageFactory {
        [PreserveSig] int GetImage(Size size,uint flags,out IntPtr bitmap);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
    static extern int SHCreateItemFromParsingName(string path,IntPtr context,ref Guid iid,out IShellItemImageFactory factory);
    [DllImport("gdi32.dll")]
    static extern bool DeleteObject(IntPtr handle);

    internal static string? StorePath(string id) =>
        Regex.IsMatch(id,@"\A[A-Za-z0-9.-]+_[A-Za-z0-9]+![A-Za-z0-9.-]+\z") ? @"shell:AppsFolder\"+id : null;

    static string? StoreIcon(string id)
    {
        var iid=typeof(IShellItemImageFactory).GUID;
        if(StorePath(id) is not string path || SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out var factory)<0)return null;
        try{
            if(factory.GetImage(new Size(64,64),4,out var handle)<0 || handle==IntPtr.Zero)return null;
            try{
                using var bmp=Image.FromHbitmap(handle);
                using var rgba=bmp.Clone(new Rectangle(Point.Empty,bmp.Size),PixelFormat.Format32bppArgb);
                return Png(rgba);
            }finally{DeleteObject(handle);}
        }finally{Marshal.ReleaseComObject(factory);}
    }

    public static string? Load(Package item,bool demo)
    {
        if(demo)
        {
            using var tile=new Bitmap(64,64);
            using var g=Graphics.FromImage(tile);
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Color[] colors=[Color.Teal,Color.RoyalBlue,Color.DarkOrange,Color.MediumSlateBlue,Color.IndianRed,Color.DodgerBlue,Color.SeaGreen];
            g.Clear(colors[item.Name.Sum(c=>(int)c)%colors.Length]);
            using var pen=new Pen(Color.White,4){LineJoin=System.Drawing.Drawing2D.LineJoin.Round};
            switch(item.Name[0])
            {
                case 'A': g.DrawPolygon(pen,new Point[]{new(11,49),new(31,12),new(53,49),new(34,40)});break;
                case 'C': g.DrawLines(pen,new Point[]{new(26,18),new(10,32),new(26,46)});g.DrawLines(pen,new Point[]{new(38,18),new(54,32),new(38,46)});break;
                case 'L': g.DrawEllipse(pen,13,13,38,38);g.DrawEllipse(pen,23,23,18,18);break;
                case 'P' when item.Name.StartsWith("Pulse"): for(int i=0;i<5;i++){int v=20-Math.Abs(2-i)*6;g.DrawLine(pen,12+i*10,32-v,12+i*10,32+v);}break;
                case 'P': g.DrawPolygon(pen,new Point[]{new(10,27),new(54,10),new(38,54),new(29,35)});g.DrawLine(pen,29,35,54,10);break;
                default: g.DrawRectangle(pen,16,11,32,42);g.DrawLine(pen,22,23,42,23);g.DrawLine(pen,22,33,42,33);break;
            }
            return Png(tile);
        }
        try
        {
            if(item.IsStore)return StoreIcon(item.DisplayIcon);
            var raw=Environment.ExpandEnvironmentVariables(item.DisplayIcon).Trim();
            var m=Regex.Match(raw,@",\s*(-?\d+)\s*$");
            int index=0;
            if(m.Success && int.TryParse(m.Groups[1].Value,out index)) raw=raw[..m.Index];
            var file=raw.Trim().Trim('"');
            if(file.Length==0 && item.Plan() is { } plan &&
                !plan.FileName.EndsWith("msiexec.exe",StringComparison.OrdinalIgnoreCase)) file=plan.FileName;
            if(!Catalog.Local(file) || !new[]{".ico",".exe",".dll"}.Contains(Path.GetExtension(file),StringComparer.OrdinalIgnoreCase)
                || new DriveInfo(file[..3]).DriveType!=DriveType.Fixed || !File.Exists(file)) return null;
            if(ExtractIconEx(file,index,out var h,IntPtr.Zero,1)!=1 || h==IntPtr.Zero) return null;
            try { using var image=Icon.FromHandle(h); return Encode(image); }
            finally { DestroyIcon(h); }
        }
        catch(Exception e) when(e is IOException or ArgumentException or UnauthorizedAccessException or ExternalException or OutOfMemoryException or NotSupportedException) { return null; }
    }

    static string Encode(Icon icon)
    {
        using var bmp=icon.ToBitmap();
        return Png(bmp);
    }

    static string Png(Bitmap bmp)
    {
        using var stream=new MemoryStream();
        bmp.Save(stream,ImageFormat.Png);
        return "data:image/png;base64,"+Convert.ToBase64String(stream.ToArray());
    }
}

