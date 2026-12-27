using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.IO;

static class Companions {
    public static readonly string[] Names={"金鱼娘","豆包","克劳德","GPT","Grok","千问","基米娜","Kimi","豆娃"};
    public static readonly int[] Cells={4,5,6,7,8,5,8,7,9,9,9,9,0,1,0,2,0,11,10,3,0,1,3,15,1,12,12,12,12,13,13,13,12,1,14,0,4,5,6,7,8,5,8,7,4,5,6,7};
    public static int Index(string key){
        return key!=null&&key.Length==4&&key.StartsWith("pal")&&key[3]>='0'&&key[3]<='8'?key[3]-'0':-1;
    }
    public static Point Hand(int i){return new Point(Hands[i*2],Hands[i*2+1]);}
    public static readonly int[] Hands={222,139,216,69,225,60,223,124,216,112,235,73,218,121,223,70,230,112};
    public static readonly int[] Taps={49,65,88,77,71,96,78,77,66};
    public static int Reach(int i,int reach){return i<0?reach:reach*Taps[i]/75;}
    public static Bitmap Thumb(Bitmap atlas,int i){
        var b=new Bitmap(56,56);
        using(var g=Graphics.FromImage(b)){
            int r=(i==1||i==2||i==5||i==7)?49:86;
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.DrawImage(atlas,new Rectangle(0,0,56,56),128-r,18,2*r,2*r,GraphicsUnit.Pixel);
        }
        return b;
    }
#if BAKE
    static int Split(int[] hist,int k){
        int mid=hist.Length*k/4,at=mid;
        double best=double.MaxValue;
        for(int t=mid-hist.Length/11;t<=mid+hist.Length/11;t++){
            double error=Math.Abs(t-mid)*.01;
            for(int j=-2;j<=2;j++)error+=hist[t+j];
            if(error<best){at=t;best=error;}
        }
        return at;
    }
    static int[] Cuts(int[] hist){return new[]{0,Split(hist,1),Split(hist,2),Split(hist,3),hist.Length};}
    static Bitmap[] Extract(Bitmap src,int k){
        int w=src.Width,h=src.Height;
        var raw=src.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
        var buf=new byte[h*raw.Stride];Marshal.Copy(raw.Scan0,buf,0,buf.Length);
        int floor=k==2?222:k==3?210:86;
        int[] ys=new int[h];
        for(int y=0;y<h;y++)for(int x=0;x<w;x++){
            int p=y*raw.Stride+x*4+3;
            // Suppress low-alpha haze in the gutters. Retain fractional coverage on outlines.
            int a=buf[p];
            if(a>floor+(244-floor)/2)ys[y]++;
            buf[p]=(byte)Math.Max(0,Math.Min(255,(a-floor)*255/(244-floor)));
        }
        Marshal.Copy(buf,0,raw.Scan0,buf.Length);src.UnlockBits(raw);
        var rows=Cuts(ys);var result=new Bitmap[16];
        for(int j=0;j<4;j++){
            int[] xs=new int[w];
            for(int y=rows[j];y<rows[j+1];y++)for(int x=0;x<w;x++)if(buf[(y*w+x)*4+3]>96)xs[x]++;
            var cols=Cuts(xs);
            for(int i=0;i<4;i++){
                int id=j*4+i,l=w,r=0,t=h,b=0;
                for(int y=rows[j];y<rows[j+1];y++)for(int x=cols[i];x<cols[i+1];x++){
                    if(buf[(y*w+x)*4+3]<90)continue;
                    l=Math.Min(l,x);r=Math.Max(r,x);t=Math.Min(y,t);b=Math.Max(b,y);
                }
                if(l>=r||t>=b)throw new Exception("Empty cell "+k+"/"+id);
                result[id]=src.Clone(Rectangle.FromLTRB(l,t,r+1,b+1),PixelFormat.Format32bppArgb);
            }
        }
        return result;
    }
    public static void Main(){
        Directory.CreateDirectory("build/pals");
        Directory.CreateDirectory("发布/角色图库");
        using(var board=new Bitmap(9*112,16*112))
        using(var panel=Graphics.FromImage(board)){
            panel.Clear(Color.FromArgb(82,78,106));
            panel.InterpolationMode=InterpolationMode.HighQualityBicubic;
            for(int k=0;k<Names.Length;k++){
                string src="art/companions/"+k+".png";if(!File.Exists(src))throw new FileNotFoundException(src);
                using(var input=new Bitmap(src))
                using(var atlas=new Bitmap(1024,1024,PixelFormat.Format32bppArgb))
                using(var g=Graphics.FromImage(atlas)){
                    g.InterpolationMode=InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode=PixelOffsetMode.Half;
                    Bitmap[] frames=Extract(input,k);
                    for(int n=0;n<16;n++){
                        var f=frames[n];
                        if(n==0){
                            int side=Math.Max(320,Math.Max(f.Width,f.Height)+16);
                            using(var body=new Bitmap(side,side))
                            using(var paint=Graphics.FromImage(body)){
                                paint.DrawImageUnscaled(f,(side-f.Width)/2,(side-f.Height)/2);
                                body.Save("发布/角色图库/"+Names[k]+"-全身.png",ImageFormat.Png);
                            }
                        }
                        double height=n==13?122:n==12?166:n==11?174:n==8?196:n==3?198:212;
                        double scale=Math.Min(height/f.Height,236.0/f.Width);
                        int w=(int)Math.Round(scale*f.Width),h=(int)Math.Round(scale*f.Height);
                        int x=(256-w)/2,y=232-h;
                        
                        g.DrawImage(f,new Rectangle(n%4*256+x,n/4*256+y,w,h),0,0,f.Width,f.Height,GraphicsUnit.Pixel);
                        f.Dispose();
                    }
                    g.Flush();
                    for(int n=0;n<16;n++)panel.DrawImage(atlas,new Rectangle(k*112,n*112,112,112),n%4*256,n/4*256,256,256,GraphicsUnit.Pixel);
                    atlas.Save("build/pals/"+k+".png",ImageFormat.Png);
                    using(var full=new Bitmap(2048,1536,PixelFormat.Format32bppArgb))
                    using(var tiles=Graphics.FromImage(full)){
                        for(int id=0;id<48;id++){
                            int n=Cells[id];
                            using(var tile=atlas.Clone(new Rectangle(n%4*256,n/4*256,256,256),PixelFormat.Format32bppArgb))
                                tiles.DrawImageUnscaled(tile,id%8*256,id/8*256);
                        }
                        full.Save("发布/角色图库/"+Names[k]+"-48格.png",ImageFormat.Png);
                    }
                    
                    using(var thumb=Thumb(atlas,k))thumb.Save("build/pals/t"+k+".png",ImageFormat.Png);
                }
            }
            board.Save("build/pals/check.png",ImageFormat.Png);
        }
        // Cache only the standing poses so that opening the small panel never decodes 14 atlases.
        using(var strip=new Bitmap(7*180,2*180))
        using(var g=Graphics.FromImage(strip)){
            g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            var extra=new[]{"build/cat0.png","build/cat1.png","art/小猫娘.png","build/atlas.png","art/原照头像.png"};
            for(int i=0;i<14;i++){
                using(var src=new Bitmap(i<9?"build/pals/"+i+".png":extra[i-9])){
                    int n=i==9||i==10?src.Width/12:256;
                    bool old=i==11||i==12;
                    g.DrawImage(src,new Rectangle(i%7*180,i/7*180,180,180),old?1024:0,old?256:0,n,n,GraphicsUnit.Pixel);
                }
            }
            strip.Save("build/pals/card.png",ImageFormat.Png);
        }
        File.WriteAllText("build/pals/keys.js","const palNames=['"+string.Join("','",Names)+"'],palCells=["+string.Join(",",Cells)+"],palHands=["+string.Join(",",Hands)+"],palTaps=["+string.Join(",",Taps)+"];");
    }
#endif
}
