$ErrorActionPreference='Stop'
$src = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'Hardware.cs') -Raw -Encoding UTF8
$src += @"
namespace NightLab {
    public static class CheckDisks {
        public static void Run(){
            using(var hw=new Hardware()){
                for(int i=0;i<4;i++){
                    var m=hw.Sample();
                    Console.WriteLine("frame {0}: {1} disks",i,m.Disks.Length);
                    int prior=-1;
                    foreach(var disk in m.Disks){
                        Console.WriteLine("  disk {0} ({1}) active {2:F3}% read {3:F5} MiB/s write {4:F5} MiB/s",disk.Index,disk.Volumes,disk.Active,disk.Read,disk.Write);
                        if(disk.Index<=prior)throw new Exception("Unsorted");
                        prior=disk.Index;
                        if(i==0&&(!Double.IsNaN(disk.Active)||!Double.IsNaN(disk.Read)||!Double.IsNaN(disk.Write)))throw new Exception("Invalid warm-up");
                        if(i>=2&&(!(disk.Active>=0&&disk.Active<=100)||!(disk.Read>=0)||!(disk.Write>=0)))throw new Exception("Invalid sample");
                    }
                    if(i==3&&m.Disks.Length<1)throw new Exception("No disk data");
                    if(i<3)System.Threading.Thread.Sleep(850);
                }
            }
        }
    }
}
"@
Add-Type -TypeDefinition $src
[NightLab.CheckDisks]::Run()
