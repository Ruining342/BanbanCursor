using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// A small joint rig. All coordinates are in a 160-unit square, baseline 132.
class Kitten {
    Graphics g;
    Color ink=Hex("272135"), coat, shadow, shine, cream=Hex("FFF3D9"), pink=Hex("FF9394"), blue=Hex("46CDB1"), gold=Hex("FFCB49");
    bool ginger;
    static Color Hex(string s){return ColorTranslator.FromHtml("#"+s);}
    static float S(double a){return (float)Math.Sin(a);}
    static float C(double a){return (float)Math.Cos(a);}
    const double Tau = Math.PI*2;
    void Ell(Color c,float x,float y,float w,float h,float line=0){
        using(var b=new SolidBrush(c))g.FillEllipse(b,x-w,y-h,2*w,2*h);
        if(line>0)using(var p=new Pen(ink,line))g.DrawEllipse(p,x-w,y-h,2*w,2*h);
    }
    void Dot(Color c,float x,float y,float r){Ell(c,x,y,r,r);}
    void Curve(Color c,float width,params float[] v){
        using(var p=new Pen(c,width)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            if(v.Length==4)g.DrawLine(p,v[0],v[1],v[2],v[3]);
            else g.DrawBezier(p,v[0],v[1],v[2],v[3],v[4],v[5],v[6],v[7]);}
    }
    void Shape(Color c,float w,params float[] pts){
        using(var path=new GraphicsPath()){
            for(int i=0;i+7<pts.Length;i+=6)path.AddBezier(pts[i],pts[i+1],pts[i+2],pts[i+3],pts[i+4],pts[i+5],pts[i+6],pts[i+7]);
            path.CloseFigure(); using(var b=new SolidBrush(c))g.FillPath(b,path);
            if(w>0)using(var p=new Pen(ink,w)){p.LineJoin=LineJoin.Round;g.DrawPath(p,path);}
        }
    }
    void Star(float x,float y,float r){
        var t=g.Save();g.TranslateTransform(x,y);g.ScaleTransform(r,r);
        Shape(gold,.22f,0,-1.4f,.2f,-.37f,.3f,-.2f,1,0,.3f,.2f,.2f,.37f,0,1.4f,-.2f,.37f,-.3f,.2f,-1,0,-.3f,-.2f,-.2f,-.37f,0,-1.4f);
        g.Restore(t);
    }
    bool rim;
    Color white=Hex("FFFEF7");
    Color black=Hex("171721");
    void Stroke(Color c,float width,params float[] pts){Curve(rim?white:c,width+(rim?7:0),pts);}
    void Oval(Color c,float x,float y,float w,float h){
        Ell(rim?white:c,x,y,w,h,rim?6.6f:0);
        if(rim)using(var p=new Pen(white,7.2f))g.DrawEllipse(p,x-w,y-h,2*w,2*h);
    }
    void Face(float x,float y,float side,float tilt,bool closed,bool back,bool talk,bool dizzy){
        var l=g.Save();g.TranslateTransform(x,y);g.RotateTransform(tilt);
        float narrow=1-.13f*side;g.ScaleTransform(narrow,1);
        Color body=rim?white:coat;
        foreach(int dir in new[]{1,-1}){
            var z=g.Save();g.ScaleTransform(dir,1);
            float off=dir*side*3;
            Curve(body,rim?12:5,10,-14,20+off,-34);
            Shape(body,0,5,-14,12,-25,17+off,-37,21+off,-36,25+off,-35,26,-15,26,0,23,1,9,-3,5,-14);
            if(rim){Curve(white,7,7,-17,20+off,-37);Curve(white,7,21+off,-36,25,-30,26,-9,26,0);}
            g.Restore(z);
        }
        Oval(coat,0,0,27,24);
        if(!rim){
            if(ginger)for(int i=-1;i<=1;i++)Curve(shadow,3.6f,i*6,-20+Math.Abs(i),i*6+1,-15-Math.Abs(i));
            if(!back){
                foreach(int dir in new[]{-1,1}){
                    float ex=side*16+dir*(11-side*2);
                    if(ex>23)continue;
                    float rad=5.7f-dir*side*1.2f;
                    Color eye=ginger?black:gold;
                    if(closed)Curve(eye,2.3f,ex-4,5,ex-2,8,ex+2,8,ex+4,5);
                    else if(dizzy){
                        Curve(eye,2.3f,ex-3,1,ex+3,8);Curve(eye,2.3f,ex+3,1,ex-3,8);
                    }else{
                        Ell(eye,ex,4,rad,6.6f);
                        Ell(black,ex+side*.9f,4,rad*.63f,4.5f);
                        Dot(white,ex-1.3f,2,1.35f);
                    }
                }
                if(talk)Ell(pink,side*15,14,4,5);
                else if(side<.8f)Ell(ginger?black:pink,side*16,10,1.8f,1.25f);
            }
        }
        g.Restore(l);
    }
    void Paw(float x,float y,float tx,float ty,bool far){
        Color fur=far?shadow:coat;
        Stroke(fur,14,x,y,x+(tx-x)*.28f,y+8,tx-2,ty+2,tx,ty);
        if(!rim&&!far)Ell(cream,tx,ty+3,5.6f,3.6f);
    }
    void Plume(float x,float y,float s,float sit){
        float ex=x-23+6*s-9*sit,ey=y-61+5*s+66*sit;
        Stroke(coat,10,x,y,x-31-5*sit,y-9+27*sit,ex-9,ey+23-17*sit,ex,ey);
        if(!rim)Stroke(cream,9,ex,ey,ex-2.5f,ey+6-6*sit);
    }
    void Pose(int row,int frame){
        float t=frame/12f,a=(float)(t*Tau),s=S(a),c=C(a),u=frame/11f;
        float q=S(Math.PI*u),p=1-(1-u)*(1-u);
        bool run=row>=14&&row<=18;
        if(run)row-=13;
        bool moving=row>=1&&row<=5;
        float side=moving?S((row-1)*Math.PI/4):0;
        bool back=moving&&row>=4;
        float nap=row==10?1:row==20?p:row==21?1-p:0;
        float sit=row==19||row==23?1:row==20?1-p:0;
        bool swing=row==6||row==13;
        float hit=swing?Math.Min(1,q*1.6f):0;
        if(row==8||row==12)side=.84f;
        float stretch=row==12?q:0;
        float jump=moving?(run?11:4)*Math.Abs(s):row==13?15*q:row==22?10*Math.Abs(s):0;
        float cx=80,cy=98-jump+nap*17+sit*9-stretch*4;
        if(row==8)cy-=2*Math.Abs(s);
        if(row==0||row==19)cy+=1.5f*s;
        float headX=cx+side*26-14*nap+stretch*7;
        float headY=cy-27+(run?10:0)+nap*19-sit*12+stretch*42+2*c;
        if(row==8){headY=74+1.5f*c;headX+=3;}
        float hip=cx-16*side+nap*19;
        float tilt=row==0?5*s:row==19?8*s:row==8?4+2*s:moving?3*s:row==9?22*s:row==11?-9*q:row==22?10*s:nap*(-9)+2*s;
        Ell(Color.FromArgb(36,39,29,32),79,132,34+side*10,4.7f);
        var basePose=g.Save();
        if(row==7||row==9){
            g.TranslateTransform(80,86-7*q);
            g.RotateTransform(row==7?360*u:85*q*q+14*s);
            g.TranslateTransform(-80,-86);
        }
        for(int pass=0;pass<2;pass++){
            rim=pass==0;
            float span=10+side*(run?14:10);
            float feetY=125-jump*.7f;
            float tx=hip-4, ty=cy+1;
            if(!back&&nap<.8f)Plume(tx+(side<.1f?-13:0),ty,s,Math.Max(nap,sit));
            if(back)Face(headX,headY,side,tilt,false,true,false,false);
            for(int far=1;far>=0;far--){
                if(far==0){
                    Stroke(coat,42,hip,cy,cx+side*15,cy+1);
                    Oval(coat,cx+side*11,cy-8,20+nap*4,25-11*nap);
                    if(ginger&&!rim&&side>.5f)for(int j=0;j<3;j++)Curve(shadow,3.7f,cx-14+j*8,cy-18,cx-11+j*8,cy-9);
                }
                foreach(int j in new[]{-1,1}){
                    int leg=far==1?-1:1;
                    float off=(1-side)*leg*11;
                    float bx=cx+j*span*.76f+off;
                    float by=cy+6;
                    float wave=moving||row==8?S(a+(far==1?Math.PI:0)+(j==1?0:run?2.1:Math.PI)):0;
                    float stride=moving||row==8?C(a+(far==1?Math.PI:0)+(j==1?0:run?2.1:Math.PI)):0;
                    float px=bx+stride*side*(run?16:10),py=feetY-Math.Max(0,wave)*(run?13:9);
                    if(!moving&&row!=8&&row!=12){
                        px=80+j*(far==1?17:10);bx=px;
                        if(far==1)py-=6;
                        if(far==0&&(row==13||row==6&&j==-1)){px+=j*31*hit;py-=hit*56;}
                        if(row==22&&far==0)py-=Math.Max(0,j*s)*18;
                    }
                    if(row==8&&j>0){
                        px=far==0?138:134;py=far==0?102:115;
                    }
                    if(row==12&&j>0)px+=16*stretch;
                    if(nap>.01f){px=px*(1-nap)+(77+21*j)*nap;py=py*(1-nap)+126*nap;by-=6*nap;}
                    Paw(bx,by,px,py,far==1);
                }
            }
            if(back)Plume(cx-7,cy-2,s,0);
            if(nap>=.8f){Stroke(coat,10,116,113,130,128,104,131,89,127+2*s);if(!rim)Dot(cream,89,127+2*s,5);}
            if(!back){
                if(!rim&&side<.55&&nap<.25f)Shape(cream,0,73,91,76,94,86,94,89,91,87,98,84,100,81,102,77,100,74,96,73,91);
                Face(headX,headY,side,tilt,nap>.4f||stretch>.6f||row==22||row==0&&frame==9,false,row==11&&q>.32f,row==9);
            }
        }
        g.Restore(basePose);
        if(nap>.85f){
            for(int i=0;i<2;i++){
                float x=93+i*13+3*s,y=67-i*18+4*c;
                Curve(ink,2.6f,x,y,x+8,y);Curve(ink,2.6f,x+8,y,x,y+9);Curve(ink,2.6f,x,y+9,x+8,y+9);
            }
        }

        if(row==9){Star(80+43*c,39+8*s,7);Star(80-43*c,39-8*s,5);}
        if(row==22){Star(39,58+8*s,6);Star(121,33-8*s,5);}
        if(row==11&&q>.2f){Curve(gold,4,114,65,122,57);Curve(gold,4,116,74,130,74);Curve(gold,4,114,83,122,90);}

        if(row==6&&hit>.7f)Star(32,48,6*hit);
        if(row==13&&hit>.7f){Star(30,52,6*hit);if(row==13)Star(130,52,6*hit);}
    }

