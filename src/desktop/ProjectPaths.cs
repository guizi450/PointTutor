using System;
using System.IO;
namespace PointTutor {
internal static class ProjectPaths {
    internal static readonly string Root=FindRoot();
    internal static string Runtime=>Path.Combine(Root,"runtime");
    internal static string Python=>Environment.GetEnvironmentVariable("POINTTUTOR_PYTHON")??"python.exe";
    internal static string Workers=>Path.Combine(Root,"src","workers");
    static string FindRoot(){
        for(var d=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);d!=null;d=d.Parent)
            if(Directory.Exists(Path.Combine(d.FullName,"runtime"))&&Directory.Exists(Path.Combine(d.FullName,"src","workers")))return d.FullName;
        throw new DirectoryNotFoundException("找不到指尖课堂项目目录，请在原项目中运行程序。");
    }
}
}