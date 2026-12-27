using System;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Runtime.InteropServices;

// A shell drag image stays owned by Explorer. Query only icon geometry, never file names or pixels.
internal sealed class DragContact {
    [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,uint which);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder b,int n);
    static string ClassOf(IntPtr h){var b=new StringBuilder(72);GetClassName(h,b,b.Capacity);return b.ToString();}
    sealed class Hit {internal Rectangle bounds;internal int id;}
    volatile Hit hit;
    int serial,busy;
    public void End(){Interlocked.Increment(ref serial);hit=null;}
    public void Begin(Point p,float dpi){
        End();int ticket=serial;
        var h=WindowFromPoint(p);string root=ClassOf(GetAncestor(h,2));
        bool desktop=root=="Progman"||root=="WorkerW"||ClassOf(h)=="SysListView32";
        if(!desktop&&root!="CabinetWClass"&&root!="ExploreWClass")return;
        int radius=(int)(dpi*(desktop?22:14));
        hit=new Hit{id=ticket,bounds=new Rectangle(-radius,-radius,radius*2,radius*2)};
        if(Interlocked.Exchange(ref busy,1)!=0)return;
        ThreadPool.QueueUserWorkItem(delegate{
            try{
                var e=AutomationElement.FromPoint(new System.Windows.Point(p.X,p.Y));
                for(int j=0;j<5&&e!=null&&serial==ticket;j++,e=TreeWalker.ControlViewWalker.GetParent(e)){
                    var type=e.Current.ControlType;
                    if(type!=ControlType.ListItem&&type!=ControlType.DataItem&&type!=ControlType.Image)continue;
                    var r=e.Current.BoundingRectangle;
                    if(r.IsEmpty||r.Height<10||r.Height>300*dpi||r.Width<10)break;
                    double dim=Math.Min(r.Width*.76,Math.Min(r.Height*.76,128*dpi));
                    double cx=r.Left+r.Width/2,cy=r.Top+dim/2+2*dpi;
                    if(type==ControlType.Image){dim=Math.Min(r.Width,r.Height);cy=r.Top+r.Height/2;}
                    if(r.Width>r.Height*2.1){dim=Math.Min(32*dpi,r.Height);cx=p.X;cy=p.Y;}
                    if(!r.Contains(p.X,p.Y))break;
                    var a=new Rectangle((int)Math.Round(cx-dim/2-p.X),(int)Math.Round(cy-dim/2-p.Y),(int)Math.Round(dim),(int)Math.Round(dim));
                    if(serial==ticket)hit=new Hit{id=ticket,bounds=a};
                    break;
                }
            }catch(Exception){/* Shell providers may close or reject a query mid-drag. */}
            finally{Interlocked.Exchange(ref busy,0);}
        });
    }
    public Rectangle At(Point p){
        Hit h=hit;Rectangle a=h!=null&&h.id==serial?h.bounds:Rectangle.Empty;a.Offset(p);return a;
    }
    internal static Point Place(Rectangle target,Rectangle screen,int w,int handX,int handY,ref bool mirror){
        int reach=w*handX/256,up=w*handY/256;
        if(!mirror&&target.Left-screen.Left<reach-10&&screen.Right-target.Right>reach)mirror=true;
        else if(mirror&&screen.Right-target.Right<reach-10&&target.Left-screen.Left>reach)mirror=false;
        int x=mirror?target.Right-(w-reach):target.Left-reach;
        return new Point(Math.Min(screen.Right-w,Math.Max(screen.Left,x)),Math.Min(screen.Bottom-w,Math.Max(screen.Top,target.Top+target.Height/2-up)));
    }
}
