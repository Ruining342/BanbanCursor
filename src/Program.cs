using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Diagnostics;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using Timer=System.Windows.Forms.Timer;

sealed partial class Feiling : Overlay {
    static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FeilingCursor4");
    static string settings=Path.Combine(folder,"options.txt");
    static string roleFile=Path.Combine(folder,"role.png");
    bool custom,editing,savedPhoto;
    void Builtin(string key){
        if(key!="atlas"&&key!="star"&&key!="cat0"&&key!="cat1"&&key!="portrait"&&Companions.Index(key)<0)return;
        UseAtlas(null);appearance=key;portraitMode=key=="portrait";custom=false;
    }
    void ChooseRole(){
        if(editing)return;
        editing=true;bool resume=!paused;
        if(resume)Toggle();
        try{
            using(var d=new CharacterPicker()){
                if(d.ShowDialog()!=DialogResult.OK)return;
                using(var b=d.Take()){
                    Character.Store(roleFile,b);
                    UseAtlas(new Bitmap(b));custom=true;savedPhoto=d.IsPhoto;if(savedPhoto)appearance="customPhoto";Save();
                }
            }
        }catch(Exception e){MessageBox.Show("保留当前角色。"+e.Message,"未能导入角色");}
        finally{editing=false;if(resume)Toggle();}
    }
    void RestoreCustom(){
        try{UseAtlas(Character.LoadAtlas(roleFile));custom=true;if(savedPhoto)appearance="customPhoto";}
        catch(Exception){MessageBox.Show("上次的角色文件已丢失或损坏，请重新导入。","伴伴光标");}
    }
    int color=0,units=176;
    string sound="";
    int pointerKind;
    bool paused,soundOn,listenVolume=true,hotkey,rawActive;
    readonly Timer timer=new Timer();
    readonly Stopwatch clock=Stopwatch.StartNew();
    readonly Motion girl=new Motion();
    readonly Volume audio=new Volume();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly ContextMenuStrip menu=new ContextMenuStrip();
    readonly EventWaitHandle open;
    readonly SoundPlayer player=new SoundPlayer();
    long nextPoll,nextMeow;
    Point last;
    string test;
    int ticks,failures;
    ToolStripMenuItem pause,vol,voice;
    ToolStripMenuItem[] sizes=new ToolStripMenuItem[3],skins=new ToolStripMenuItem[2];
    static readonly int[] values={116,176,236};
    void Read(){
        try{
            var a=File.ReadAllLines(settings);
            if(a.Length<5)return;
            color=a[0]=="1"?1:0;
            foreach(var n in values)if(n.ToString()==a[1])units=n;
            savedPhoto=a.Length>9&&a[9]=="True";listenVolume=a[2]=="True";if(a.Length>=6&&a[5]=="True"&&File.Exists(roleFile))RestoreCustom();
            if(a.Length>=7&&a[6]=="True"&&!custom)Builtin("portrait");
            if(a.Length>=8&&!custom)Builtin(a[7]);
            if(a.Length>=9)girl.feel=a[8]=="0"?0:a[8]=="2"?2:1;
            int style;
            if(a.Length>10&&int.TryParse(a[10],out style)&&style>=0&&style<PointerArt.Names.Length)pointerKind=style;
            if(a.Length>11)summon=a[11]=="3"?3:a[11]=="0"?0:2;
            if(IsLocalWave(a[4])){sound=a[4];soundOn=a[3]=="True";}
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    static bool IsLocalWave(string path){
        return path.Length>3&&path[1]==':'&&path.EndsWith(".wav",StringComparison.OrdinalIgnoreCase)&&File.Exists(path);
    }
    void Save(){
        if(test!=null)return;
        try{
            Directory.CreateDirectory(folder);
            File.WriteAllLines(settings,new[]{color.ToString(),units.ToString(),listenVolume.ToString(),soundOn.ToString(),sound,custom.ToString(),portraitMode.ToString(),appearance,girl.feel.ToString(),savedPhoto.ToString(),pointerKind.ToString(),summon.ToString()});
        }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    ToolStripMenuItem Add(ToolStripItemCollection items,string title,Action act){
        var item=new ToolStripMenuItem(title);
        item.Click+=delegate{act();Save();};items.Add(item);return item;
    }
    void ApplyPointer(){
        if(test!=null)return;
        if(paused||pointerKind==3){CursorSession.Off();return;}
        if(!CursorSession.On(pointerKind)){
            pointerKind=3;
            tray.ShowBalloonTip(2600,"已切回系统指针","暂时无法加载指针样式，角色仍会跟随。",ToolTipIcon.Info);
        }
    }
    void InitTray(){
        tray.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Text="伴伴光标  ·  左键暂停，右键设置";
        menu.Font=new Font("Microsoft YaHei UI",10);menu.Padding=new Padding(3,6,3,6);
        menu.Items.Add(new ToolStripMenuItem("伴伴光标   /   1.3"){Enabled=false});
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items,"打开伴伴面板…",QueuePanel);
        var pals=Add(menu.Items,"新伙伴 · 9 位",delegate{});
        var palItems=new ToolStripMenuItem[Companions.Names.Length];
        for(int n=0;n<palItems.Length;n++){
            int i=n;
            palItems[i]=Add(pals.DropDownItems,Companions.Names[i],delegate{Builtin("pal"+i);Preview(11,810);});
            using(var stream=Resource("thumb"+i))
            using(var thumb=new Bitmap(stream))palItems[i].Image=new Bitmap(thumb);
        }
        var choices=new ToolStripMenuItem[5];
        string[] keys={"cat0","cat1","star","atlas","portrait"};
        string[] labels={"团子 · 黑猫","团子 · 橘猫","小猫娘","小猫娘 Cosplay","原照头像"};
        for(int n=0;n<keys.Length;n++){
            int i=n;choices[i]=Add(menu.Items,labels[i],delegate{Builtin(keys[i]);Preview(11,810);});
        }
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items,"自定义角色…",ChooseRole);
        var saved=Add(menu.Items,"使用已保存的角色",RestoreCustom);
        var remove=Add(menu.Items,"删除已保存的角色…",delegate{
            if(MessageBox.Show("删除本机保存的角色副本并恢复小猫娘 Cosplay？不会改动原图片。","伴伴光标",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            try{File.Delete(roleFile);Builtin("atlas");}
            catch(Exception){MessageBox.Show("无法删除本地角色文件。");}
        });
        menu.Items.Add(new ToolStripSeparator());
        pause=Add(menu.Items,"暂停陪伴",Toggle);
        if(hotkey)pause.ShortcutKeyDisplayString="Ctrl+Alt+F8";
        var pointerMenu=Add(menu.Items,"指针样式",delegate{});
        var pointers=new ToolStripMenuItem[PointerArt.Names.Length];
        for(int j=0;j<pointers.Length;j++){
            int i=j;
            pointers[i]=Add(pointerMenu.DropDownItems,PointerArt.Names[i],delegate{pointerKind=i;ApplyPointer();});
            if(i<3)pointers[i].Image=PointerArt.Make(i,32);
        }
        var skin=Add(menu.Items,"互动特效",delegate{});
        for(int j=0;j<2;j++){
            int i=j;skins[i]=Add(skin.DropDownItems,new[]{"星光","简洁"}[i],delegate{color=i;Preview(13,650);});
        }
        var feel=Add(menu.Items,"跟随手感",delegate{});
        var modes=new ToolStripMenuItem[3];
        for(int n=0;n<3;n++){int i=n;modes[i]=Add(feel.DropDownItems,new[]{"紧跟","灵动","柔和"}[i],delegate{girl.feel=i;});}
        var size=Add(menu.Items,"大小",delegate{});
        for(int j=0;j<3;j++){
            int i=j;sizes[i]=Add(size.DropDownItems,new[]{"小巧","标准","大号"}[i],delegate{units=values[i];Preview(12,1500);});
        }
        var play=Add(menu.Items,"动作预览",delegate{});
        int[] rows={6,13,12,8,9,11,10,23,7};
        for(int j=0;j<rows.Length;j++){
            int row=rows[j];Add(play.DropDownItems,new[]{"俯身点按","跳起来","伸懒腰","推物件","晕乎乎","打招呼","打个盹","等一等","转一圈"}[j],delegate{
                Preview(row,row==10?3600:row==6?500:row==11?1100:row==7?640:row==12?2400:1250);if(row==11)Meow();
            });
        }
        menu.Items.Add(new ToolStripSeparator());
        vol=Add(menu.Items,"调音量时回应",delegate{listenVolume=!listenVolume;});
        voice=Add(menu.Items,"播放互动音效",delegate{if(sound=="")Choose();else{soundOn=!soundOn;if(soundOn)Meow();}});
        Add(menu.Items,"选择本地互动音效…",Choose);
        menu.Items.Add(new ToolStripSeparator());
        Add(menu.Items,"退出伴伴光标",Close);
        menu.Opening+=delegate{
            int selected=Companions.Index(appearance);
            pals.Text=selected<0?"新伙伴 · 9 位":"新伙伴 · "+Companions.Names[selected];
            for(int i=0;i<palItems.Length;i++)palItems[i].Checked=i==selected;
            saved.Enabled=remove.Enabled=File.Exists(roleFile);saved.Checked=custom;for(int i=0;i<keys.Length;i++)choices[i].Checked=!custom&&appearance==keys[i];
            for(int i=0;i<3;i++)modes[i].Checked=girl.feel==i;
            pause.Text=paused?"继续陪伴":"暂停陪伴";
            for(int j=0;j<pointers.Length;j++)pointers[j].Checked=pointerKind==j;
            vol.Checked=listenVolume;voice.Checked=soundOn;
            for(int i=0;i<3;i++)sizes[i].Checked=units==values[i];
            for(int i=0;i<2;i++)skins[i].Checked=color==i;
        };
        tray.ContextMenuStrip=menu;
        tray.MouseClick+=delegate(object sender,MouseEventArgs e){if(e.Button==MouseButtons.Left)Toggle();};
        tray.Visible=true;
        tray.ShowBalloonTip(3000,"伴伴来啦",rawActive&&summon>0?(summon==3?"连按三次右键打开面板。":"双击右键打开面板。")+"也可右键托盘图标。":"右键托盘头像可打开面板。",ToolTipIcon.Info);
    }
    void Choose(){
        using(var d=new OpenFileDialog{Title="选择短音效（本地 PCM WAV）",Filter="WAV 音效|*.wav",RestoreDirectory=true}){
            if(d.ShowDialog()==DialogResult.OK&&IsLocalWave(d.FileName)){
                sound=d.FileName;soundOn=true;Meow();
            }
        }
    }
    void Meow(){
        if(!soundOn||sound=="")return;
        try{
            if(player.SoundLocation!=sound){player.SoundLocation=sound;player.Load();}
            player.Play();
        }catch(Exception){soundOn=false;sound="";tray.ShowBalloonTip(3000,"无法播放","请重新选择本地 PCM WAV 音效。",ToolTipIcon.Warning);}
    }
    void Preview(int row,int duration){
        if(paused)Toggle();girl.Play(row,clock.ElapsedMilliseconds,duration);
    }
    void Toggle(){
        paused=!paused;
        if(paused){contact.End();CursorSession.Off();Hide();player.Stop();timer.Interval=150;}
        else{
            Point p;if(!GetCursorPos(out p))p=last;
            girl.Reset(p,clock.ElapsedMilliseconds);ApplyPointer();
            if(!editing){TrackScreen(p);DrawAt(p,girl,color,units,true);Show();}timer.Interval=16;
        }
        tray.Text=paused?"伴伴已暂停  ·  左键继续，右键设置":"伴伴光标  ·  左键暂停，右键设置";
    }
    protected override void Shortcut(){if(test==null&&!editing)Toggle();}
    protected override bool TrackGesture{get{return gesture.Tracking;}}
    protected override void MouseTravel(Point p){gesture.Moved(p);}
    protected override void Input(int f,Point pt){
        if(test!=null||editing||pendingPanel)return;
        if(CheckPanelGesture(f,pt,clock.ElapsedMilliseconds)||paused)return;
        if(menu.Visible){if((f&2)!=0){girl.Button(0,false,pt,clock.ElapsedMilliseconds);contact.End();}return;}
        long now=clock.ElapsedMilliseconds;
        if((f&1)!=0){TrackScreen(pt);girl.Button(0,true,pt,now);contact.Begin(pt,dpi);}
        if((f&2)!=0){girl.Button(0,false,pt,now);contact.End();}
        if((f&4)!=0)girl.Button(1,true,pt,now);
        if((f&16)!=0)girl.Button(2,true,pt,now);
        if((f&0xc00)!=0&&girl.row!=7)girl.Play(7,now,575,(f&0x800)!=0);
        timer.Interval=16;
    }
    void Tick(object sender,EventArgs e){
        if(!editing&&open!=null&&open.WaitOne(0)){
            QueuePanel();return;
        }
        if(paused||editing||pendingPanel)return;
        Point p;if(!GetCursorPos(out p)){
            if(test!=null){File.WriteAllText(test,"cursor unavailable");Close();}return;
        }
        long now=clock.ElapsedMilliseconds;
        if(test!=null){p=new Point(250+ticks*3,180);if(ticks==8)girl.Play(6,now,340);if(ticks==17)color=1;}
        TrackScreen(p);
        if(listenVolume&&now>=nextPoll){
            nextPoll=now+175;
            if(audio.Poll(now)&&now>=nextMeow){girl.Play(11,now,820);nextMeow=now+1800;Meow();}
        }
        girl.Update(p,now,dpi);
        if(!DrawAt(girl.Position,girl,color,units,false))failures++;
        int interval=p==last&&girl.row==10?45:girl.Dragging||girl.feel==0?8:12;
        if(timer.Interval!=interval)timer.Interval=interval;
        last=p;
        if(test!=null&&++ticks==32){
            File.WriteAllText(test,"ticks="+ticks+" raw="+rawActive+" volume="+audio.Enabled+" drawErrors="+failures+" changes="+girl.changes+" scale="+dpi+" overlay="+Visible);
            Close();
        }
    }
    public Feiling(EventWaitHandle requested,string testFile){
        open=requested;test=testFile;
        if(test==null){Builtin("pal0");Read();}
        Text="伴伴光标";ShowInTaskbar=false;FormBorderStyle=FormBorderStyle.None;
        TopMost=true;StartPosition=FormStartPosition.Manual;Bounds=new Rectangle(-8000,-8000,1,1);
        AutoScaleMode=AutoScaleMode.None;
        timer.Interval=16;timer.Tick+=Tick;
    }
    protected override void OnShown(EventArgs e){
        base.OnShown(e);
        rawActive=Listen();
        if(test==null){hotkey=RegisterHotKey(Handle,1,0x4003,0x77);InitTray();ApplyPointer();}
        GetCursorPos(out last);girl.Reset(last,clock.ElapsedMilliseconds);
        girl.Play(11,clock.ElapsedMilliseconds,780);
        timer.Start();
    }
    protected override void OnFormClosed(FormClosedEventArgs e){
        if(panel!=null)panel.Dispose();
        CursorSession.Off();timer.Stop();timer.Dispose();
        if(hotkey)UnregisterHotKey(Handle,1);
        tray.Visible=false;tray.Dispose();menu.Dispose();audio.Dispose();player.Dispose();
        base.OnFormClosed(e);
    }
    [DllImport("user32.dll")]static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")]static extern bool SetProcessDPIAware();
    [STAThread] static void Main(string[] args){
        try{SetProcessDpiAwarenessContext((IntPtr)(-4));}catch(EntryPointNotFoundException){SetProcessDPIAware();}
        if(args.Length==3&&args[0]=="--dot-guard"){CursorSession.Guard(args[1],args[2]);return;}
        if(args.Length==1&&args[0]=="--restore"){CursorSession.Restore();return;}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        if(args.Length==2&&args[0]=="--smoke"){
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
            try{Application.Run(new Feiling(null,args[1]));}catch(Exception e){File.WriteAllText(args[1],e.ToString());}
            return;
        }
        bool first;
        using(var instance=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\Feiling.Cursor.v4",out first)){
            if(!first){instance.Set();return;}
            Application.Run(new Feiling(instance,null));
        }
    }
}

// Override the standard arrow and link hand only during an active session.
// An independent process holds a handle to the owner and reloads the scheme on exit.
static partial class CursorSession {
    [StructLayout(LayoutKind.Sequential)] struct Info {
        public int icon,hotX,hotY;
        public IntPtr mask,color;
    }
    [StructLayout(LayoutKind.Sequential)] struct Dib {
        public int header,width,height;
        public ushort planes,bpp;
        public int compression,size,xres,yres,used,important;
    }
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref Dib dib,uint usage,out IntPtr bits,IntPtr section,uint offset);
    [DllImport("gdi32.dll")] static extern IntPtr CreateBitmap(int width,int height,uint planes,uint bpp,byte[] bits);
    [DllImport("user32.dll")] static extern IntPtr CreateIconIndirect(ref Info data);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
#if !SESSION_TEST
    [DllImport("user32.dll")] static extern bool SetSystemCursor(IntPtr ptr,uint type);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint what,uint a,IntPtr arg,uint f);
#endif
    public static bool Active {get;private set;}
    static Process helper;
    static EventWaitHandle cancel;
    public static bool Restore(){
        for(int n=0;n<3;n++){
            if(SystemParametersInfo(0x57,0,IntPtr.Zero,0))return true;
            Thread.Sleep(40);
        }
        return false;
    }
    public static void Guard(string id,string token){
        try{
            using(var owner=Process.GetProcessById(int.Parse(id)))
            using(var done=EventWaitHandle.OpenExisting(token+"D"))
            using(var ready=EventWaitHandle.OpenExisting(token+"R")){
                if(owner.HasExited)return;
                ready.Set();
                while(!done.WaitOne(0)){
                    if(owner.WaitForExit(250)){if(!done.WaitOne(0))Restore();break;}
                }
            }
        }catch(Exception){}
    }
    public static void Off(){
        if(Active&&!Restore())return; // Leave the helper armed to retry when the owner exits.
        Active=false;
        if(cancel!=null){cancel.Set();cancel.Dispose();cancel=null;}
        if(helper!=null){helper.Dispose();helper=null;}
    }
    // Use a 32-bit top-down DIB. GetHicon can lose semi-transparent edges on some systems.
    internal static IntPtr Create(int style){
        var header=new Dib{header=40,width=32,height=-32,planes=1,bpp=32};
        IntPtr bits,mask=IntPtr.Zero,color=CreateDIBSection(IntPtr.Zero,ref header,0,out bits,IntPtr.Zero,0);
        if(color==IntPtr.Zero)return IntPtr.Zero;
        try{
            byte[] pixels=new byte[4096],clear=new byte[128];
            using(var b=PointerArt.Make(style,32)){
                for(int y=0;y<32;y++)for(int x=0;x<32;x++){
                    Color c=b.GetPixel(x,y);
                    int offset=(y*32+x)*4;
                    pixels[offset]=(byte)((c.B*c.A+127)/255);
                    pixels[offset+1]=(byte)((c.G*c.A+127)/255);
                    pixels[offset+2]=(byte)((c.R*c.A+127)/255);
                    pixels[offset+3]=c.A;
                    if(c.A==0)clear[y*4+x/8]|=(byte)(128>>(x%8));
                }
            }
            Marshal.Copy(pixels,0,bits,pixels.Length);
            mask=CreateBitmap(32,32,1,1,clear);
            if(mask==IntPtr.Zero)return IntPtr.Zero;
            var info=new Info{hotX=16,hotY=16,color=color,mask=mask};
            return CreateIconIndirect(ref info);
        }finally{
            if(mask!=IntPtr.Zero)DeleteObject(mask);
            DeleteObject(color);
        }
    }
    public static bool On(int style){
        try{
            if(!Active||helper==null||helper.HasExited){
                Off();
                if(Active)return false;
                string token="Local\\FeilingDot"+Guid.NewGuid().ToString("N");
                cancel=new EventWaitHandle(false,EventResetMode.ManualReset,token+"D");
                using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,token+"R")){
                    helper=Process.Start(new ProcessStartInfo(Application.ExecutablePath,
                          "--dot-guard "+Process.GetCurrentProcess().Id+" "+token){UseShellExecute=false,CreateNoWindow=true});
                    if(!ready.WaitOne(2400)||helper.HasExited){Off();return false;}
                }
            }
            foreach(uint id in new uint[]{32512,32649}){
                // SetSystemCursor takes ownership. Never share one handle across cursor slots.
                IntPtr cursor=Create(style);
                if(cursor==IntPtr.Zero||!SetSystemCursor(cursor,id)){Off();return false;}
                Active=true;
            }
        }catch(Exception){Off();return false;}
        return Active;
    }
}
