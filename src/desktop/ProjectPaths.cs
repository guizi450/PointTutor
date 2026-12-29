using System;
using System.IO;
namespace PointTutor {
internal static class ProjectPaths {
    internal static readonly string Root=FindRoot();
    internal static string Runtime=>Path.Combine(Root,"runtime");
    internal static string Python {
        get{
            var configured=Environment.GetEnvironmentVariable("POINTTUTOR_PYTHON");
            if(!string.IsNullOrWhiteSpace(configured)&&File.Exists(configured))return configured;
            var bundled=Path.Combine(Runtime,"python","python.exe");if(File.Exists(bundled))return bundled;
            foreach(var dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(Path.PathSeparator)){
                try{if(dir.IndexOf("WindowsApps",StringComparison.OrdinalIgnoreCase)>=0)continue;var exe=Path.Combine(dir.Trim('"'),"python.exe");if(File.Exists(exe))return exe;}catch{}
            }
            return "";
        }
    }
    internal static string Workers=>Path.Combine(Root,"src","workers");
    static string FindRoot(){
        for(var d=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);d!=null;d=d.Parent)
            if(Directory.Exists(Path.Combine(d.FullName,"runtime"))&&Directory.Exists(Path.Combine(d.FullName,"src","workers")))return d.FullName;
        throw new DirectoryNotFoundException(Locale.T("找不到指尖课堂项目目录，请在原项目中运行程序。"));
    }
}
}