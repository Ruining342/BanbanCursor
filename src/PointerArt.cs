using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

// Coordinates in a 32 px cursor. Pixel (16,16) is the exact center of the optical mark.
static class PointerArt {
    public static readonly string[] Names={"磨砂镜片","小光球","薄光碟","系统箭头"};
    static double Sq(double x){return x*x;}
    static double Gauss(double x,double y,double sx,double sy){return Math.Exp(-.5*(Sq(x/sx)+Sq(y/sy)));}
    struct Sample {
        public double a,r,g,b;
        public void Over(int rgb,double opacity){
            double k=Math.Max(0,Math.Min(1,opacity)),f=1-k;
            a=k+a*f;r=(rgb>>16)*k+r*f;g=(rgb>>8&255)*k+g*f;b=(rgb&255)*k+b*f;
        }
    }
    static Sample Shade(double x,double y,int kind){
        Sample s=new Sample();
        double q=Math.Sqrt(x*x+y*y);
        if(kind==0){
            // Translucent milk glass with a slate outer hairline and opposing specular arcs.
            double a=(x+y)/10;
            s.Over(0x382848,.30*Gauss(x,y-1.25,5.5,5.1));
            if(q<=8.1)s.Over(0x453a57,.55);
            if(q<=7.3){
                s=new Sample();
                s.Over(0xd5e7f9,.24);
                s.Over(0xb392bf,Math.Max(0,.20*a));
                s.Over(0xffffff,.34*Gauss(x+2,y+4,5.5,3));
                s.Over(0xeab5d1,.27*Gauss(x-3,y-3,4,2));
                s.Over(0x696394,.24*Math.Pow(q/7.3,4));
                if(q>6.23)s.Over(0xffffff,.78-.15*a);
                if(q>4.78&&q<5.72&&x<0&&y<-2.4)s.Over(0xffffff,.92);
                if(q>5.2&&q<6.25&&x>1&&y>2)s.Over(0xfffafd,.68);
                s.Over(0xffffff,.83*Gauss(x+3.55,y+3.6,1.08,.85));
            }
        }else if(kind==1){
            s.Over(0xef70a2,.44*Gauss(x,y,5,5));
            if(q<5.1)s.Over(0x9f365b,.62);
            if(q<4.38)s.Over(0xfff6fa,.96);
            if(q<3.42)s.Over(0xff9dbf,.90);
            s.Over(0xffffff,.97*Gauss(x+1.1,y+1.1,1.65,1.5));
        }else{
            double d=Math.Sqrt(x*x+Sq(y*2.08));
            s.Over(0x332949,.32*Gauss(x,y-1.45,6.5,2.7));
            if(d<10)s.Over(0x54425d,.62);
            if(d<9){
                s=new Sample();s.Over(0xbdb9f6,.35);
                if(d>6.95)s.Over(0xffffff,.92);
                s.Over(0xf38eb5,.60*Gauss(x-4,y-2,3,1.2));
                s.Over(0xffffff,.75*Gauss(x+3,y+1,3,.85));
            }
        }
        if(q<2.23)s.Over(0xfffcfc,.91);
        if(q<1.38)s.Over(kind==1?0xb3306a:0x463750,.96);
        return s;
    }
    static int Byte(double v){return Math.Min(255,Math.Max(0,(int)Math.Round(v)));}
    public static Bitmap Make(int kind,int n){
        var b=new Bitmap(n,n,PixelFormat.Format32bppArgb);
        int samples=n<64?5:2;
        double unit=32.0/n;
        for(int y=0;y<n;y++)for(int x=0;x<n;x++){
            Sample t=new Sample();
            for(int i=0;i<samples;i++)for(int j=0;j<samples;j++){
                var v=Shade((x+(i+.5)/samples)*unit-16.5,(y+(j+.5)/samples)*unit-16.5,kind);
                t.a+=v.a;t.r+=v.r;t.g+=v.g;t.b+=v.b;
            }
            int a=Byte(t.a*255/(samples*samples));
            if(a>0)b.SetPixel(x,y,Color.FromArgb(a,Byte(t.r/t.a),Byte(t.g/t.a),Byte(t.b/t.a)));
        }
        return b;
    }
#if BAKE
    public static void Main(){
        for(int i=0;i<3;i++){
            using(var art=Make(i,32))art.Save("build/tip"+i+".png",ImageFormat.Png);
            using(var art=Make(i,160))art.Save("build/tipLarge"+i+".png",ImageFormat.Png);
        }
    }
#endif
}
