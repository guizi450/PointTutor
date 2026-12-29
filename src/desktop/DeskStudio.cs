using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace PointTutor {
partial class Desk {
    readonly bool testing;
    Welcome empty;
    Label heading,answerHeading,sourceHint,shortcuts;
    SoftButton usageButton,settingsButton,voices,moods,rates,tryVoice,more,clearFile,expand,send,replay,halt;
    Ribbon ribbon;
    Tile source;
    Rectangle readingBox,inputBox,voiceBand;
    readonly Timer frames=new Timer();
    readonly Timer reflow=new Timer{Interval=105};
    static readonly string[] styles={Locale.T("自然对话"),Locale.T("活泼分享"),Locale.T("耐心讲解"),Locale.T("原声")};
    SoftButton Chip(string text,Action action,string icon="",bool primary=false,bool quiet=false,bool arrow=false,Control host=null){
        var b=Put(new SoftButton{Text=text,IconText=icon,Primary=primary,Arrow=arrow,Quiet=quiet,Font=Typefaces.Medium(primary?11:10)},0,0,120,36,host);
        b.Click+=(s,e)=>action();return b;
    }
    sealed class MenuRenderer:ToolStripProfessionalRenderer {
        public MenuRenderer(){RoundedEdges=false;}
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e){
            if(e.Item.Selected){
                e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
                Night.Plate(e.Graphics,new RectangleF(2,1,e.Item.Width-4,e.Item.Height-2),9,Night.Hex(0xffd5b5),Color.Transparent);
            }
        }
        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e){
            using(var p=new Pen(Night.Edge))e.Graphics.DrawRectangle(p,0,0,e.ToolStrip.Width-1,e.ToolStrip.Height-1);
        }
    }
    // A separate hit target at the end of the local row. Keyboard selection
    // still chooses the model.
    internal sealed class LocalItem:ToolStripMenuItem {
        readonly Action folder;
        readonly int size;
        bool hover,folderPress;
        internal LocalItem(int pixels,Action open){
            folder=open;size=pixels;ToolTipText=Locale.T("点击右侧文件夹打开本地模型目录");
            AccessibleDescription=Locale.T("右侧文件夹按钮打开模型目录");
        }
        internal Rectangle FolderArea=>new Rectangle(Math.Min(Width,Owner==null?Width:Owner.ClientSize.Width-Bounds.Left)-size,0,size,Height);
        protected override void OnMouseMove(MouseEventArgs e){
            base.OnMouseMove(e);
            bool over=FolderArea.Contains(e.Location);
            if(over!=hover){hover=over;Invalidate();}
        }
        protected override void OnMouseLeave(EventArgs e){hover=false;folderPress=false;base.OnMouseLeave(e);Invalidate();}
        protected override void OnMouseDown(MouseEventArgs e){
            folderPress=e.Button==MouseButtons.Left&&FolderArea.Contains(e.Location);base.OnMouseDown(e);
        }
        protected override void OnClick(EventArgs e){
            if(folderPress){folderPress=false;folder();return;}
            base.OnClick(e);
        }
        protected override void OnPaint(PaintEventArgs e){
            base.OnPaint(e);
            var g=e.Graphics;var r=FolderArea;
            g.SmoothingMode=SmoothingMode.AntiAlias;
            if(hover)Night.Plate(g,new Rectangle(r.X+3,2,r.Width-6,r.Height-4),6,Hardware.Orange,Color.Transparent);
            using(var pen=new Pen(Night.Edge))g.DrawLine(pen,r.X,6,r.X,r.Bottom-6);
            var state=g.Save();
            g.TranslateTransform(r.Left+r.Width/2f,r.Top+r.Height/2f);
            float scale=size/44f;g.ScaleTransform(scale,scale);
            using(var pen=new Pen(hover?Color.White:Night.Ink,1.55f){LineJoin=LineJoin.Round}){
                g.DrawPolygon(pen,new[]{new Point(-9,-7),new Point(-3,-7),new Point(0,-4),new Point(9,-4),new Point(9,7),new Point(-9,7)});
                g.DrawLine(pen,-9,-1,9,-1);
            }
            g.Restore(state);
        }
        internal void TestFolderClick(){
            OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,FolderArea.Left+size/2,Height/2,0));PerformClick();
        }
    }
    internal Action TestFolder {get;set;}
    internal Action<ContextMenuStrip> TestChoices {get;set;}
    void ShowChoices(SoftButton sender,Action<Action<string,bool,Action>> populate){
        var menu=new ContextMenuStrip{ShowImageMargin=false,BackColor=Night.Field,Renderer=new MenuRenderer(),Font=Font,Padding=new Padding(Px(5))};
        populate((label,on,act)=>{
            bool local=sender==models&&menu.Items.Count==0;
            var item=local?(ToolStripMenuItem)new LocalItem(Px(44),()=>{
                menu.Close();
                if(testing){TestFolder?.Invoke();return;}
                AccessEditor.OpenModels(this);
            }):new ToolStripMenuItem();
            item.Text=(on?"✓   ":"     ")+label;item.ForeColor=on?Night.Accent:Night.Ink;
            item.Padding=new Padding(8,6,local?Px(52):14,6);
            item.Click+=(s,e)=>act();menu.Items.Add(item);
        });
        if(testing&&TestChoices!=null){using(menu)TestChoices(menu);return;}
        menu.Closed+=(s,e)=>{if(!IsDisposed&&IsHandleCreated)BeginInvoke((Action)menu.Dispose);else menu.Dispose();};
        menu.Show(sender,new Point(0,sender.Height+4));
        if(!menu.IsDisposed)Surface.Clip(menu,Px(14));
    }
    // Only the open picker displays the configured model. Never copy its
    // text to the collapsed button, tooltips or usage history.
    internal static string ModelOption(Profile p){
        string model=p.Index==0?"Qwen3-VL 4B":
            string.IsNullOrWhiteSpace(p.Model)?Locale.T("未配置"):p.Model.Trim();
        string provider=p.Managed?"":p.DisplayName.Split('·')[0].Trim()+"  /  ";
        return p.Alias+"     "+provider+model.Replace('\r',' ').Replace('\n',' ').Replace('\t',' ');
    }
    // Display order is independent of the profile IDs used for credentials.
    Profile[] ModelChoices()=>cfg.List.Where(p=>p.Available).OrderBy(p=>p.Local?0:p.Index==4?1:2).ToArray();
    void SelectModel(Profile profile){
        if(profile==cfg.Active)return;
        Clear();warm.Cancel();engine.Stop();cfg.Selected=profile.Index;models.Text=profile.Alias;Save();Arrange();Ready();
    }
    int wheelDelta;
    // Wheel events may be routed to the focused question editor even when hovering the selector.
    public bool PreFilterMessage(ref Message m){
        if(m.Msg!=0x020A||!Visible||!Enabled||!models.Enabled||!models.Visible)return false;
        var recipient=Control.FromChildHandle(m.HWnd);
        if(recipient==null||recipient.FindForm()!=this)return false;
        var point=new Point(unchecked((int)m.LParam.ToInt64()));
        if(!models.ClientRectangle.Contains(models.PointToClient(point)))return false;
        wheelDelta+=unchecked((short)(m.WParam.ToInt64()>>16));
        int steps=wheelDelta/120;
        wheelDelta%=120;
        if(steps!=0){
            var choices=ModelChoices();
            int next=Array.IndexOf(choices,cfg.Active)-steps;
            SelectModel(choices[(next%choices.Length+choices.Length)%choices.Length]);
        }
        return true;
    }
    void ModelMenu(){
        wheelDelta=0;
        ShowChoices(models,add=>{
            foreach(var profile in ModelChoices())add(ModelOption(profile).Replace("&","&&"),profile==cfg.Active,()=>SelectModel(profile));
        });
    }
    void SyncTone(){
        int id=cfg.Tone.speaker;
        voices.Text=TonePanel.NameOf(id).Split('·')[0].Trim();
        voices.AccessibleName=Locale.T("音色 · ")+TonePanel.NameOf(id);
        moods.Text=id>=103?styles[cfg.Tone.style]:Locale.T("固定");
        moods.AccessibleName=Locale.T("语气 · ")+moods.Text;
        rates.Text=(cfg.Tone.speed/100.0).ToString("0.0#")+"×";
        rates.AccessibleName=Locale.T("朗读倍速 · ")+rates.Text;
        previewTip.SetToolTip(voices,TonePanel.NameOf(id)+Locale.T(" · 点击切换音色"));
        previewTip.SetToolTip(moods,id<103?Locale.T("切换到自然系列可调语气"):Locale.T("选择朗读语气"));
    }
    void ChangeTone(Action<VoiceChoice> select){
        var t=cfg.Tone.Copy();select(t);t.latencyRevision=2;
        cfg.Tone=t;SyncTone();Save();
        if(voice==null)return;
        waitingSince=0;voice.Silence();voice.Tone=t;
        if(t.speaker>=103)voice.WarmNatural();
    }
    void VoiceMenu(){
        ShowChoices(voices,add=>{
            foreach(var p in TonePanel.QwenPicks){
                add(p.name+Locale.T("    ·    自然"),cfg.Tone.speaker==p.id,
                    ()=>ChangeTone(t=>{t.speaker=p.id;if(p.id>=103)t.pitch=0;}));
            }
            add(Locale.T("全部音色与调音…"),false,ConfigureTone);
        });
    }
    void MoodMenu(){
        ShowChoices(moods,add=>{
            if(cfg.Tone.speaker<103){
                add(Locale.T("使用温柔女声调节语气"),false,()=>ChangeTone(t=>{t.speaker=103;t.pitch=0;}));return;
            }
            foreach(var name in styles){
                int id=Array.IndexOf(styles,name);
                add(name,cfg.Tone.style==id,()=>ChangeTone(t=>t.style=id));
            }
        });
    }
    void RateMenu(){
        ShowChoices(rates,add=>{
            foreach(int value in new[]{100,110,120,125,150,175,200,250,300,400,500})
                add((value/100d).ToString("0.0#")+"×",value==cfg.Tone.speed,()=>ChangeTone(t=>t.speed=value));
            add(Locale.T("精细调节…"),false,ConfigureTone);
        });
    }
    int Px(int units)=>(int)Math.Round(units*DeviceDpi/96.0);
    void StartStudio(){
        answer.Visible=false;
        state.TextChanged+=(s,e)=>ribbon.Frame(state.Text,-1,false,busy);
        delay.TextChanged+=(s,e)=>Arrange();

        Load+=(s,e)=>{
            _=answer.Handle; // RichEdit sends EN_CHANGE only after its native handle exists.
            var work=Screen.FromControl(this).WorkingArea;
            ClientSize=new Size(Math.Min(Px(610),work.Width-32),Math.Min(Px(824),work.Height-64));
            Limits();Arrange();
        };
        DpiChanged+=(s,e)=>BeginInvoke((Action)(()=>{Limits();Arrange();}));
        ClientSizeChanged+=(s,e)=>Arrange();
        reflow.Tick+=(s,e)=>{reflow.Stop();if(math!=null&&math.Visible)math.Render(answer.Text,!streaming);};
        frames.Tick+=(s,e)=>{
            int level=waitingSince>0?voice.Level:-1;
            if(waitingSince>0)ObserveAudio(level);
            if(!Visible||WindowState==FormWindowState.Minimized){frames.Interval=waitingSince>0?25:140;return;}
            bool input=voice!=null&&voice.Listening;
            if(waitingSince==0)level=voice?.Level??-1;
            frames.Interval=waitingSince>0?25:level>=0||input||busy?32:100;
            tryVoice.Enabled=!busy;
            var fallback=cfg.Tone.speaker>=103&&voice.OutputStatus.Contains(Locale.T("回退"));
            ribbon.Frame(fallback&&!busy&&level<0?Locale.T("已切换至备用声音"):state.Text,level,input,busy);
        };
        frames.Interval=100;if(!testing)frames.Start();
        Disposed+=(s,e)=>{frames.Dispose();reflow.Dispose();previewTip.Dispose();};
        Arrange();
    }
    void Limits(){
        var work=Screen.FromControl(this).WorkingArea;
        MinimumSize=SizeFromClientSize(new Size(Math.Min(work.Width-18,Px(452)),Math.Min(work.Height-44,Px(534))));
        if(ClientSize.Height<Px(534)||ClientSize.Width<Px(452)){
            AutoScroll=true;AutoScrollMinSize=new Size(Px(452),Px(534));
        }
    }
    void Arrange(){
        if(WindowState==FormWindowState.Minimized||shutting||IsDisposed)return;
        SuspendLayout();
        int w=Math.Max(452,ClientSize.Width*96/DeviceDpi),h=Math.Max(534,ClientSize.Height*96/DeviceDpi);
        bool wide=w>=936,tight=h<660;
        int pad=w<510?14:22,space=wide?20:12,top=tight?85:92;
        int left=pad,width=wide?Math.Min(Math.Max(420,(int)(w*.425)),578):w-pad*2;
        int right=wide?left+width+space:left,rw=w-right-pad;
        int bottom=h-(tight?12:44);
        void Place(Control c,int x,int y,int a,int b){
            c.SetBounds(Px(x),Px(y),Px(a),Px(b));
        }
        Place(heading,left+39, tight?4:9,96,tight?38:41);
        int suffix=159, modelWidth=Math.Min(154,w-pad*2-137-suffix);
        Place(settingsButton,w-pad-70,tight?8:12,70,35);
        Place(usageButton,w-pad-144,tight?8:12,70,35);
        Place(models,w-pad-suffix-modelWidth,tight?8:12,modelWidth,35);
        models.Text=cfg.Active.Alias;
        models.IconText=modelWidth<132?"":cfg.Active.Local?"\uE7F8":"\uE753";
        Place(notice,left+2,top-37,w-2*pad-128,28);
        Place(practiceButton,w-pad-118,top-40,118,32);
        int sourceH=wide?Math.Min(214,h/4):tight?62:76;
        int waveH=wide?bottom-top-72-sourceH:Math.Max(80,Math.Min(257,91+(h-560)*3/10));
        int buttonsY=top+waveH+(wide?15:tight?8:13),row=wide?40:tight?34:38;
        int fileY=wide?bottom-sourceH:buttonsY+row+(tight?8:15);
        Place(ribbon,left,top,width,waveH);
        int gap=width>=490?7:3,trial=width>=484?78:67,speed=width>=484?77:66;
        int choice=(width-trial-speed-gap*3-12)/2;
        voiceBand=new Rectangle(Px(left+1),Px(buttonsY-4),Px(width-2),Px(row+8));
        voices.Quiet=moods.Quiet=rates.Quiet=true;
        Place(voices,left+6,buttonsY,choice,row);
        Place(moods,left+6+choice+gap,buttonsY,choice,row);
        Place(rates,left+6+2*(choice+gap),buttonsY,speed,row);
        Place(tryVoice,left+width-trial-6,buttonsY,trial,row);
        Place(source,left,fileY,width,sourceH);
        int ph=wide?sourceH-26:sourceH-20,pw=wide?width*2/5:tight?56:78;
        Place(preview,wide?13:11,(sourceH-ph)/2,pw,ph);
        int tx=pw+24,sw=width-tx-(wide?20:140);
        Place(scope,tx,wide?sourceH/2-45:sourceH/2-24,sw,24);
        Place(sourceHint,tx,wide?sourceH/2-19:sourceH/2,sw,23);
        int toolsX=wide?tx:width-136;
        int toolsY=wide?sourceH/2+15:sourceH/2-17;
        Place(selectArea,toolsX,toolsY,72,34);
        Place(clearFile,toolsX+76,toolsY,52,34);
        int by=wide?top:fileY+sourceH+(tight?7:space);
        int actions=bottom-(tight?40:46),input=actions-(tight?52:61),end=input-(tight?8:12);
        readingBox=new Rectangle(Px(right),Px(by),Px(rw),Px(end-by));
        Place(answerHeading,right+17,by+8,48,34);
        Place(structure,right+65,by+9,Math.Min(150,rw-258),32);
        Place(readFormula,right+Math.Min(219,rw-189),by+9,73,32);
        Place(expand,right+rw-111,by+8,100,34);
        bool metrics=delay.Text.Length>0&&end-by>=152;
        delay.Visible=metrics;Place(delay,right+12,end-30,rw-30,22);
        int textH=Math.Max(40,end-by-(metrics?82:64));
        Place(answer,right+18,by+50,rw-36,textH);
        Place(empty,right+19,by+47,rw-38,textH+4);
        if(math!=null){
            bool changed=math.Width!=answer.Width;
            math.Bounds=answer.Bounds;
            if(changed&&math.Visible){reflow.Stop();reflow.Start();}
        }
        inputBox=new Rectangle(Px(right),Px(input),Px(rw),Px(tight?44:49));
        Place(question,right+18,input+((tight?44:49)-question.PreferredHeight*96/DeviceDpi)/2,rw-116,27);
        Place(send,right+rw-88,input+5,83,(tight?44:49)-10);
        int size=bottom-actions,sm=rw>=488?82:70,extra=rw>=488?76:66;
        int micW=rw-sm*2-extra-114-24;
        ((SoftButton)mic).IconText=micW<98?"":"\uE720";
        Place(mic,right,actions,micW,size);
        Place(replay,right+micW+8,actions,sm,size);
        Place(halt,right+micW+sm+16,actions,sm,size);
        Place(more,right+rw-114-extra,actions,extra,size);
        Place(speak,right+rw-111,actions,111,size);
        shortcuts.Visible=!tight;Place(shortcuts,pad,h-35,w-2*pad,26);
        ResumeLayout(false);Invalidate();
    }
    internal override void PaintLayer(Graphics g,Rectangle area){
        float k=DeviceDpi/96f;
        if(voiceBand.IntersectsWith(area)){
            Hardware.Frost(g,voiceBand,17*k);
            using(var pen=new Pen(Color.FromArgb(48,Color.Black))){
                foreach(var b in new[]{moods,rates})g.DrawLine(pen,b.Left-2*k,b.Top+b.Height*.29f,b.Left-2*k,b.Bottom-b.Height*.29f);
            }
        }
        if(readingBox.IntersectsWith(area)){
            Night.Plate(g,readingBox,12*k,Night.Card,Night.Edge);
            using(var rule=new Pen(Color.FromArgb(43,Color.Black)))g.DrawLine(rule,readingBox.Left+12*k,readingBox.Top+45*k,readingBox.Right-12*k,readingBox.Top+45*k);
        }
        if(inputBox.IntersectsWith(area))Night.Plate(g,inputBox,10*k,Night.Field,question.Focused?Night.Accent:Night.Edge);
    }
    protected override void OnPaint(PaintEventArgs e){
        base.OnPaint(e);
        if(readingBox.Width<=0)return;
        var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
        float k=DeviceDpi/96f;
        Brand.Draw(g,heading.Left-23*k,heading.Top+heading.Height/2f,32*k);
    }
}
}
