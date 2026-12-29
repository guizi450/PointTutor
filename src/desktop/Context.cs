using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Automation;
using System.Drawing;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Runtime.InteropServices;

namespace PointTutor {
class ExplorerHit {
    internal string Folder,Item,Selected,Label,File,Child,Types;
    internal bool Address,Blocked;
    internal static string Trail(string folder){
        if(string.IsNullOrEmpty(folder))return "";
        try {
            var d=new DirectoryInfo(folder);
            return (d.Parent==null||d.Parent.Parent==null?"":d.Parent.Name+" › ")+d.Name;
        }catch{return "";}
    }
    internal string Summary(){
        var b=new StringBuilder("Windows 文件资源管理器。");
        if(!string.IsNullOrEmpty(Folder))b.Append("当前目录末两级："+Trail(Folder)+"。");
        if(!string.IsNullOrWhiteSpace(Item))b.Append("鼠标指向列表项目："+Item+"。");
        else if(Address)b.Append("鼠标指向地址栏的路径导航（面包屑），文字为 "+(string.IsNullOrEmpty(Label)?Path.GetFileName(Folder??""):Label)+"。请解释这一级文件夹和它在当前工作中的用途。");
        else if(!string.IsNullOrEmpty(Label))b.Append("鼠标所在界面元素："+Label+"。");
        if(!string.IsNullOrEmpty(Selected)&&Selected!=Item)b.Append("另有选中项："+Selected+"，仅作背景，不要当成鼠标目标。");
        if(!string.IsNullOrEmpty(Types))b.Append("当前目录文件类型抽样（不含子目录）："+Types+"。");
        if(!string.IsNullOrEmpty(Folder)&&string.Equals(Path.GetFileName(Folder),"Cavalry",StringComparison.OrdinalIgnoreCase)){
            b.Append("该目录名与二维动效软件 Cavalry 同名。");
            if((Types??"").Contains(".cv ×")||new[]{Item,Selected}.Any(x=>x?.EndsWith(".cv",StringComparison.OrdinalIgnoreCase)==true))b.Append("结合 .cv 文件判断，这很可能是 Cavalry 动画工程目录。.cv 在这里指场景工程文件，用来保存二维动画。不能凭名称断言文件内有什么效果。");
        }
        return b.ToString();
    }
}
static partial class Reading {
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr w,StringBuilder text,int length);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr w,out WinRect r);
    struct WinRect { public int L,T,R,B; }
    internal static ExplorerHit Explorer(Point pos,IntPtr hwnd) {
        var h=new ExplorerHit();
        try{
            var el=AutomationElement.FromPoint(new System.Windows.Point(pos.X,pos.Y));
            for(int i=0;el!=null && i<10;i++,el=TreeWalker.ControlViewWalker.GetParent(el)){
                var c=el.Current;
                if(c.IsPassword){h.Blocked=true;return h;}
                if(c.ControlType==ControlType.Window)break;
                if(string.IsNullOrEmpty(h.Label))h.Label=Cut(c.Name,100).Trim('\u200e','\u200f',' ');
                if(i==0 && c.ControlType==ControlType.Button)break;
                if(c.ControlType==ControlType.ListItem || c.ControlType==ControlType.DataItem){
                    h.Item=c.Name;break;
                }
                if(c.ClassName.IndexOf("Breadcrumb",StringComparison.OrdinalIgnoreCase)>=0 ||
                   c.ControlType==ControlType.ToolBar && (c.Name.StartsWith("地址")||c.Name.StartsWith("Address")))h.Address=true;
            }
        }catch{}
        return ResolveWindow(h,hwnd);
    }
    internal static ExplorerHit ResolveWindow(ExplorerHit h,IntPtr hwnd){
        try {
            dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
            foreach(dynamic win in shell.Windows()){
                if((long)win.HWND!=hwnd.ToInt64())continue;
                dynamic doc=win.Document;
                string folder=doc.Folder.Self.Path;
                if(!Path.IsPathRooted(folder))break;
                h.Folder=folder;
                try{
                    h.Types=string.Join("、",Directory.EnumerateFiles(folder).Take(60)
                        .Select(f=>Path.GetExtension(f).ToLowerInvariant()).Where(x=>x.Length>1 && x.Length<10 && x.Skip(1).All(char.IsLetterOrDigit))
                        .GroupBy(x=>x).OrderByDescending(g=>g.Count()).Take(4).Select(g=>g.Key+" × "+g.Count()));
                }catch{}
                try{
                    dynamic selected=doc.SelectedItems();
                    if(selected.Count==1)h.Selected=Cut((string)selected.Item(0).Name,140);
                }catch{}
                if(!string.IsNullOrWhiteSpace(h.Item)){
                    if(h.Item.IndexOfAny(Path.GetInvalidFileNameChars())<0 && h.Item!="." && h.Item!=".." && Directory.Exists(Path.Combine(folder,h.Item)))h.Child=h.Item;
                    else h.File=ResolveFolder(folder,h.Item);
                } else {
                    if(string.Equals(h.Label,Path.GetFileName(folder),StringComparison.OrdinalIgnoreCase)&&h.Address)h.Label=Path.GetFileName(folder);
                    if(h.Label!=null && (h.Label.Contains(@":\")||h.Label.StartsWith("地址:")))h.Label=Path.GetFileName(folder);
                }
                break;
            }
        }catch{}
        return h;
    }
    internal static async Task<Material> FromExplorer(ExplorerHit h,byte[] image,bool vision){
        if(h.Blocked)throw new Exception(Locale.T("检测到密码输入框，已停止。"));
        Material m=null;
        if(h.File!=null){
            try{m=await FromFile(h.File,vision);}
            catch(Exception){m=new Material{Scope=Path.GetFileName(h.File)+Locale.T(" · 仅文件信息"),Text="文件内容无法读取，不能推断内部细节。"};}
        }
        if(m==null){
            var dir=ExplorerHit.Trail(h.Folder);
            string heading=h.Child!=null?Locale.T("文件夹 · ")+h.Child:h.Address?Locale.T("地址栏 · ")+(string.IsNullOrWhiteSpace(h.Label)?dir:h.Label):h.Item!=null?Locale.T("列表 · ")+h.Item:Locale.T("资源管理器 · ")+dir;
            m=new Material{Scope=heading,Text="只看到界面与目录信息，未读文件内容。"};
        }
        if(m.Jpeg==null && image!=null){
            if(vision)m.Jpeg=image;
            else if(h.File==null){
                try{m.Text+="\n画面文字："+Cut(await Ocr(image),800);}catch{}
            }
        }
        m.Text=h.Summary()+"\n"+m.Text;
        return m;
    }
    static Material Scene(FileInfo f){
        if(!f.Extension.Equals(".cv",StringComparison.OrdinalIgnoreCase)||f.Length>8*1024*1024)return null;
        try{
            var js=new JavaScriptSerializer{MaxJsonLength=8*1024*1024,RecursionLimit=100};
            var d=js.DeserializeObject(File.ReadAllText(f.FullName,Encoding.UTF8)) as Dictionary<string,object>;
            if(d==null||!d.TryGetValue("resourceType",out object type)||type as string!="cavalry.scenefile")return null;
            string summary="文件内部 resourceType=cavalry.scenefile，已确认是 Cavalry 二维动画软件的场景工程。";
            if(d.TryGetValue("nodes",out object raw)&&raw is object[] nodes){
                var counts=nodes.OfType<Dictionary<string,object>>()
                    .Where(n=>n.ContainsKey("nodeType")).Select(n=>n["nodeType"] as string)
                    .Where(n=>n!=null && n.Length<45 && n.All(char.IsLetterOrDigit))
                    .GroupBy(n=>n).ToDictionary(g=>g.Key,g=>g.Count());
                var labels=new Dictionary<string,string>{{"compNode","合成"},{"duplicator","复制器"},{"keyframe","关键帧节点"},{"animationCurve","动画曲线"},{"ellipseShape","椭圆形状"},{"basicShape","基础形状"},{"stagger","错开效果"},{"textShape","文字形状"},{"oscillator","振荡器"},{"gridDistribution","网格分布"}};
                var stats=labels.Where(x=>counts.ContainsKey(x.Key)).Select(x=>x.Value+" "+counts[x.Key]);
                summary+="工程共 "+nodes.Length+" 个节点。部分节点的数量："+string.Join("，",stats)+"。";
            }
            summary+="只读取了工程结构，没有渲染动画或检查所有参数。";
            return new Material{Scope="Cavalry · "+f.Name+Locale.T(" · 工程摘要"),Text=summary};
        }catch{return null;}
    }
    internal static async Task<Material> FromFile(string file,bool vision){
        var fi=new FileInfo(file);
        var m=Scene(fi)??await ReadFile(file,vision);
        m.Text="目标文件："+fi.Name+"。所在目录："+ExplorerHit.Trail(fi.DirectoryName)+"。\n"+m.Text;
        return m;
    }
}
}
