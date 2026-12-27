using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using System.ComponentModel;
using System.Reflection;
using System.IO;

class Overlay : Form {
    [StructLayout(LayoutKind.Sequential)] struct Blend {public byte op,flags,opacity,alpha;}
    [StructLayout(LayoutKind.Sequential)] struct Device {
        public ushort page,usage;public uint flags;public IntPtr target;
    }
    [StructLayout(LayoutKind.Sequential)] struct DIB {
        public int header,width,height;public ushort planes,bpp;
        public int compression,size,xres,yres,used,important;
    }
    [DllImport("user32.dll",SetLastError=true)] static extern bool RegisterRawInputDevices([In]Device[] list,uint count,uint size);
    [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr h,uint cmd,IntPtr data,ref uint bytes,uint header);
    [DllImport("user32.dll")] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr screen,ref Point pt,ref Size sz,IntPtr dc,ref Point offset,int key,ref Blend bf,uint flags);
    [DllImport("user32.dll")] protected static extern bool GetCursorPos(out Point pos);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] protected static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint key);
    [DllImport("user32.dll")] protected static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref DIB info,uint use,out IntPtr bits,IntPtr s,int offset);
    [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point pos,int flags);
    [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr h,ref Monitor info);
    [StructLayout(LayoutKind.Sequential)] struct Monitor {public int size;public int l,t,r,b,wl,wt,wr,wb,flags;}
    protected override CreateParams CreateParams {
        get {var cp=base.CreateParams;cp.ExStyle|=0x80000|0x20|0x80|0x8000000;return cp;}
    }
    protected override bool ShowWithoutActivation{get{return true;}}
    protected virtual void Input(int flags,Point p){}
    protected virtual bool TrackGesture{get{return false;}}
    protected virtual void MouseTravel(Point p){}
    protected virtual void Shortcut(){}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x84){m.Result=(IntPtr)(-1);return;}
        if(m.Msg==0x21){m.Result=(IntPtr)3;return;}
        if(m.Msg==0x312)Shortcut();
        if(m.Msg==0x7e||m.Msg==0x2e0)monitor=IntPtr.Zero;
        if(m.Msg==0xff&&raw!=IntPtr.Zero){
            uint head=(uint)(8+2*IntPtr.Size), n=128;
            uint read=GetRawInputData(m.LParam,0x10000003,raw,ref n,head);
            if(read!=uint.MaxValue&&read>=head+8&&Marshal.ReadInt32(raw)==0){
                int f=Marshal.ReadInt16(raw,(int)head+4);
                Point pt;if((f!=0||TrackGesture)&&GetCursorPos(out pt)){MouseTravel(pt);if(f!=0)Input(f,pt);}
            }
        }
        base.WndProc(ref m);
    }
    protected bool Listen(){
        var d=new Device{page=1,usage=2,flags=0x100,target=Handle};
        return RegisterRawInputDevices(new[]{d},1,(uint)Marshal.SizeOf(d));
    }
    protected static Stream Resource(string name){return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
    IntPtr raw=Marshal.AllocHGlobal(128),dc,dib,original,monitor;
    Bitmap surface,sheet;
    Stream source;
    Graphics pen;
    int width,skin=-1,version=-1;
    Monitor bounds;
    protected float dpi=1;
    protected void TrackScreen(Point p){
        var mon=MonitorFromPoint(p,2);
        if(monitor==mon)return;
        monitor=mon;bounds.size=Marshal.SizeOf(bounds);GetMonitorInfo(mon,ref bounds);
        dpi=1;
        try{uint x,y;if(GetDpiForMonitor(mon,0,out x,out y)==0)dpi=x/96f;}
        catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
        version=-1;
    }
    void ClearSurface(){
        if(pen!=null){pen.Dispose();pen=null;}
        if(surface!=null){surface.Dispose();surface=null;}
        if(dc!=IntPtr.Zero){SelectObject(dc,original);DeleteObject(dib);DeleteDC(dc);dc=IntPtr.Zero;}
    }
    void ResizeSurface(int w){
        ClearSurface();
        width=w;dc=CreateCompatibleDC(IntPtr.Zero);
        var info=new DIB{header=40,width=w,height=-w,planes=1,bpp=32};
        IntPtr bits;dib=CreateDIBSection(dc,ref info,0,out bits,IntPtr.Zero,0);
        if(dib==IntPtr.Zero)throw new Win32Exception();
        original=SelectObject(dc,dib);
        surface=new Bitmap(w,w,4*w,PixelFormat.Format32bppPArgb,bits);
        pen=Graphics.FromImage(surface);
        pen.CompositingMode=CompositingMode.SourceCopy;
        pen.InterpolationMode=InterpolationMode.HighQualityBicubic;
        pen.PixelOffsetMode=PixelOffsetMode.Half;
        version=-1;
    }
    internal static Point Place(Point p,int w,Rectangle screen){
        int x=p.X-w/2,y=p.Y-w*91/100;
        return new Point(Math.Max(screen.Left,Math.Min(screen.Right-w,x)),
                         Math.Max(screen.Top,Math.Min(screen.Bottom-w,y)));
    }
    static void Spark(Graphics g,float x,float y,float radius,Color c){
        var pts=new PointF[8];
        for(int i=0;i<8;i++){
            double a=i*Math.PI/4;float r=radius*(i%2==0?1f:.39f);
            pts[i]=new PointF(x+r*(float)Math.Cos(a),y+r*(float)Math.Sin(a));
        }
        using(var b=new SolidBrush(c))g.FillPolygon(b,pts);
        using(var pen=new Pen(Color.White,1.8f))g.DrawPolygon(pen,pts);
    }
    protected readonly DragContact contact=new DragContact();
    protected string appearance="atlas";
    Bitmap pushing;
    internal static void PaintFrame(Graphics pen,Bitmap sheet,int w,int color,Motion model,Bitmap pushes=null,string style="atlas",bool? side=null){
        int row=model.row;Pose v=Pose.At(row,model.frame);
        bool photo=sheet.Width==256||style=="customPhoto";
        bool reverse=!photo&&((side??model.flip)^v.reverse);
        pen.ResetTransform();pen.Clear(Color.Transparent);
        pen.CompositingMode=CompositingMode.SourceOver;
        pen.SmoothingMode=SmoothingMode.AntiAlias;
        pen.ScaleTransform(w/256f,w/256f);
        if(reverse){pen.TranslateTransform(256,0);pen.ScaleTransform(-1,1);}
        if(model.lift!=0||model.lean!=0){
            pen.TranslateTransform(128,232-model.lift);pen.RotateTransform(model.lean);pen.TranslateTransform(-128,-232);
        }
        if(style=="cat0"||style=="cat1"){
            int n=sheet.Width/12;
            // The near forepaw of the cat strikes to the left.
            if(row==6){pen.TranslateTransform(256,0);pen.ScaleTransform(-1,1);}
            pen.DrawImage(sheet,new Rectangle(0,0,256,256),model.frame/2*n,row*n,n,n,GraphicsUnit.Pixel);
            return;
        }
        float t=model.frame/24f;
        float bounce=(float)Math.Sin(t*2*Math.PI);
        using(var b=new SolidBrush(Color.FromArgb(36,53,30,56)))
            pen.FillEllipse(b,80,225,96,12);
        int pal=Companions.Index(style);
        if(pal>=0){
            int cell=Companions.Cells[v.id];
            if(row==8){
                // Rock around the braced hand so pushing never breaks contact.
                Point hand=Companions.Hand(pal);
                pen.TranslateTransform(hand.X,hand.Y);
                pen.RotateTransform(1.6f*bounce);
                pen.TranslateTransform(-hand.X,-hand.Y);
            }
            pen.DrawImage(sheet,new Rectangle(v.dx,v.dy,256,256),cell%4*256,cell/4*256,256,256,GraphicsUnit.Pixel);
        }else if(row==8&&pushes!=null&&(style=="atlas"||style=="star")){
            pen.DrawImage(pushes,new Rectangle(0,0,256,256),model.frame/6*256,style=="star"?256:0,256,256,GraphicsUnit.Pixel);
        }else if(photo)pen.DrawImage(sheet,new Rectangle(v.dx,v.dy,256,256),0,0,256,256,GraphicsUnit.Pixel);
        else pen.DrawImage(sheet,new Rectangle(v.dx,v.dy,256,256),v.id%8*256,v.id/8*256,256,256,GraphicsUnit.Pixel);

        if(color==1)return;
        if(row==6&&pal<0&&t>.13&&t<.75){
            Spark(pen,208,222,12,Color.HotPink);Spark(pen,227,203,6,Color.Gold);
        }
        if(row==10){
            using(var font=new Font("Arial",16,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var b=new SolidBrush(Color.FromArgb(88,65,109))){
                pen.DrawString("z",font,b,160,71+4*bounce);pen.DrawString("Z",font,b,177,54+4*bounce);
            }
        }
        if(row==11||row==13||row==22||row==9||row==7){
            Spark(pen,30+10*bounce,96+10*bounce,10,Color.Gold);
            Spark(pen,217-7*bounce,53-8*bounce,9,Color.HotPink);
        }
    }
    protected bool portraitMode;
    Point customHand=new Point(212,128);
    internal static Point MeasureHand(Bitmap b){
        // Pose 18 faces right. Ignore stray translucent pixels, feet and high hair ornaments.
        for(int x=254;x>=100;x--){
            int count=0,sum=0;
            for(int y=38;y<207;y++)if(b.GetPixel(512+x,512+y).A>135){count++;sum+=y;}
            if(count>=5)return new Point(x,sum/count);
        }
        return new Point(212,128);
    }
    protected void UseAtlas(Bitmap replacement){
        if(replacement!=null)customHand=MeasureHand(replacement);
        portraitMode=false;appearance=replacement==null?"atlas":"custom";
        if(sheet!=null)sheet.Dispose();
        if(source!=null)source.Dispose();
        source=null;sheet=replacement;version=-1;
    }
    protected bool DrawAt(Point p,Motion model,int color,int units,bool force){
        int w=Math.Min(448,(int)Math.Round(units*dpi));
        if(width!=w)ResizeSurface(w);
        if(sheet==null){source=Resource(appearance);sheet=new Bitmap(source);}
        if(pushing==null)using(var stream=Resource("push"))using(var data=new Bitmap(stream))pushing=new Bitmap(data);
        if(color!=skin){skin=color;version=-1;}
        Pose pose=Pose.At(model.row,model.frame);
        var screen=Rectangle.FromLTRB(bounds.l,bounds.t,bounds.r,bounds.b);
        bool reverse=model.flip,cat=appearance=="cat0"||appearance=="cat1";
        int pal=Companions.Index(appearance);
        Point dst;
        if(model.row==8){
            int hx=cat?231:portraitMode?232:(appearance=="custom"||appearance=="customPhoto")?customHand.X:220;
            int hy=cat?170:portraitMode?128:(appearance=="custom"||appearance=="customPhoto")?customHand.Y:appearance=="star"?112:75;
            if(pal>=0){var hand=Companions.Hand(pal);hx=hand.X;hy=hand.Y;}
            dst=DragContact.Place(contact.At(p),screen,w,hx,hy,ref reverse);
        }else{
            if(!portraitMode&&appearance!="customPhoto")p.X-=(model.flip?-1:1)*w*Companions.Reach(pal,pose.reach)/256;
            if(cat&&model.row==6)p.Y+=w*80/256;
            dst=Place(p,w,screen);
        }
        bool repaint=version!=model.changes||force||reverse!=lastReverse;
        lastReverse=reverse;
        if(!repaint){
            if(dst==lastPos)return true;
            lastPos=dst;return SetWindowPos(Handle,IntPtr.Zero,dst.X,dst.Y,0,0,0x15);
        }
        lastPos=dst;version=model.changes;
        PaintFrame(pen,sheet,w,color,model,pushing,appearance,reverse);
        pen.Flush(FlushIntention.Sync);
        var bf=new Blend{opacity=255,alpha=1};var sz=new Size(w,w);var origin=new Point();
        return UpdateLayeredWindow(Handle,IntPtr.Zero,ref dst,ref sz,dc,ref origin,0,ref bf,2);
    }
    Point lastPos;
    bool lastReverse;
    protected override void Dispose(bool disposing){
        if(disposing){
            ClearSurface();
            if(pushing!=null){pushing.Dispose();pushing=null;}
            if(sheet!=null){sheet.Dispose();if(source!=null)source.Dispose();sheet=null;}
            if(raw!=IntPtr.Zero){Marshal.FreeHGlobal(raw);raw=IntPtr.Zero;}
        }
        base.Dispose(disposing);
    }
}