    public static void Main(string[] args){
        var k=new Kitten();
        float scale=1.2f;
        int cell=192;
        using(var review=new Bitmap(8*160,4*160))
        using(var rg=Graphics.FromImage(review)){
            rg.Clear(Hex("EAE9E6"));
            for(int skin=0;skin<2;skin++){
                k.ginger=skin==1;
                k.coat=Hex(k.ginger?"F79542":"15151D");k.shadow=Hex(k.ginger?"CB5F28":"292730");k.shine=Hex("615C76");
                if(k.ginger)k.blue=Hex("5ECBD8");
                using(var sheet=new Bitmap(12*cell,24*cell))
                using(k.g=Graphics.FromImage(sheet)){
                    k.g.SmoothingMode=SmoothingMode.AntiAlias;
                    for(int j=0;j<24;j++)for(int i=0;i<12;i++){
                        k.g.ResetTransform();k.g.TranslateTransform(i*cell,j*cell);
                        k.g.ScaleTransform(scale,scale);
                        k.g.SetClip(new Rectangle(0,0,160,160));k.Pose(j,i);k.g.ResetClip();
                    }
                    sheet.Save("build/cat"+skin+".png",ImageFormat.Png);
                    if(skin==0){
                        int[] rows={3,3,3,3,16,16,16,16,5,5,5,17,0,0,6,11,6,6,8,13,1,1,14,9,12,19,19,19,20,10,10,21,21,21,12,13,2,2,2,2,15,15,15,15,4,4,4,4};
                        int[] frames={0,3,6,9,0,3,6,9,3,0,9,3,0,9,4,5,2,5,3,5,3,9,3,4,4,2,5,10,4,0,6,1,5,9,6,6,0,3,6,9,0,3,6,9,0,3,6,9};
                        using(var a=new Bitmap(2048,1536))using(var c=Graphics.FromImage(a)){
                            c.InterpolationMode=InterpolationMode.HighQualityBicubic;
                            for(int j=0;j<48;j++){
                                c.SetClip(new Rectangle(j%8*256,j/8*256,256,256));
                                c.DrawImage(sheet,new Rectangle(j%8*256,j/8*256+17,256,256),frames[j]*cell,rows[j]*cell,cell,cell,GraphicsUnit.Pixel);
                            }
                            a.Save("build/cat-atlas.png",ImageFormat.Png);
                        }
                    }
                }
            }
        }
    }
}
