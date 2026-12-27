# Windows x64, .NET Framework 4.8. The only observed PIDs are this fixture and its child.
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$src = Join-Path (Split-Path -Parent $PSScriptRoot) 'src'
$tag = 'watch-spec-' + [Guid]::NewGuid().ToString('N')
$sandbox = (New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot $tag)).FullName
$cs = Join-Path $sandbox 'Spec.cs'
$exe = Join-Path $sandbox 'Spec.exe'
try {
    $code = @'
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using NightLab;
class Spec {
    static int checks;
    static void Check(bool ok,string name) {
        if (!ok) throw new Exception(name);
        checks++;
    }
    static ProcInfo Info(int pid) {
        return new ProcInfo {Id=pid,Name="Spec.exe",SnapshotAt=DateTime.UtcNow.ToFileTimeUtc()};
    }
    static void Run() {
        string exe=Assembly.GetExecutingAssembly().Location;
        using (var self=Process.GetCurrentProcess())
        using (var p=new WatchPool()) {
            var info=Info(self.Id);
            Check(p.Sample().Count==0 && !p.Add("",null,info) && !p.Add("x","",null),"empty");
            Check(p.Add("task","First",info),"accept");
            var initial=p.Sample()[0];
            Check(initial.State=="running" && initial.MiB>0 && initial.Id==self.Id && initial.Born>0,"identity and memory");
            Check(initial.Cpu==-1 && initial.Read==-1 && initial.Write==-1 && initial.Ended==DateTime.MinValue,"baseline");
            info.Name="changed.exe";
            info.SnapshotAt=initial.Born-1;
            Check(!p.Add("task","stale",info),"reused PID simulation");
            Check(p.Sample()[0].Title=="First" && initial.Name=="Spec.exe","failed replace");
            info=Info(self.Id);
            Check(p.Add("task","New title",info),"refresh same watch");
            File.ReadAllBytes(exe);
            Thread.Sleep(180);
            var measured=p.Sample()[0];
            Check(measured.Cpu>=0 && measured.Cpu<=100 && measured.Read>0 && measured.Write>=0,"CPU and I/O deltas");
            Check(initial.Title=="First" && measured.Title=="New title" && initial.Since==measured.Since,"immutable snapshot");
            Thread.Sleep(140);
            var resumed=p.Sample(true)[0];
            Check(resumed.Cpu<0&&resumed.Read<0&&resumed.Write<0&&resumed.MiB>0,"pause resets only interval metrics");
            Thread.Sleep(140);
            Check(p.Sample()[0].Cpu>=0,"watch resumes after warmup");
            var copy=p.Sample();
            copy.Clear();
            Check(p.Sample().Count==1,"list snapshot isolation");
            var start=new ProcessStartInfo(exe,"--child"){
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            using (Process child=Process.Start(start)) {
                var picked=Info(child.Id);
                Check(p.Add("task","Child",picked),"replace");
                var current=p.Sample()[0];
                Check(current.Id==picked.Id && current.State=="running","child active");
                Check(child.WaitForExit(8000),"child natural exit");
                var done=p.Sample()[0];
                Check(done.State=="exited" && done.Ended!=DateTime.MinValue && done.Born==current.Born &&
                      done.MiB==-1 && done.Read==-1 && done.Write==-1 && done.Cpu==-1,"terminal row");
                Check(Math.Abs((done.Ended-child.ExitTime).TotalSeconds)<0.1,"exit time");
                Check(!p.Add("task","Already gone",picked) && done.Ended==p.Sample()[0].Ended,"persistent terminal row");
            }
            p.Remove("task"); p.Remove("task");
            Check(p.Sample().Count==0,"remove");
            for (int i=0;i<32;++i) Check(p.Add("key"+i,"",info),"capacity");
            Check(!p.Add("key32","",info) && p.Add("key31","refresh",info),"cap and replace");
            Exception error=null;
            var worker=new Thread(delegate() {
                try { for(int i=0;i<30;i++) p.Sample(); }
                catch(Exception e) { error=e; }
            });
            worker.Start();
            for (int i=0;i<50;i++) {p.Remove("key0");p.Add("key0","",info);}
            p.Dispose(); worker.Join();
            Check(error==null && p.Sample().Count==0 && !p.Add("closed","",info),"concurrency and disposal");
        }
        Console.WriteLine("PASS: "+checks+" read-only process watch checks.");
    }
    static int Main(string[] args) {
        if (args.Length==1 && args[0]=="--child") { Thread.Sleep(600); return 0; }
        try { Run(); return 0; }
        catch (Exception e) { Console.Error.WriteLine(e.Message); return 1; }
    }
}
'@
    [IO.File]::WriteAllText($cs,$code,[Text.UTF8Encoding]::new($true))
    & $compiler /nologo /target:exe /langversion:5 /platform:x64 /codepage:65001 /r:System.Drawing.dll /r:System.Windows.Forms.dll "/out:$exe" $cs (Join-Path $src 'Watch.cs') (Join-Path $src 'ProcessLink.cs')
    if ($LASTEXITCODE) { throw 'Watch test compilation failed' }
    & $exe
    if ($LASTEXITCODE) { throw 'Watch checks failed' }
} finally {
    if ([IO.Path]::GetDirectoryName($sandbox) -ne $PSScriptRoot -or [IO.Path]::GetFileName($sandbox) -ne $tag) {
        throw 'Unexpected test directory'
    }
    foreach ($path in @($cs,$exe)) { if ([IO.File]::Exists($path)) { [IO.File]::Delete($path) } }
    [IO.Directory]::Delete($sandbox,$false)
}
