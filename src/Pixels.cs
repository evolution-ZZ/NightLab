using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
namespace NightLab {
    sealed partial class Lab {
        [DllImport("user32.dll")]static extern IntPtr WindowFromPoint(Point point);
        long probeAt;
        bool hiddenBehind;
        // Limit background work to visible windows. Only test ownership of sample
        // points in our own client rectangle. No window contents are captured.
        bool Obscured(){
            long stamp=time.ElapsedMilliseconds;
            if(stamp<probeAt)return hiddenBehind;
            probeAt=stamp+(hiddenBehind?175:350);
            var area=RectangleToScreen(ClientRectangle);
            int right=area.Width-14,bottom=area.Height-14;
            for(int y=7;y<=bottom+7;y+=Math.Max(1,bottom/3))
                for(int x=7;x<=right+7;x+=Math.Max(1,right/4))
                    if(WindowFromPoint(new Point(area.Left+x,area.Top+y))==Handle)return hiddenBehind=false;
            return hiddenBehind=true;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct BitmapHeader {
            public int size,width,height;
            public short planes,bits;
            public int compression,bytes,xppm,yppm,used,important;
        }
        [DllImport("gdi32.dll")] static extern int StretchDIBits(IntPtr dc,int x,int y,int width,int height,
            int sx,int sy,int sw,int sh,IntPtr bits,ref BitmapHeader header,uint usage,uint rop);
        [DllImport("gdi32.dll")] static extern int SetStretchBltMode(IntPtr dc,int mode);
        // The city is an opaque 768 x 400 top-down frame. Blit it directly at integer
        // device coordinates and let GDI expand the pixels without an intermediate bitmap.
        bool Blit(Graphics g,Bitmap frame){
            var data=frame.LockBits(new Rectangle(0,0,768,400),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
            try{
                if(data.Stride!=768*4)return false;
                var header=new BitmapHeader{size=40,width=768,height=-400,planes=1,bits=32};
                int y=(int)Math.Floor(top*scale);
                var dc=g.GetHdc();
                try {
                    int old=SetStretchBltMode(dc,3);
                    int written=StretchDIBits(dc,0,y,(int)Math.Ceiling(main*scale),(int)Math.Ceiling((top+height)*scale)-y,
                        0,0,768,400,data.Scan0,ref header,0,0x00CC0020);
                    if(old!=0)SetStretchBltMode(dc,old);
                    return written>0;
                }finally{g.ReleaseHdc(dc);}
            }finally{frame.UnlockBits(data);}
        }
    }
}
