using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal static class Character {
    public const int MaxFile=16*1024*1024;
    public static Bitmap Read(string file){
        if(new FileInfo(file).Length>MaxFile)throw new InvalidDataException("图片不能超过 16 MB。");
        using(var input=File.OpenRead(file))
        using(var im=Image.FromStream(input,false,false)){
            if(!im.RawFormat.Equals(ImageFormat.Png)&&!im.RawFormat.Equals(ImageFormat.Jpeg))
                throw new InvalidDataException("请选择 PNG 或 JPG 格式。");
            if(Math.Min(im.Width,im.Height)<256||Math.Max(im.Width,im.Height)>4096)
                throw new InvalidDataException("图片宽、高都应在 256 至 4096 像素之间。");
            if(Array.IndexOf(im.PropertyIdList,0x112)>=0){
                int orientation=im.GetPropertyItem(0x112).Value[0];
                int[] flip={0,0,4,2,6,5,1,7,3};
                if(orientation<9)im.RotateFlip((RotateFlipType)flip[orientation]);
            }
            return new Bitmap(im);
        }
    }
    // Inspect opacity in the actual source rather than trusting the file extension.
    public static Rectangle Check(Bitmap b,bool atlas){
        if(atlas&&(b.Width!=2048||b.Height!=1536))
            throw new InvalidDataException("图集需为 2048 × 1536 PNG，8 列 × 6 行。");
        var data=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
        int[] marked=new int[48],clear=new int[48];
        int l=b.Width,t=b.Height,r=-1,bottom=-1;
        try{
            byte[] row=new byte[b.Width*4];
            for(int y=0;y<b.Height;y++){
                Marshal.Copy(IntPtr.Add(data.Scan0,y*data.Stride),row,0,row.Length);
                for(int x=0;x<b.Width;x++){
                    int a=row[x*4+3],i=atlas?(y/256*8+x/256):0;
                    if(a<28)clear[i]++;
                    else if(a>64){marked[i]++;if(x<l)l=x;if(x>r)r=x;if(y<t)t=y;if(y>bottom)bottom=y;}
                }
            }
        }finally{b.UnlockBits(data);}
        for(int i=0;i<(atlas?48:1);i++){
            string loc=atlas?("第 "+(i/8+1)+" 行第 "+(i%8+1)+" 列"):"立绘";
            if(marked[i]<180)throw new InvalidDataException(loc+"缺少可见人物，请检查空白区域。");
            if(clear[i]<(atlas?65536:b.Width*b.Height)/20)
                throw new InvalidDataException(loc+"需要透明背景。普通照片请用「照片头像」。");
        }
        return Rectangle.FromLTRB(l,t,r+1,bottom+1);
    }
    public static Bitmap Build(Bitmap b,int mode,double zoom,double shiftX,double shiftY){
        if(mode==2){Check(b,true);return new Bitmap(b);}
        Rectangle src=mode==1?Check(b,false):Rectangle.Empty;
        if(mode==0){
            bool visible=false;
            int stride=Math.Max(1,Math.Min(b.Width,b.Height)/96);
            for(int y=stride/2;y<b.Height&&!visible;y+=stride)
                for(int x=stride/2;x<b.Width;x+=stride)if(b.GetPixel(x,y).A>64){visible=true;break;}
            if(!visible)throw new InvalidDataException("图片中未检测到可见人物。");
        }
        var result=new Bitmap(2048,1536,PixelFormat.Format32bppArgb);
        using(var tile=new Bitmap(256,256))
        using(var g=Graphics.FromImage(tile))
        using(var a=Graphics.FromImage(result)){
            g.SmoothingMode=SmoothingMode.AntiAlias;g.InterpolationMode=InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode=PixelOffsetMode.Half;
            if(mode==0){
                int size=(int)(Math.Min(b.Width,b.Height)/zoom);
                int sx=(int)((b.Width-size)*shiftX),sy=(int)((b.Height-size)*shiftY);
                g.FillEllipse(Brushes.White,22,21,212,212);
                using(var border=new Pen(Color.FromArgb(238,141,182),4))g.DrawEllipse(border,26,25,204,204);
                using(var clip=new GraphicsPath()){
                    clip.AddEllipse(29,28,198,198);g.SetClip(clip);
                    g.DrawImage(b,new Rectangle(29,28,198,198),sx,sy,size,size,GraphicsUnit.Pixel);g.ResetClip();
                }
            }else{
                double k=Math.Min(220.0/src.Width,214.0/src.Height);
                int w=Math.Max(1,(int)Math.Round(src.Width*k)),h=Math.Max(1,(int)Math.Round(src.Height*k));
                g.DrawImage(b,new Rectangle(128-w/2,232-h,w,h),src,GraphicsUnit.Pixel);
            }
            for(int i=0;i<48;i++)a.DrawImageUnscaled(tile,i%8*256,i/8*256);
        }
        return result;
    }
    public static void Store(string path,Bitmap b){
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var temp=Path.Combine(Path.GetDirectoryName(path),Guid.NewGuid().ToString("N")+".tmp");
        try{
            b.Save(temp,ImageFormat.Png);
            if(File.Exists(path))File.Replace(temp,path,null);
            else File.Move(temp,path);
        }finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public static Bitmap LoadAtlas(string file){
        using(var image=Read(file)){Check(image,true);return new Bitmap(image);}
    }
}
internal sealed class CharacterPicker:Form {
    Bitmap input,current;
    public bool IsPhoto {get{return mode.SelectedIndex==0;}}
    public Bitmap Take(){var result=current;current=null;return result;}
    readonly PictureBox preview=new PictureBox();
    readonly ComboBox mode=new ComboBox();
    readonly Label info=new Label(),status=new Label();
    readonly Button apply=new Button();
    readonly TrackBar zoom=new TrackBar(),sx=new TrackBar(),sy=new TrackBar();
    readonly Panel framing=new Panel();
    readonly Timer clock=new Timer();
    readonly Timer cropDelay=new Timer{Interval=70};
    int phase=0;
    static Label LabelAt(string text,int x,int y,int w,int h){
        return new Label{Text=text,Left=x,Top=y,Width=w,Height=h,TextAlign=ContentAlignment.MiddleLeft};
    }
    public CharacterPicker(){
        Text="伴伴光标  ·  自定义角色";StartPosition=FormStartPosition.CenterScreen;
        FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;ShowInTaskbar=true;
        BackColor=Color.FromArgb(254,249,252);ForeColor=Color.FromArgb(58,40,59);
        Font=new Font("Microsoft YaHei UI",10);ClientSize=new Size(660,434);AutoScaleMode=AutoScaleMode.Dpi;
        var title=LabelAt("更换光标人物",24,16,320,38);title.Font=new Font(Font.FontFamily,15,FontStyle.Bold);Controls.Add(title);
        preview.SetBounds(22,76,272,252);preview.BackColor=Color.FromArgb(246,234,242);
        preview.Paint+=delegate(object s,PaintEventArgs e){
            if(current==null){e.Graphics.DrawString("等待选择图片",Font,Brushes.DimGray,preview.Width*.32f,preview.Height*.48f);return;}
            int[] ids={12,12,12,13,12,0,1,2,3,0,1,2,3,16,17,16,12,25,26,27,28,29,30,31,32,34};
            int id=ids[phase%ids.Length],w=Math.Min(preview.Width,preview.Height);
            e.Graphics.InterpolationMode=InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(current,new Rectangle((preview.Width-w)/2,0,w,w),id%8*256,id/8*256,256,256,GraphicsUnit.Pixel);
        };
        Controls.Add(preview);Controls.Add(LabelAt("预览  ·  图片仅在本机处理",27,333,270,28));
        mode.SetBounds(314,76,320,33);mode.DropDownStyle=ComboBoxStyle.DropDownList;
        mode.Items.AddRange(new object[]{"照片头像　·　JPG / PNG","透明全身立绘　·　PNG","完整动作图集　·　PNG"});mode.SelectedIndex=0;Controls.Add(mode);
        info.SetBounds(316,116,322,64);Controls.Add(info);
        var browse=new Button{Text="选择图片…",Left=315,Top=186,Width=157,Height=38};
        browse.Click+=delegate{SelectFile();};Controls.Add(browse);
        var guide=new Button{Text="查看上传规范",Left=480,Top=186,Width=154,Height=38};
        guide.Click+=delegate{
            MessageBox.Show(this,"照片头像：正脸、背景简单，清晰无挡脸，建议 1024 × 1024。\n\n全身立绘：透明 PNG，完整头发与鞋底，建议 1024 × 1536，人物居中。\n\n图集：2048 × 1536 透明 PNG，8 列 6 行。可用随附的伴伴光标.html 制作，或参考「上传示例」中的图集。\n\n单张图片使用原图，不会自动绘制新姿势。每张最多 16 MB，宽高各 256–4096 像素。\n\n如要制作真人动作图集，推荐正脸、45° 半身、正面全身、侧面全身四张同造型参考。详见人物上传规范.txt。","上传规范");
        };Controls.Add(guide);
        framing.SetBounds(315,228,322,110);Controls.Add(framing);
        int n=0;foreach(var bar in new[]{zoom,sx,sy}){
            framing.Controls.Add(LabelAt(new[]{"缩放","水平","垂直"}[n],0,n*34,44,32));
            bar.SetBounds(46,n*34+3,265,30);bar.TickStyle=TickStyle.None;bar.Minimum=0;bar.Maximum=100;
            bar.Value=n==0?0:50;bar.ValueChanged+=delegate{if(mode.SelectedIndex==0&&input!=null){apply.Enabled=false;cropDelay.Stop();cropDelay.Start();}};
            framing.Controls.Add(bar);n++;
        }
        status.SetBounds(314,332,329,46);status.ForeColor=Color.FromArgb(132,55,96);Controls.Add(status);
        apply.SetBounds(479,382,155,38);apply.Text="应用到桌面";apply.BackColor=Color.FromArgb(165,65,111);apply.ForeColor=Color.White;
        apply.FlatStyle=FlatStyle.Flat;apply.Enabled=false;apply.DialogResult=DialogResult.OK;Controls.Add(apply);
        var cancel=new Button{Text="取消",Left=357,Top=382,Width=112,Height=38,DialogResult=DialogResult.Cancel};
        Controls.Add(cancel);CancelButton=cancel;AcceptButton=apply;
        cropDelay.Tick+=delegate{cropDelay.Stop();Rebuild();};mode.SelectedIndexChanged+=delegate{Rebuild();};Rebuild();
        clock.Interval=145;clock.Tick+=delegate{phase++;if(mode.SelectedIndex==2)preview.Invalidate();};clock.Start();
    }
    void SelectFile(){
        using(var picker=new OpenFileDialog{Title="选择光标图片",Filter="人物图片|*.png;*.jpg;*.jpeg",RestoreDirectory=true}){
            if(picker.ShowDialog(this)!=DialogResult.OK)return;
            if(input!=null)input.Dispose();input=null;ResetFrame();
            try{
                input=Character.Read(picker.FileName);
                zoom.Value=0;sx.Value=sy.Value=50;Rebuild();
            }catch(Exception ex){status.Text=ex is InvalidDataException?ex.Message:"无法读取图片，请检查是否为有效 PNG / JPG。";}
        }
    }
    void ResetFrame(){
        if(current!=null)current.Dispose();current=null;apply.Enabled=false;preview.Invalidate();phase=0;
    }
    void Rebuild(){
        cropDelay.Stop();ResetFrame();int m=mode.SelectedIndex;framing.Visible=m==0;
        info.Text=new[]{"建议正脸照，调整人物在圆框中的位置。保留原照片外观。","建议 1024 × 1536，发梢与鞋底完整，无背景。单图提供跟随和互动特效。","8 列 × 6 行，每格 256 × 256。请用示例图集的动作顺序，或导入网页导出的 PNG。"}[m];
        if(input==null){status.Text="请选择图片，确认预览后再应用。";return;}
        try{
            current=Character.Build(input,m,1+zoom.Value/50.0,sx.Value/100.0,sy.Value/100.0);
            apply.Enabled=true;status.Text=input.Width+" × "+input.Height+"  ·  "+(Math.Min(input.Width,input.Height)<512?"分辨率较低，建议换高清图":"可用，应用后将替换已保存的角色");
        }catch(Exception ex){status.Text=ex is InvalidDataException?ex.Message:"图片处理失败，请换一张图片。";}
        preview.Invalidate();
    }
    protected override void Dispose(bool disposing){
        if(disposing){clock.Dispose();cropDelay.Dispose();if(input!=null)input.Dispose();if(current!=null)current.Dispose();}
        base.Dispose(disposing);
    }
}
