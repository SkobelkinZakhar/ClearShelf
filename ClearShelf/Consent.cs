using System.Drawing;
using System.Windows.Forms;

static class Consent
{
    internal static bool Ask(string title,string text,string label,string theme,Icon? icon){
        bool dark=theme=="dark" || (theme=="system" && Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is 0);
        Color bg=dark?Color.FromArgb(26,41,57):Color.White;
        Color fg=dark?Color.FromArgb(230,239,250):Color.FromArgb(23,46,68);
        Color panel=dark?Color.FromArgb(34,53,73):Color.FromArgb(241,246,250);
        using var form=new Form{Text="ClearShelf",TopMost=true,StartPosition=FormStartPosition.CenterScreen,
            BackColor=bg,ForeColor=fg,Icon=icon,ClientSize=new Size(520,360),MinimizeBox=false,MaximizeBox=false,
            FormBorderStyle=FormBorderStyle.FixedDialog,AutoScaleMode=AutoScaleMode.Dpi,Font=new Font("Segoe UI",10)};
        form.Controls.Add(new Label{Text="ClearShelf    /    Запрос с сайта",Left=24,Top=17,AutoSize=true,ForeColor=dark?Color.Turquoise:Color.Teal});
        form.Controls.Add(new Label{Text=title,Left=24,Top=45,AutoSize=true,Font=new Font("Segoe UI",16,FontStyle.Bold)});
        form.Controls.Add(new TextBox{ReadOnly=true,Multiline=true,ScrollBars=ScrollBars.Vertical,Text=text,BorderStyle=BorderStyle.None,
            BackColor=panel,ForeColor=fg,Left=24,Top=94,Width=472,Height=184,TabStop=false});
        Button Make(string caption,int left,DialogResult result){
            var b=new Button{Text=caption,DialogResult=result,FlatStyle=FlatStyle.Flat,Width=146,Height=40,Left=left,Top=298,
                BackColor=result==DialogResult.OK?Color.FromArgb(5,119,107):panel,ForeColor=result==DialogResult.OK?Color.White:fg};
            b.FlatAppearance.BorderSize=0;
            form.Controls.Add(b);return b;
        }
        var cancel=Make("Отмена",192,DialogResult.Cancel);
        var ok=Make(label,350,DialogResult.OK);
        form.CancelButton=cancel;form.AcceptButton=cancel;
        form.Shown+=(_,_)=>{form.Activate();form.BringToFront();cancel.Focus();};
        return form.ShowDialog()==DialogResult.OK;
    }
}
