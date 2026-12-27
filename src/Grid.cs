using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
public static class Grid {
    public static readonly string[] names={
        "右行 1","右行 2","右行 3","右行 4","右跑 1","右跑 2","右跑 3","右跑 4",
        "背走 1","背走 2","背走 3","背跑备用","正面站立","闭眼","眨眼挥手","双手招呼",
        "向右伸手","向右下点按","向右推","跳起","正走左脚","正走右脚","正跑","晕眩",
        "哈欠","下蹲","坐下","坐姿闭眼","趴下","睡眠 1","睡眠 2","睁眼",
        "揉眼","坐姿伸展","站姿伸展","转身欢呼","右前走 1","右前走 2","右前走 3","右前走 4",
        "右前跑 1","右前跑 2","右前跑 3","右前跑 4","右后走 1","右后走 2","右后走 3","右后走 4"
    };
    public static void Main(){
        using(var b=new Bitmap(2048,1536))
        using(var g=Graphics.FromImage(b))
        using(var f=new Font("Microsoft YaHei UI",17,FontStyle.Bold,GraphicsUnit.Pixel))
        using(var small=new Font("Microsoft YaHei UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var tint=new SolidBrush(Color.FromArgb(251,238,245)))
        using(var label=new SolidBrush(Color.FromArgb(100,61,87)))
        using(var guide=new Pen(Color.FromArgb(153,124,163),1)){
            guide.DashStyle=DashStyle.Dash;
            g.Clear(Color.White);
            for(int i=0;i<48;i++){
                int x=i%8*256,y=i/8*256;
                if((i+i/8)%2==0)g.FillRectangle(tint,x,y,256,256);
                g.DrawRectangle(Pens.Plum,x,y,255,255);
                g.DrawRectangle(guide,x+16,y+16,224,216);
                g.DrawLine(guide,x+128,y,x+128,y+256);
                g.DrawLine(Pens.IndianRed,x,y+232,x+256,y+232);
                g.DrawString((i+1).ToString("00")+"  "+names[i],f,label,x+28,y+31);
                g.DrawString("脚底线 232   ·   导出前隐藏底稿",small,label,x+24,y+234);
            }
            b.Save("build/grid.png",ImageFormat.Png);
        }
    }
}
