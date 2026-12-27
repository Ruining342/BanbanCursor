using System.Drawing;
using System.Drawing.Imaging;
class ExportPortrait {
    public static void Main(string[] args){
        using(var input=Character.Read(args[0]))
        using(var data=Character.Build(input,0,1.045,.61,.025))
        using(var tile=data.Clone(new Rectangle(0,0,256,256),PixelFormat.Format32bppArgb)){
            tile.Save("art/原照头像.png",ImageFormat.Png);
        }
    }
}
