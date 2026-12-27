using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace NightLab {
    sealed partial class Lab {
        [STAThread] static int Main(string[] args) {
            Process.GetCurrentProcess().PriorityClass=ProcessPriorityClass.BelowNormal;
            using(var lab=new Lab(true)) {
                lab.Demo();
                lab.agentChanged=0;
                // A repeatable example with a solo pass, a rare trio and another solo.
                lab.traffic=new Traffic(new Random(462));
                var start=new ProcessStartInfo(args[0],"-nostdin -hide_banner -loglevel error -y -f rawvideo -pix_fmt bgra -s 1122x600 -r 60 -i pipe:0 -an -threads 2 -c:v libx264 -preset veryfast -crf 17 -pix_fmt yuv420p -movflags +faststart flight.mp4") {
                    CreateNoWindow=true,UseShellExecute=false,RedirectStandardInput=true
                };
                byte[] pixels=new byte[1122*600*4];
                using(var proc=Process.Start(start))using(var bm=new Bitmap(1122,600,PixelFormat.Format32bppPArgb)){
                    proc.PriorityClass=ProcessPriorityClass.BelowNormal;
                    using(var stream=proc.StandardInput.BaseStream){
                        for(int frame=0;frame<2112;frame++) {
                            lab.clockOffset=lab.time.Elapsed.TotalSeconds-frame/60.0;
                            using(var g=Graphics.FromImage(bm)){
                                lab.Render(g,1440,760,1f);
                                Box(g,Deep,456,4,666,48);
                                TechBox(g,476,12,113,32,0x271E40,Violet);
                                lab.TextAt(g,"模拟演示",476,28,113,14,0xDECCFF,false,true,1);
                                lab.TextAt(g,"子代理",630,28,64,14,Violet,false,true);
                                lab.TextAt(g,"GPT 辅助与派生进程",718,28,192,14,Mint,false,true);
                            }
                            var data=bm.LockBits(new Rectangle(0,0,1122,600),ImageLockMode.ReadOnly,PixelFormat.Format32bppPArgb);
                            try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{bm.UnlockBits(data);}
                            stream.Write(pixels,0,pixels.Length);
                        }
                    }
                    proc.WaitForExit();return proc.ExitCode;
                }
            }
        }
    }
}
