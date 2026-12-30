using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
namespace PointTutor {
sealed class ModelGuide:Form {
    internal bool Launch;
    internal ModelGuide(bool en){
        string T(string zh,string english)=>en?english:zh;
        Text=T("指尖课堂 · 模型下载和存放位置","PointTutor · Model downloads and folders");
        Font=new Font("Microsoft YaHei UI",10);
        AutoScaleDimensions=new SizeF(96,96);
        AutoScaleMode=AutoScaleMode.Dpi;
        StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(245,246,249);
        ForeColor=Color.FromArgb(30,37,49);
        Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        var panel=new Panel{Dock=DockStyle.Fill,AutoScroll=true};
        Controls.Add(panel);
        void LabelAt(Control host,string text,int x,int y,int w,int h,bool bold=false){
            var label=new Label{Text=text,UseMnemonic=false,Bounds=new Rectangle(x,y,w,h),TextAlign=ContentAlignment.MiddleLeft};
            if(bold)label.Font=new Font(Font,FontStyle.Bold);
            host.Controls.Add(label);
        }
        void Link(Control host,string title,string target,int x,int y,int w,bool folder=false){
            var link=new LinkLabel{Text=title,Bounds=new Rectangle(x,y,w,30),LinkColor=Color.FromArgb(20,88,183),TextAlign=ContentAlignment.MiddleLeft};
            link.LinkClicked+=(s,e)=>{
                try{
                    if(folder)Directory.CreateDirectory(target);
                    Process.Start(new ProcessStartInfo(target){UseShellExecute=true});
                }catch(Exception ex){MessageBox.Show(this,ex.Message,Text);}
            };
            host.Controls.Add(link);
        }
        LabelAt(panel,T("本地模型按需下载","Optional local models"),22,10,670,30,true);
        LabelAt(panel,T("使用自己的 API 和 Windows 系统语音可直接启动。打开本页不会下载模型。","Use your API key and Windows speech to start now. Nothing downloads automatically."),22,40,682,36);
        void Card(int top,string title,string dir,string detail,string url,string mirror=null){
            var box=new Panel{BackColor=Color.White,Bounds=new Rectangle(20,top,680,136)};
            panel.Controls.Add(box);
            LabelAt(box,title,14,5,456,30,true);
            var path=Path.Combine(ProjectPaths.Runtime,"models",dir);
            Link(box,T("打开目录","Open folder"),path,557,5,116,true);
            box.Controls.Add(new TextBox{ReadOnly=true,Text=path,BackColor=box.BackColor,Bounds=new Rectangle(14,38,650,28),AccessibleName=title});
            LabelAt(box,detail,14,65,652,42);
            Link(box,T("下载模型","Download model"),url,14,105,175);
            if(mirror!=null)Link(box,"Hugging Face",mirror,205,105,146);
        }
        Card(84,T("本地看屏","Local vision")+"   /   Qwen3-VL 4B","vision",
            "Qwen3VL-4B-Instruct-Q4_K_M.gguf  +  mmproj-Qwen3VL-4B-Instruct-Q8_0.gguf\n"+T("还需 llama.cpp 运行库。可用开始菜单「可选模型安装」选 1。","Requires llama.cpp. Use Start > Optional Model Setup > 1."),
            "https://modelscope.cn/models/Qwen/Qwen3-VL-4B-Instruct-GGUF/files","https://huggingface.co/Qwen/Qwen3-VL-4B-Instruct-GGUF");
        Card(228,T("麦克风识别","Voice input")+"   /   SenseVoiceSmall","asr",
            T("解压后将模型改名为 model.int8.onnx，和 tokens.txt 放入上方目录。可用「可选模型安装」选 2 安装模型和 Python 依赖。","Extract model.int8.onnx and tokens.txt here. Use Optional Model Setup > 2 for model files and Python dependencies."),
            "https://github.com/k2-fsa/sherpa-onnx/releases/download/asr-models/sherpa-onnx-sense-voice-zh-en-ja-ko-yue-int8-2025-09-09.tar.bz2");
        Card(372,T("自然朗读","Natural voice")+"   /   Qwen3-TTS 1.7B CustomVoice","qwen-tts",
            T("下载完整模型，保留目录结构。需要兼容的 NVIDIA 显卡和独立语音环境，详见安装说明。","Download the entire model with subfolders. Requires a compatible NVIDIA GPU and a separate speech environment. See setup instructions."),
            "https://modelscope.cn/models/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice/files","https://huggingface.co/Qwen/Qwen3-TTS-12Hz-1.7B-CustomVoice");
        Link(panel,T("详细安装说明","Setup instructions"),en?"https://github.com/guizi450/PointTutor#3-configure-models":"https://github.com/guizi450/PointTutor/blob/main/README.zh.md",22,523,192);
        var close=new Button{Text=T("关闭","Close"),Bounds=new Rectangle(412,519,100,37),DialogResult=DialogResult.Cancel};
        close.Click+=(s,e)=>Close();
        var start=new Button{Text=T("启动指尖课堂","Launch PointTutor"),Bounds=new Rectangle(524,519,176,37),BackColor=Color.FromArgb(25,86,180),ForeColor=Color.White,FlatStyle=FlatStyle.Flat};
        start.Click+=(s,e)=>{Launch=true;Close();};
        panel.Controls.AddRange(new Control[]{close,start});
        CancelButton=close;
        ClientSize=new Size(720,572);
        Shown+=(s,e)=>{start.Focus();Activate();};
    }
}
}
