using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Automation;
using P=System.Drawing.Point;
using WF=System.Windows.Forms;

// Counts completed clicks. Movement outside the tolerance cancels even if the mouse returns.
sealed class RightSequence {
    int clicks;
    long since,blockedUntil;
    P origin;
    public bool Down {get;private set;}
    public bool Tracking { get {return Down||clicks>0;} }
    int radius;
    bool Far(P p){return Math.Abs(p.X-origin.X)>radius||Math.Abs(p.Y-origin.Y)>radius;}
    public void Cancel(){clicks=0;Down=false;}
    public void Moved(P p){if(Tracking&&Far(p))Cancel();}
    public bool Feed(int flags,P p,long now,int needed,int interval,int tolerance){
        if(needed<2||now<blockedUntil||(flags&~12)!=0){Cancel();return false;}
        if((flags&4)!=0){
            if(Down||now-since>interval||Far(p))Cancel();
            if(clicks==0){origin=p;radius=tolerance;}
            Down=true;since=now;
        }
        if((flags&8)==0||!Down)return false;
        Down=false;
        if(now-since>Math.Min(340,interval)||Far(p)){Cancel();return false;}
        if(++clicks<needed)return false;
        Cancel();blockedUntil=now+460;return true;
    }
}

sealed partial class Feiling {
    readonly RightSequence gesture=new RightSequence();
    int summon=2;
    bool pendingPanel;
    QuickPanel panel;
    bool CheckPanelGesture(int f,P pt,long now){
        if(editing||pendingPanel||menu.Visible||girl.Dragging||summon==0){
            gesture.Cancel();return false;
        }
        if(!gesture.Feed(f,pt,now,summon,Math.Max(280,Math.Min(550,WF.SystemInformation.DoubleClickTime)),Math.Max(6,(int)(7*dpi))))return false;
        QueuePanel();return true;
    }
    void QueuePanel(){
        if(pendingPanel||editing||IsDisposed||Disposing)return;
        pendingPanel=true;gesture.Cancel();
        BeginInvoke((Action)delegate{
            pendingPanel=false;
            if(!IsDisposed&&!editing)OpenGallery();
        });
    }
    void OpenGallery(){
        if(editing||IsDisposed)return;
        gesture.Cancel();editing=true;
        contact.End();girl.Reset(WF.Cursor.Position,clock.ElapsedMilliseconds);
        bool upload=false;
        if(!paused)Hide();
        try{
            if(panel==null)panel=new QuickPanel(this);
            upload=panel.ShowAt(WF.Cursor.Position);
        }catch(Exception err){
            panel=null;
            if(test!=null)throw;
            WF.MessageBox.Show("面板暂时无法显示，请改用托盘菜单。\n"+err.GetBaseException().Message,"伴伴光标");
        }finally{
            editing=false;gesture.Cancel();Save();
            if(!paused&&!IsDisposed){
                var p=test==null?WF.Cursor.Position:new P(300,180);TrackScreen(p);
                girl.Reset(p,clock.ElapsedMilliseconds);girl.Play(11,clock.ElapsedMilliseconds,770);
                DrawAt(p,girl,color,units,true);Show();timer.Interval=16;
            }
        }
        if(upload&&!IsDisposed)ChooseRole();
    }
    internal sealed class QuickPanel {
        readonly Feiling app;
        internal readonly Window win;
        readonly UniformGrid roles;
        readonly StackPanel prefs;
        readonly Button[] tiles=new Button[15];
        static readonly string[] keys={"pal0","pal1","pal2","pal3","pal4","pal5","pal6","pal7","pal8","cat0","cat1","star","atlas","portrait","upload"};
        static readonly string[] extra={"黑猫","橘猫","小猫娘","小猫娘 Cosplay","原照","自定义"};
        static readonly ImageSource[] art=new ImageSource[14];
        static string Name(int n){return n<9?Companions.Names[n]:extra[n-9];}
        bool upload,visible,ignoreDeactivate;
        T Find<T>(string name) where T:class{return (T)win.FindName(name);}
        static Brush Ink(string hex){var b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));b.Freeze();return b;}
        static void SetButton(Button b,bool on){
            b.Background=on?Brushes.White:Brushes.Transparent;b.BorderBrush=Brushes.Transparent;
            b.Foreground=on?Ink("6A439D"):Ink("716481");
        }
        static void Click(Button b,Action act){b.Click+=delegate{act();};}
        internal QuickPanel(Feiling owner){
            app=owner;
            using(var stream=Resource("panel"))win=(Window)System.Windows.Markup.XamlReader.Load(stream);
            if(art[0]==null){
                using(var stream=Resource("deck")){
                    var sheet=BitmapFrame.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    for(int i=0;i<14;i++){
                        var sprite=new CroppedBitmap(sheet,new Int32Rect(i%7*180,i/7*180,180,180));
                        sprite.Freeze();art[i]=sprite;
                    }
                }
            }
            roles=Find<UniformGrid>("roles");prefs=Find<StackPanel>("prefs");
            for(int j=0;j<15;j++){
                int i=j;
                var b=tiles[i]=new Button{Margin=new Thickness(3),ToolTip=Name(i)};
                AutomationProperties.SetName(b,Name(i));
                var group=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
                if(i<14)group.Children.Add(new Image{Source=art[i],Width=55,Height=55});
                else group.Children.Add(new TextBlock{Text="＋",FontSize=28,Height=47,TextAlignment=TextAlignment.Center,Foreground=Ink("8759C5")});
                group.Children.Add(new TextBlock{Text=i==12?"小猫娘\nCosplay":Name(i),FontSize=i==12?10.5:12,LineHeight=13,LineStackingStrategy=LineStackingStrategy.BlockLineHeight,TextAlignment=TextAlignment.Center,FontWeight=FontWeights.Medium});
                b.Content=group;roles.Children.Add(b);
                Click(b,delegate{
                    if(i==14){Upload();return;}
                    app.Builtin(keys[i]);app.Save();Refresh();
                });
            }
            Click(Find<Button>("dismiss"),Finish);
            Click(Find<Button>("done"),Finish);
            Click(Find<Button>("customize"),Upload);
            Click(Find<Button>("pauseBtn"),delegate{app.Toggle();Refresh();});
            Click(Find<Button>("rolesTab"),delegate{Tab(false);});
            Click(Find<Button>("prefsTab"),delegate{Tab(true);});
            Click(Find<Button>("shortcut"),delegate{Tab(true);});
            Find<Grid>("head").MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(e.ButtonState==MouseButtonState.Pressed)win.DragMove();
            };
            win.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Finish();}};
            win.Deactivated+=delegate{if(!ignoreDeactivate&&visible)Finish();};
            win.Closing+=delegate(object sender,System.ComponentModel.CancelEventArgs e){if(visible){e.Cancel=true;win.Dispatcher.BeginInvoke((Action)Finish);}};
            Refresh();Tab(false);
        }
        void Upload(){upload=true;Finish();}
        void Finish(){if(visible){visible=false;win.Hide();}}
        internal void Dispose(){Finish();win.Close();}
        internal void Tab(bool settings){
            SetButton(Find<Button>("rolesTab"),!settings);SetButton(Find<Button>("prefsTab"),settings);
            roles.Visibility=settings?Visibility.Collapsed:Visibility.Visible;
            prefs.Visibility=settings?Visibility.Visible:Visibility.Collapsed;
            if(settings)Settings();
        }
        void Line(string title,string[] options,int value,Action<int> change){
            var row=new Grid{Height=40};
            row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(80)});
            row.ColumnDefinitions.Add(new ColumnDefinition());
            row.Children.Add(new TextBlock{Text=title,VerticalAlignment=VerticalAlignment.Center,FontWeight=FontWeights.Medium});
            var cells=new UniformGrid{Columns=options.Length,Rows=1};
            var group=new Border{CornerRadius=new CornerRadius(13),Background=Ink("138568AC"),Padding=new Thickness(3),Margin=new Thickness(0,3,0,3),Child=cells};
            Grid.SetColumn(group,1);row.Children.Add(group);
            for(int j=0;j<options.Length;j++){
                int i=j;
                var b=new Button{Content=options[i],FontSize=12,FontWeight=i==value?FontWeights.Bold:FontWeights.Normal};
                SetButton(b,i==value);cells.Children.Add(b);
                Click(b,delegate{
                    ignoreDeactivate=true;
                    try{change(i);app.Save();Refresh();Settings();}
                    finally{ignoreDeactivate=false;if(visible)win.Activate();}
                });
            }
            prefs.Children.Add(row);
        }
        void Settings(){
            prefs.Children.Clear();
            Line("唤出面板",new[]{"双右击","三右击","关闭"},app.summon==0?2:app.summon-2,i=>{app.summon=i==2?0:i+2;app.gesture.Cancel();});
            Line("指针样式",new[]{"镜片","光球","光碟","系统"},app.pointerKind,i=>{app.pointerKind=i;app.ApplyPointer();});
            Line("跟随手感",new[]{"紧跟","灵动","柔和"},app.girl.feel,i=>app.girl.feel=i);
            Line("角色大小",new[]{"小巧","标准","大号"},Array.IndexOf(values,app.units),i=>app.units=values[i]);
            Line("互动特效",new[]{"星光","简洁"},app.color,i=>app.color=i);
            Line("音量回应",new[]{"开启","关闭"},app.listenVolume?0:1,i=>app.listenVolume=i==0);
            Line("互动音效",new[]{"开启","关闭","选取 WAV"},app.soundOn?0:1,i=>{
                if(i==2||(i==0&&app.sound==""))app.Choose();
                else {app.soundOn=i==0;if(app.soundOn)app.Meow();else app.player.Stop();}
            });
        }
        internal void Refresh(){
            int selected=Array.IndexOf(keys,app.appearance);
            Find<TextBlock>("partner").Text=selected<0?"自定义角色":Name(selected);
            var hero=Find<Image>("hero");
            if(selected>=0)hero.Source=art[selected];
            else if(File.Exists(roleFile)){
                using(var input=File.OpenRead(roleFile)){
                    var full=BitmapFrame.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    hero.Source=new CroppedBitmap(full,new Int32Rect(1024,256,256,256));
                }
            }else hero.Source=null;
            Find<TextBlock>("statusText").Text=app.paused?"已暂停":"正在陪伴";
            Find<System.Windows.Shapes.Ellipse>("statusDot").Fill=Ink(app.paused?"ACA0BA":"2EAE85");
            Find<Button>("pauseBtn").ToolTip=app.paused?"继续陪伴":"暂停陪伴";
            Find<System.Windows.Shapes.Path>("pauseIcon").Data=Geometry.Parse(app.paused?"M1,0 L10,6 L1,12 Z":"M2,1 V11 M9,1 V11");
            Find<TextBlock>("shortcutText").Text=!app.rawActive||app.summon==0?"托盘右键打开面板":app.summon==2?"双击右键唤出面板":"连按三次右键唤出面板";
            for(int i=0;i<15;i++){
                bool active=i==selected;
                tiles[i].Background=Ink(active?"F5F6F0FF":"8CFFFFFF");
                tiles[i].BorderBrush=Ink(active?"935ED4":"DAFFFFFF");
                tiles[i].BorderThickness=new Thickness(active?2:1);
                tiles[i].Foreground=Ink(active?"713AAC":"413851");
            }
        }
        [StructLayout(LayoutKind.Sequential)]struct Accent{public int state,flags,tint,animation;}
        [StructLayout(LayoutKind.Sequential)]struct Attribute{public int key;public IntPtr data;public int length;}
        [DllImport("user32.dll")]static extern int SetWindowCompositionAttribute(IntPtr hwnd,ref Attribute value);
        [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int cx,int cy,uint flags);
        [DllImport("user32.dll")]static extern int SetWindowRgn(IntPtr hwnd,IntPtr region,bool redraw);
        [DllImport("gdi32.dll")]static extern IntPtr CreateRoundRectRgn(int left,int top,int right,int bottom,int width,int height);
        [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
        static void Blur(IntPtr hwnd){
            if(SystemParameters.HighContrast)return;
            var accent=new Accent{state=3};
            var data=new Attribute{key=19,length=Marshal.SizeOf(accent)};
            data.data=Marshal.AllocHGlobal(data.length);
            try{Marshal.StructureToPtr(accent,data.data,false);SetWindowCompositionAttribute(hwnd,ref data);}
            catch(EntryPointNotFoundException){}finally{Marshal.FreeHGlobal(data.data);}
        }
        internal static System.Drawing.Rectangle Bounds(P point,System.Drawing.Rectangle area,double scale){
            scale=Math.Min(scale,Math.Min((area.Width-20)/414.0,(area.Height-20)/542.0));
            int w=(int)Math.Round(414*scale),h=(int)Math.Round(542*scale);
            int x=point.X+14+w>area.Right-8?point.X-w-14:point.X+14;
            return new System.Drawing.Rectangle(Math.Max(area.Left+8,Math.Min(area.Right-w-8,x)),Math.Max(area.Top+8,Math.Min(area.Bottom-h-8,point.Y-64)),w,h);
        }
        public bool ShowAt(P p){
            upload=false;Refresh();Tab(false);
            app.TrackScreen(p);
            var rect=Bounds(p,WF.Screen.FromPoint(p).WorkingArea,app.dpi);
            if(app.test!=null){rect.X=rect.Y=-12000;win.ShowActivated=false;}
            var handle=new WindowInteropHelper(win).EnsureHandle();
            Action place=delegate{
                SetWindowPos(handle,(IntPtr)(-1),rect.X,rect.Y,rect.Width,rect.Height,0x10);
                int r=(int)(rect.Width*50/414.0);
                IntPtr region=CreateRoundRectRgn(0,0,rect.Width+1,rect.Height+1,r,r);
                if(region!=IntPtr.Zero&&SetWindowRgn(handle,region,true)==0)DeleteObject(region);
            };
            place();if(app.test==null)Blur(handle);visible=true;
            win.Dispatcher.BeginInvoke((Action)delegate{if(visible){place();if(app.test==null)win.Activate();}},System.Windows.Threading.DispatcherPriority.Loaded);
            win.ShowDialog();
            visible=false;
            return upload;
        }
    }
}
