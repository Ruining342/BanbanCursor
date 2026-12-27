using System;
using System.Drawing;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.Threading;
using System.IO;
// In the test binary the two system-wide APIs are absent. Use real icons and processes.
static partial class CursorSession {
    public static int restores,slots;
    public static bool failHand;
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
    static bool SetSystemCursor(IntPtr h,uint slot){
        DestroyCursor(h);
        if(slot==32512){slots|=1;return true;}
        if(slot==32649&&!failHand){slots|=2;return true;}
        return false;
    }
    static bool SystemParametersInfo(uint what,uint arg,IntPtr p,uint flags){
        if(what!=0x57)throw new Exception("unexpected setting");
        restores++;slots=0;
        string signal=Environment.GetEnvironmentVariable("FEILING_TEST_EVENT");
        if(signal!=null)using(var e=EventWaitHandle.OpenExisting(signal))e.Set();
        return true;
    }
}
class Tests {
    static int count;
    static void Check(bool cond,string msg){
        if(!cond)throw new Exception("Failed: "+msg);
        count++;
    }
    static void Model(){
        foreach(int feel in new[]{0,1,2}){
            var u=new Motion();u.feel=feel;var pt=new Point(200,300);u.Reset(pt,1000);
            u.Update(new Point(1000,300),1016,1);
            Check(1000-u.Position.X<=new[]{16,43,90}[feel],"bounded lag");
            u.Reset(pt,2000);u.Button(0,true,pt,2000);
            for(int j=0;j<80;j++){
                var target=new Point(200+10*(j<40?j+1:79-j),300+j);
                u.Update(target,2016+16*j,1);
                Check(u.row==8&&u.Position==target&&u.flip==(j>=40),"drag follows object both ways");
            }
            u.Button(0,false,pt,3330);u.Update(pt,3335,1);Check(u.row!=8,"drop exits push");
            u.Button(0,true,pt,4000);u.Button(0,false,pt,4060);u.Button(0,true,pt,4180);u.Update(pt,4190,1);Check(u.row==13,"double tap");
        }
        foreach(int size in new[]{116,176,236,354,448})foreach(bool reverse in new[]{true,false}){
            var b=new Rectangle(830,550,48,48);bool side=reverse;
            var q=DragContact.Place(b,new Rectangle(0,0,1920,1080),size,220,75,ref side);
            Check(side==reverse&&q.X+(side?size-size*220/256:size*220/256)==(side?b.Right:b.Left)&&q.Y+size*75/256==574,"hand on object");
        }
        var m=new Motion();Point p=new Point(400,300);
        m.Reset(p,0);m.Update(p,50,1);Check(m.row==0,"idle");
        m.Update(p,6600,1);Check(m.row==19,"sit");m.Update(p,7300,1);Check(m.row==20,"lower");
        m.Update(p,15100,1);Check(m.row==10,"nap");
        p.X+=4;m.Update(p,15116,1);Check(m.row==21,"wake");
        p.X-=40;m.Update(p,15132,1);Check(m.row==16&&m.flip,"left run");Check(m.Position.X>p.X,"follow inertia");
        m.Button(0,true,p,15166);m.Update(p,15182,1);Check(m.row==6&&!m.flip,"left paw");
        p.X-=9;m.Update(p,15202,1);Check(m.row==8,"drag");
        m.Button(0,false,p,15210);m.Button(1,true,p,15230);m.Update(p,15231,1);Check(m.row==6&&m.flip,"right paw");
        m.Button(2,true,p,15802);m.Update(p,15900,1);Check(m.row==13,"both paws");
        m.Reset(p,16000);
        for(int i=0;i<6;i++){p.X+=i%2==0?35:-35;m.Update(p,16020+i*65,1);}
        Check(m.row==9,"shake");
        foreach(int n in new[]{1,2,3,4,5}){
            m.Reset(p,0);double angle=(n-1)*Math.PI/4;
            p.X+=(int)Math.Round(Math.Sin(angle)*6);p.Y+=(int)Math.Round(Math.Cos(angle)*6);
            m.Update(p,16,1);Check(m.row==n,"heading");
        }
        for(int row=0;row<24;row++)for(int frame=0;frame<24;frame++){
            Pose v=Pose.At(row,frame);Check(v.id>=0&&v.id<48,"valid exposure");
        }
        foreach(var screen in new[]{new Rectangle(0,0,1920,1080),new Rectangle(-2560,-790,2560,1440)}){
            foreach(int w in new[]{92,132,165,182,198,273,364}){
                foreach(int x in new[]{screen.Left,screen.Right-1,screen.Left+500})
                foreach(int y in new[]{screen.Top,screen.Bottom-1,screen.Top+450}){
                    var q=Overlay.Place(new Point(x,y),w,screen);
                    Check(q.X+.06*w>=screen.Left&&q.Y+.10*w>=screen.Top&&q.X+.94*w<=screen.Right+1&&q.Y+.90*w<=screen.Bottom+1,"bounds");
                }
            }
        }
    }
    const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Instance;
    static object Field(object win,string name){return win.GetType().GetField(name,Flags).GetValue(win);}
    static void Roles(){
        using(var b=Character.Read("art/小猫娘Cosplay-全身.png")){
            using(var built=Character.Build(b,1,1,.5,.5)){
                Character.Check(built,true);
                Check(built.Width==2048&&built.Height==1536,"single export size");
                var actual=Path.GetFullPath("build/local-roundtrip.png");
                Character.Store(actual,built);
                Character.Store(actual,built);
                using(var reloaded=Character.LoadAtlas(actual)){
                    Check(reloaded.GetPixel(128,128).A>150,"reimport");
                }
            }
            using(var badge=Character.Build(b,0,2,.5,.25)){
                Check(badge.GetPixel(128,128).A>128&&badge.GetPixel(1,1).A==0,"portrait crop");
                Character.Check(badge,true);
            }
            bool bad=false;try{Character.Check(b,true);}catch(InvalidDataException){bad=true;}
            Check(bad,"wrong dimensions");
        }
        using(var b=new Bitmap(2048,1536)){
            bool bad=false;try{Character.Check(b,true);}catch(InvalidDataException){bad=true;}Check(bad,"invisible");
            using(var g=Graphics.FromImage(b))g.Clear(Color.White);
            bad=false;try{Character.Check(b,false);}catch(InvalidDataException){bad=true;}Check(bad,"opaque");
        }
        using(var kit=Character.LoadAtlas("build/atlas.png")){
            using(var g=Graphics.FromImage(kit)){g.CompositingMode=System.Drawing.Drawing2D.CompositingMode.SourceCopy;g.FillRectangle(Brushes.Transparent,512,768,256,256);}
            bool bad=false;try{Character.Check(kit,true);}catch(InvalidDataException ex){bad=ex.Message.Contains("第 4 行第 3 列");}Check(bad,"specific frame error");
        }
        if(File.Exists("build/我的光标角色.png")){
            using(var fromWeb=Character.LoadAtlas("build/我的光标角色.png"))
            using(var screen=new Bitmap(224,224))
            using(var g=Graphics.FromImage(screen)){
                var m=new Motion();
                for(int i=0;i<24;i++){
                    m.row=i;m.frame=5;Overlay.PaintFrame(g,fromWeb,224,0,m);
                    Check(screen.GetPixel(112,120).A>100,"web to desktop");
                }
            }
        }
        using(var dlg=new CharacterPicker()){
            dlg.StartPosition=FormStartPosition.Manual;dlg.Location=new Point(-4000,-4000);dlg.ShowInTaskbar=false;dlg.Show();Application.DoEvents();
            var kind=(ComboBox)Field(dlg,"mode");
            kind.SelectedIndex=1;
            dlg.GetType().GetField("input",Flags).SetValue(dlg,Character.Read("art/小猫娘Cosplay-全身.png"));
            dlg.GetType().GetMethod("Rebuild",Flags).Invoke(dlg,null);
            Check(((Button)Field(dlg,"apply")).Enabled,"native import preview");
            using(var pic=new Bitmap(dlg.Width,dlg.Height)){dlg.DrawToBitmap(pic,new Rectangle(0,0,pic.Width,pic.Height));pic.Save("build/dialog.png",System.Drawing.Imaging.ImageFormat.Png);}
        }
    }
    [StructLayout(LayoutKind.Sequential)] struct NativeInfo {
        public int icon,hotX,hotY;
        public IntPtr mask,color;
    }
    [DllImport("user32.dll")] static extern bool GetIconInfo(IntPtr h,out NativeInfo data);
    [DllImport("user32.dll")] static extern bool DrawIconEx(IntPtr dc,int x,int y,IntPtr cursor,int w,int h,uint index,IntPtr brush,uint flags);
    [DllImport("user32.dll")] static extern bool DestroyCursor(IntPtr h);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr h);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,int[] header,uint usage,out IntPtr bits,IntPtr section,uint offset);
    static void CursorImages(){
        IntPtr dc=CreateCompatibleDC(IntPtr.Zero),bits;
        var handle=CreateDIBSection(dc,new[]{40,144,-96,1|(32<<16),0,0,0,0,0,0},0,out bits,IntPtr.Zero,0);
        var prev=SelectObject(dc,handle);
        try{
            using(var b=new Bitmap(144,96,144*4,System.Drawing.Imaging.PixelFormat.Format32bppRgb,bits)){
                using(var g=Graphics.FromImage(b)){
                    g.Clear(Color.White);
                    using(var brush=new SolidBrush(Color.FromArgb(40,35,56)))g.FillRectangle(brush,0,48,144,48);
                }
                for(int kind=0;kind<3;kind++){
                    var cursor=CursorSession.Create(kind);
                    Check(cursor!=IntPtr.Zero,"create native cursor");
                    try{
                        NativeInfo info;
                        Check(GetIconInfo(cursor,out info),"cursor info");
                        DeleteObject(info.color);DeleteObject(info.mask);
                        Check(info.icon==0&&info.hotX==16&&info.hotY==16,"cursor hotspot");
                        for(int row=0;row<2;row++)Check(DrawIconEx(dc,8+48*kind,8+48*row,cursor,32,32,0,IntPtr.Zero,3),"draw native");
                    }finally{DestroyCursor(cursor);}
                }
                for(int i=0;i<3;i++)for(int y=24;y<96;y+=48){
                    int x=24+i*48;
                    Color center=b.GetPixel(x,y),bg=b.GetPixel(0,y);
                    Check(center.ToArgb()!=bg.ToArgb()&&center.G<90,"center dot");
                    Check(b.GetPixel(x-16,y-16).ToArgb()==bg.ToArgb(),"clear edges");
                    Check(b.GetPixel(x-2,y).G>135,"light center rim");
                }
                Check(b.GetPixel(20,24).G>b.GetPixel(20,72).G+75,"lens transmission");
                b.Save("build/native-pointers.png",System.Drawing.Imaging.ImageFormat.Png);
            }
        }finally{SelectObject(dc,prev);DeleteObject(handle);DeleteDC(dc);}
    }
    static void TestSessions(){
        Check(CursorSession.On(0)&&CursorSession.slots==3,"replace arrow and link only");
        Check(CursorSession.On(2)&&CursorSession.restores==0,"switch without flicker");
        CursorSession.Off();CursorSession.Off();
        Check(!CursorSession.Active&&CursorSession.restores==1&&CursorSession.slots==0,"pause and release once");
        CursorSession.failHand=true;
        Check(!CursorSession.On(1)&&!CursorSession.Active&&CursorSession.restores==2&&CursorSession.slots==0,"rollback partial replacement");
        CursorSession.failHand=false;
        string token="FeilingTest"+Guid.NewGuid().ToString("N");
        using(var flag=new EventWaitHandle(false,EventResetMode.ManualReset,token)){
            var info=new System.Diagnostics.ProcessStartInfo(Application.ExecutablePath,"--simulate-exit"){UseShellExecute=false,CreateNoWindow=true};
            info.EnvironmentVariables["FEILING_TEST_EVENT"]=token;
            using(var child=System.Diagnostics.Process.Start(info)){
                Check(child.WaitForExit(5500)&&child.ExitCode==0,"simulated owner exit");
                Check(flag.WaitOne(3500),"helper requested restore");
            }
        }
    }
    static void CapturePanel(System.Windows.Window view,string name){
        view.UpdateLayout();
        var frame=new System.Windows.Media.Imaging.RenderTargetBitmap(828,1084,192,192,System.Windows.Media.PixelFormats.Pbgra32);
        frame.Render((System.Windows.Media.Visual)view.Content);
        var enc=new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(frame));
        using(var stream=File.Create("build/"+name+".png"))enc.Save(stream);
    }
    static void PanelTests(Feiling win){
        var seq=new RightSequence();
        var p=new Point(120,250);
        Check(!seq.Feed(4,p,0,2,450,7)&&!seq.Feed(8,p,30,2,450,7),"single click");
        Check(!seq.Feed(4,p,120,2,450,7)&&seq.Feed(8,p,160,2,450,7),"double");
        for(int n=0;n<3;n++){seq.Feed(4,p,1000+n*130,3,450,7);Check(seq.Feed(8,p,1060+n*130,3,450,7)==(n==2),"triple");}
        seq.Feed(4,p,2000,2,450,7);seq.Moved(new Point(200,250));seq.Feed(8,p,2030,2,450,7);
        seq.Feed(4,p,2120,2,450,7);Check(!seq.Feed(8,p,2160,2,450,7),"drag");
        seq.Feed(1,p,2180,2,450,7);seq.Feed(4,p,2200,2,450,7);Check(!seq.Feed(8,p,2220,2,450,7),"mixed buttons");
        seq.Feed(4,p,2350,2,450,7);Check(!seq.Feed(8,p,3290,2,450,7),"long press");
        for(int n=0;n<5;n++)Check(!seq.Feed(12,p,4000+90*n,0,450,7),"disabled");
        foreach(double scale in new[]{1,1.5,2.5})foreach(var rect in new[]{new Rectangle(-1366,-900,1366,900),new Rectangle(0,0,1024,536)})
            foreach(var pt in new[]{rect.Location,new Point(rect.Right-1,rect.Bottom-1)})Check(rect.Contains(Feiling.QuickPanel.Bounds(pt,rect,scale)),"panel bounds");
        win.GetType().GetMethod("Builtin",Flags).Invoke(win,new object[]{"pal0"});
        win.GetType().GetField("rawActive",Flags).SetValue(win,true);
        var panel=new Feiling.QuickPanel(win);
        var view=panel.win;
        view.Left=-11000;view.Top=-11000;view.ShowActivated=false;view.Show();
        var grid=(System.Windows.Controls.Primitives.UniformGrid)view.FindName("roles");
        Check(grid.Children.Count==15,"14 tiles plus upload");
        CapturePanel(view,"partner-panel");
        Action<System.Windows.UIElement> choose=b=>b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
        choose(grid.Children[6]);Check((string)Field(win,"appearance")=="pal6","choose actor");
        choose(grid.Children[12]);Check((string)Field(win,"appearance")=="atlas","cosplay actor");
        choose((System.Windows.UIElement)view.FindName("prefsTab"));
        var prefs=(System.Windows.Controls.StackPanel)view.FindName("prefs");
        Check(prefs.Children.Count==7&&prefs.IsVisible,"settings visible");
        var buttons=(System.Windows.Controls.Primitives.UniformGrid)((System.Windows.Controls.Border)((System.Windows.Controls.Grid)prefs.Children[0]).Children[1]).Child;
        choose(buttons.Children[1]);Check((int)Field(win,"summon")==3,"change gesture");
        CapturePanel(view,"partner-settings");
        view.Hide();
        for(int i=0;i<2;i++){
            bool pressed=false;
            var close=new System.Windows.Threading.DispatcherTimer();
            close.Interval=TimeSpan.FromMilliseconds(120);
            close.Tick+=delegate{close.Stop();pressed=true;choose((System.Windows.UIElement)view.FindName(i==0?"done":"customize"));};
            close.Start();
            Check(panel.ShowAt(p)==(i==1)&&pressed,"reopen quick panel "+i);
        }
        panel.Dispose();
        var feed=win.GetType().GetMethod("CheckPanelGesture",Flags);
        Func<int,long,bool> send=(flags,now)=>(bool)feed.Invoke(win,new object[]{flags,p,now});
        Check(!send(4,100)&&!send(8,150)&&!send(4,210)&&!send(8,250)&&!send(4,310)&&send(8,360),"configured triple right sequence posts panel");
        bool opened=false;
        var dismiss=new System.Windows.Threading.DispatcherTimer();
        dismiss.Interval=TimeSpan.FromMilliseconds(160);
        dismiss.Tick+=delegate{
            var current=(Feiling.QuickPanel)Field(win,"panel");
            if(current==null||!current.win.IsVisible)return;
            opened=true;dismiss.Stop();
            choose((System.Windows.UIElement)current.win.FindName("done"));
        };
        dismiss.Start();Application.DoEvents();
        Check(opened&&win.Visible&&!(bool)Field(win,"editing"),"gesture opens and returns to overlay");
    }
    [STAThread] static void Main(string[] args){
        if(args.Length==3&&args[0]=="--dot-guard"){CursorSession.Guard(args[1],args[2]);return;}
        if(args.Length==1&&args[0]=="--simulate-exit"){Environment.ExitCode=CursorSession.On(1)?0:1;return;}
        AppDomain.CurrentDomain.UnhandledException+=delegate(object sender,UnhandledExceptionEventArgs e){
            var error=e.ExceptionObject as Exception;
            while(error!=null){Console.WriteLine(error.GetType().Name+" "+error.Message);var frames=new System.Diagnostics.StackTrace(error,false).GetFrames();if(frames!=null)foreach(var frame in frames)Console.WriteLine(frame.GetMethod().Name);error=error.InnerException;}
        };
        TestSessions();
        CursorImages();
        Model();
        Application.EnableVisualStyles();Roles();
        using(var win=new Feiling(null,Path.GetFullPath("build/test.txt"))){
            win.Show();
            // Manual ticks drive this suite. Prevent modal dispatch from advancing the 32-tick smoke timer.
            ((System.Windows.Forms.Timer)Field(win,"timer")).Stop();
            var type=win.GetType();
            type.GetMethod("InitTray",Flags).Invoke(win,null);
            var tray=(NotifyIcon)Field(win,"tray");
            Check(tray.Visible&&tray.Icon!=null,"tray");
            Check(tray.ContextMenuStrip.Items.Count>=10,"menu");
            foreach(ToolStripItem item in tray.ContextMenuStrip.Items)if(item.Text=="原照头像")item.PerformClick();
            Check((bool)Field(win,"portraitMode"),"portrait shortcut");
            type.GetMethod("Tick",Flags).Invoke(win,new object[]{win,EventArgs.Empty});
            foreach(ToolStripItem item in tray.ContextMenuStrip.Items)if(item.Text=="小猫娘 Cosplay")item.PerformClick();
            Check(!(bool)Field(win,"portraitMode"),"full body shortcut");
            foreach(var key in new[]{"cat0","cat1","star","atlas","portrait"}){
                type.GetMethod("Builtin",Flags).Invoke(win,new object[]{key});
                type.GetMethod("Tick",Flags).Invoke(win,new object[]{win,EventArgs.Empty});
                Check((string)Field(win,"appearance")==key,"loaded "+key);
            }
            PanelTests(win);
            int hits=0;
            foreach(ToolStripItem item in tray.ContextMenuStrip.Items)if(item.Text.StartsWith("新伙伴")){
                foreach(ToolStripItem tile in ((ToolStripMenuItem)item).DropDownItems){
                    tile.PerformClick();
                    type.GetMethod("Tick",Flags).Invoke(win,new object[]{win,EventArgs.Empty});
                    Check((string)Field(win,"appearance")=="pal"+hits,"native pal "+hits);
                    using(var stream=typeof(Tests).Assembly.GetManifestResourceStream("pal"+hits))
                    using(var sprite=new Bitmap(stream)){
                        var hand=Companions.Hand(hits);bool covered=false;
                        for(int y=-6;y<=6;y++)for(int x=-6;x<=6;x++)if(sprite.GetPixel(512+hand.X+x,512+hand.Y+y).A>130)covered=true;
                        Check(covered,"hand contact "+hits);
                        for(int f=0;f<16;f++){
                            int countPixels=0;
                            for(int y=0;y<256;y+=6)for(int x=0;x<256;x+=6)if(sprite.GetPixel(f%4*256+x,f/4*256+y).A>160)countPixels++;
                            Check(countPixels>65&&countPixels<1380,"full sprite "+hits+"/"+f);
                        }
                    }
                    using(var atlas=Character.Read("发布/角色图库/"+Companions.Names[hits]+"-48格.png"))Character.Check(atlas,true);
                    using(var body=Character.Read("发布/角色图库/"+Companions.Names[hits]+"-全身.png"))Character.Check(body,false);
                    hits++;
                }
            }
            Check(hits==9,"nine new roles");
            Check((int)Field(win,"pointerKind")==0,"default lens");
            foreach(ToolStripItem item in tray.ContextMenuStrip.Items)if(item.Text=="指针样式"){
                var styles=((ToolStripMenuItem)item).DropDownItems;
                Check(styles.Count==4,"cursor choices");
                foreach(int kind in new[]{1,2,3,0}){
                    styles[kind].PerformClick();
                    Check((int)Field(win,"pointerKind")==kind&&!CursorSession.Active,"change style in test without altering OS");
                }
            }
            var pause=(ToolStripMenuItem)Field(win,"pause");
            pause.PerformClick();Check(!win.Visible,"hide");
            pause.PerformClick();Check(win.Visible,"resume");
            ((ToolStripMenuItem[])Field(win,"sizes"))[2].PerformClick();
            ((ToolStripMenuItem[])Field(win,"skins"))[1].PerformClick();
            Check((int)Field(win,"units")==236&&(int)Field(win,"color")==1,"customize");
            win.Close();Check(!tray.Visible,"close");
        }
        Console.WriteLine("PASS "+count);
    }
}
