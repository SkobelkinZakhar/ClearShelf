using System.Text.RegularExpressions;

static class Diagnostics
{
    public static string Describe(Package item,IComputer computer)
    {
        if(computer is Demo)return "Демо · проверка выполняется на вымышленных данных.";
        var plan=item.Plan(true,true);
        if(plan==null)return "Проверьте штатный установщик или запись в параметрах Windows.";
        var problem=computer.Problem(plan);
        if(problem=="")return "Файл команды доступен.";
        if(!computer.Absent(plan.FileName))return problem;
        var directory=Path.GetDirectoryName(plan.FileName)!;
        var icon=Regex.Replace(item.DisplayIcon,@",\s*-?\d+\s*$","").Trim().Trim('"');
        if(Catalog.Local(icon) && Path.GetExtension(icon).Equals(".exe",StringComparison.OrdinalIgnoreCase) &&
           !icon.Equals(plan.FileName,StringComparison.OrdinalIgnoreCase) && computer.Problem(new System.Diagnostics.ProcessStartInfo(icon))=="")
            return "Исполняемый файл из поля значка сохранился. Восстановите деинсталлятор через установщик издателя.";
        if(item.Command.Contains("file:///",StringComparison.OrdinalIgnoreCase)){
            var url=item.Command.Split(' ',StringSplitOptions.RemoveEmptyEntries).Last();
            if(Uri.TryCreate(url,UriKind.Absolute,out var manifest) && manifest.IsFile && !manifest.IsUnc &&
               Catalog.Local(manifest.LocalPath) && File.Exists(manifest.LocalPath))
                return "Локальный манифест сохранился. Восстановите средство удаления надстройки.";
        }
        if(item.Folder!="" && computer.Absent(item.Folder))
            return "Деинсталлятор и зарегистрированная папка установки отсутствуют. Проверьте раздел «Очистка».";
        if(computer.Absent(directory))
            return "Отсутствует папка деинсталлятора. Проверьте, где сейчас установлена программа.";
        return "Папка деинсталлятора сохранилась. Проверьте установку перед очисткой записи.";
    }
}
