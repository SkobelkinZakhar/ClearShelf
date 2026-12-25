global using System.IO;
using System.Diagnostics;
using System.Windows.Automation;
using System.Text.RegularExpressions;
using E=System.Windows.Automation.AutomationElement;

static class WindowsEntry
{
    const string Filter="SystemSettings_StorageSense_AppSizesListFilter_DisplayStringValue";
    static string Normalize(string s)=>Regex.Replace(s.Trim(),@"\s+"," ");
    internal static bool Matches(Package p,string title,string id,bool unique)
    {
        if(!Normalize(p.Name).Equals(Normalize(title),StringComparison.OrdinalIgnoreCase))return false;
        if(p.IsStore && unique && id.EndsWith("_TitleTextBlock",StringComparison.OrdinalIgnoreCase))return true;
        return id.Length==0?unique:id.Equals(p.Id.Split('\\').Last()+"_TitleTextBlock",StringComparison.OrdinalIgnoreCase);
    }

    static E? WindowField()
    {
        var windows=E.RootElement.FindAll(TreeScope.Children,System.Windows.Automation.Condition.TrueCondition);
        foreach(E window in windows)
        {
            if(window.Current.Name is not ("Параметры" or "Settings"))continue;
            var edit=window.FindFirst(TreeScope.Descendants,new PropertyCondition(E.AutomationIdProperty,Filter));
            if(edit==null)continue;
            using var proc=Process.GetProcessById(edit.Current.ProcessId);
            if(proc.ProcessName.Equals("SystemSettings",StringComparison.OrdinalIgnoreCase))return edit;
        }
        return null;
    }

    public static string Find(Package p,bool unique)
    {
        try
        {
            Process.Start(new ProcessStartInfo("ms-settings:appsfeatures"){UseShellExecute=true});
            Thread.Sleep(500);
            E? edit=null;
            for(int i=0;i<20 && edit==null;i++){
                edit=WindowField();
                if(edit==null)Thread.Sleep(250);
            }
            if(edit==null)return "Не найдено поле поиска приложений Windows.";
            var input=(ValuePattern)edit.GetCurrentPattern(ValuePattern.Pattern);
            input.SetValue(p.Name);
            for(int i=0;i<12;i++)
            {
                Thread.Sleep(260);
                if(input.Current.Value!=p.Name)break;
                var parent=edit;
                while(TreeWalker.ControlViewWalker.GetParent(parent) is E next && !E.Equals(next,E.RootElement))
                    parent=next;
                var results=parent.FindAll(TreeScope.Descendants,new PropertyCondition(E.ControlTypeProperty,ControlType.Text))
                    .Cast<E>().Where(t=>t.Current.AutomationId.EndsWith("_TitleTextBlock",StringComparison.OrdinalIgnoreCase)
                        && Matches(p,t.Current.Name,t.Current.AutomationId,unique)).ToList();
                if(results.Count!=1)continue;
                var row=TreeWalker.ControlViewWalker.GetParent(results[0]);
                for(int level=0;level<5 && row!=null;level++,row=TreeWalker.ControlViewWalker.GetParent(row)){
                    if(row.Current.ControlType!=ControlType.ListItem)continue;
                    if(row.TryGetCurrentPattern(ScrollItemPattern.Pattern,out var scroll))((ScrollItemPattern)scroll).ScrollIntoView();
                    if(row.Current.IsKeyboardFocusable)row.SetFocus();
                    break;
                }
                return "Windows: найдено точное совпадение.";
            }
        }
        catch(Exception e) when(e is not OutOfMemoryException){return "Не удалось проверить результат в параметрах Windows.";}
        return "Точное совпадение не подтверждено. Похожая запись не выбрана.";
    }
}

