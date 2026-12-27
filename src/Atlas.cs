using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

// A cel is 1/4 of the source width. Each character has its own foot and shoulder anchors.
// The very same exposure sheet feeds Windows and the browser.
public struct Pose {
    public int id,dx,dy,reach;
    public bool reverse;
    public static Pose At(int row,int frame) {
        var v=new Pose();var t=frame/24.0;var a=t*2*Math.PI;
        int part=frame/6;
        v.id=12;
        bool run=row>=14&&row<=18;
        if(run)row-=13;
        switch(row){
            case 0:v.id=frame==18?13:12;v.dy=(int)Math.Round(1.6*Math.Cos(a));break;
            case 1:
                v.id=run?new[]{22,20,22,21}[part]:new[]{20,21,20,21}[part];
                v.reverse=run&&part==2;break;
            case 2:v.id=(run?40:36)+part;break;
            case 3:v.id=(run?4:0)+part;break;
            case 4:v.id=44+part;break;
            case 5:v.id=run?new[]{11,9,11,9}[part]:new[]{8,9,10,9}[part];v.reverse=run&&part==2;break;
            case 6:
                v.id=frame<3?16:frame<16?17:frame<21?16:12;
                v.reach=frame<3?(frame+1)*25:frame<21?75:0;
                break;
            case 7:
                int ix=frame/3;
                v.id=new[]{35,36,1,45,9,45,1,35}[ix];v.reverse=ix>=5;
                v.dy=-(int)(Math.Sin(t*Math.PI)*14);break;
            case 8:v.id=18;v.reach=0;break;
            case 9:v.id=frame<20?23:24;v.dx=(int)(6*Math.Sin(a*3));break;
            case 10:v.id=frame<12?29:30;v.dy=(int)Math.Round(1.8*Math.Cos(a));break;
            case 11:v.id=frame<3?14:frame<19?15:14;v.dy=-(int)(4*Math.Abs(Math.Sin(a)));break;
            case 12:v.id=frame<4?24:frame<18?34:frame<22?35:12;break;
            case 13:v.id=frame<3?25:frame<18?19:frame<21?25:12;
                if(v.id==19)v.dy=-(int)Math.Round(24*Math.Sin((frame-3)*Math.PI/15));break;
            case 19:v.id=frame==18?27:26;v.dy=(int)Math.Round(Math.Cos(a)*1.5);break;
            case 20:v.id=frame<5?26:frame<11?27:frame<18?28:29;break;
            case 21:v.id=frame<5?31:frame<10?32:frame<14?33:frame<20?34:12;break;
            case 22:v.id=frame==5||frame==6||frame==16?13:12;
                v.dx=(int)(3*Math.Sin(a));break;
            case 23:v.id=frame<6?24:frame<10?25:frame<19?26:27;break;
        }
        if(row>=1&&row<=5){
            v.dy=-(int)Math.Round((1-Math.Cos(a*2))*(run?4:2));
            if(run&&row==3&&(part==0||part==2))v.dy-=8;
        }
        return v;
    }
}
#if BAKE
class Bake {
    const int N=256;
    // Per-frame registration in source pixels. Rows are not evenly spaced in the resting sequence.
    static readonly int[] sole={340,341,341,341,680,690,680,690,1075,1075,1075,1065,
        358,358,358,358,707,708,708,664,1080,1077,1077,1078,
        447,446,448,448,642,631,632,631,1068,1069,1080,1079,
        356,358,358,360,710,703,715,711,1078,1074,1076,1072};
    static readonly int[] center={201,192,189,178,201,187,203,178,191,182,176,177,
        216,206,176,165,198,187,176,169,196,186,166,164,
        218,171,144,144,191,180,175,172,183,176,179,178,
        201,188,191,176,190,184,181,176,191,184,180,180};
    static readonly int[][] edges={new[]{0,356,708,1086},new[]{0,363,717,1086},new[]{0,457,650,1086},new[]{0,367,723,1086}};
    static double Scale(int id){
        if(id<8)return .63;
        if(id==16||id==18)return .625;
        if(id==17)return .57;
        if(id==19)return .61;
        if(id<24)return .602;
        if(id<36)return new[]{.48,.414,.394,.394,.515,.55,.55,.55,.401,.40,.514,.521}[id-24];
        return .607;
    }
    public static void Main(){
        string[] names={"move","act","rest","angle"};
        using(var atlas=new Bitmap(8*N,6*N,PixelFormat.Format32bppArgb))
        using(var g=Graphics.FromImage(atlas)){
            g.Clear(Color.Transparent);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            for(int f=0;f<4;f++)using(var image=new Bitmap("art/"+names[f]+".png")){
                if(image.Width!=1448||image.Height!=1086)throw new Exception("Sheet dimensions changed");
                // Ignore sub-visible alpha left by the transparent export when sampling an atlas.
                using(var attr=new ImageAttributes()){
                    var mat=new ColorMatrix();mat.Matrix33=1.165f;mat.Matrix43=-.15f;
                    attr.SetColorMatrix(mat);
                    for(int i=0;i<12;i++){
                        int id=f*12+i,x=id%8*N,y=id/8*N;
                        double scale=Scale(id);
                        int from=edges[f][i/4], to=edges[f][i/4+1];
                        if(id==15)to=359;
                        if(id==19)from=359;
                        int a=(int)Math.Round(x+128-center[id]*scale),b=(int)Math.Round(y+232-(sole[id]-from)*scale);
                        if(id==19)b-=7;
                        g.SetClip(new Rectangle(x+1,y+1,N-2,N-2));
                        if(id==19)g.ExcludeClip(new Rectangle(x+95,b-1,65,5));
                        g.DrawImage(image,new Rectangle(a,b,(int)Math.Round(362*scale),(int)Math.Round((to-from)*scale)),i%4*362,from,362,to-from,GraphicsUnit.Pixel,attr);
                        g.ResetClip();
                    }
                }
            }
            atlas.Save("build/atlas.png",ImageFormat.Png);
            using(var proof=new Bitmap(1120,840))
            using(var gg=Graphics.FromImage(proof)){
                gg.Clear(Color.FromArgb(244,240,248));gg.InterpolationMode=InterpolationMode.HighQualityBicubic;
                gg.DrawImage(atlas,0,0,1120,840);
                proof.Save("build/proof.png",ImageFormat.Png);
            }
            using(var master=new Bitmap("art/小猫娘Cosplay-全身.png"))
            using(var icon=new Bitmap(128,128,PixelFormat.Format32bppArgb))
            using(var stream=new MemoryStream()){
                using(var ig=Graphics.FromImage(icon)){
                    ig.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    ig.DrawImage(master,new Rectangle(0,0,128,128),355,0,324,324,GraphicsUnit.Pixel);
                }
                icon.Save(stream,ImageFormat.Png);
                using(var w=new BinaryWriter(File.Create("build/star.ico"))){
                    w.Write(new byte[]{0,0,1,0,1,0,128,128,0,0,1,0,32,0});w.Write((int)stream.Length);w.Write(22);w.Write(stream.ToArray());
                }
            }
        }
        // Register palms, not hips, so moving legs cannot pull the hand off the object.
        using(var src=new Bitmap("art/push.png"))
        using(var strip=new Bitmap(1024,512))
        using(var g=Graphics.FromImage(strip))
        using(var attr=new ImageAttributes()){
            int[] hand={405,815,1267,1702,388,817,1269,1705};
            int[] soleP={435,433,432,432,861,861,861,861};
            var matrix=new ColorMatrix();matrix.Matrix33=1.34f;matrix.Matrix43=-.33f;attr.SetColorMatrix(matrix);
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            for(int i=0;i<8;i++){
                double z=i<4?.5:.53;
                int sx=(int)Math.Round((i%4)*443.5),sy=i<4?0:445;
                int x=i%4*256,y=i/4*256;
                g.SetClip(new Rectangle(x,y,256,256));
                g.DrawImage(src,new Rectangle(x+220-(int)Math.Round(z*(hand[i]-sx)),y+232-(int)Math.Round(z*(soleP[i]-sy)),(int)Math.Round(443*z),(int)Math.Round(442*z)),sx,sy,443,442,GraphicsUnit.Pixel,attr);
            }
            strip.Save("build/push.png",ImageFormat.Png);
        }
        StringBuilder sb=new StringBuilder("[");
        for(int r=0;r<24;r++)for(int i=0;i<24;i++){
            Pose v=Pose.At(r,i);
            if(i>0||r>0)sb.Append(",");
            sb.Append("["+v.id+","+v.dx+","+v.dy+","+v.reach+","+(v.reverse?1:0)+"]");
        }
        File.WriteAllText("build/frames.json",sb.Append("]").ToString());
    }
}
#endif
