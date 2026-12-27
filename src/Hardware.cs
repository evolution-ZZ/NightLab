using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace NightLab {
    public sealed class DiskSample {
        public int Index;
        public string Volumes="";
        public double Active=double.NaN, Read=double.NaN, Write=double.NaN;
    }
    public sealed class Metrics {
        internal long SampledAt=0;
        // Percent, GiB and MiB/s respectively. Never infer zero from a missing counter.
        public double Cpu=double.NaN, Gpu=double.NaN;
        public double RamUsed=double.NaN, RamTotal=double.NaN;
        public double Down=double.NaN, Up=double.NaN;
        public string GpuName="";
        public DiskSample[] Disks=new DiskSample[0];
    }

    // One sampler per window. Sample serially on a worker, release on shutdown.
    internal sealed class Hardware : IDisposable {
        const double GiB = 1073741824.0, MiB = 1048576.0;
        bool closed, first=true;

        // Leave the driver and PDH query open. The next sample seeds all deltas
        // but can still report instantaneous memory, GPU and physical disk names.
        internal void ResetRates() {
            previousTotal=previousIdle=networkTime=0;
            previous.Clear();
            next.Clear();
            priorDisks.Clear();
        }

        public Metrics Sample() {
            var m = new Metrics();
            if (closed) return m;
            // Defer library initialization to the worker's first sample.
            if (first) {
                first = false;
                try { InitGpu(); } catch (Exception) { gpu = IntPtr.Zero; }
            }
            try { SampleCpu(m); } catch (Exception) { }
            try { SampleMemory(m); } catch (Exception) { }
            try { SampleDisk(m); } catch (Exception) { }
            try { SampleNic(m); } catch (Exception) { }
            try { SampleGpu(m); } catch (Exception) { }
            return m;
        }

        static double Percent(double p) { return Math.Max(0.0, Math.Min(100.0, p)); }

        [DllImport("kernel32.dll")]
        static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
        long previousTotal, previousIdle;
        void SampleCpu(Metrics m) {
            long idle, kernel, user;
            if (!GetSystemTimes(out idle, out kernel, out user)) return;
            long total = kernel + user; // Kernel includes idle time.
            if (previousTotal != 0 && total > previousTotal && idle >= previousIdle)
                m.Cpu = Percent(100.0 * (1.0 - (idle - previousIdle) / (double)(total - previousTotal)));
            previousTotal = total;
            previousIdle = idle;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MemoryStatus {
            public uint Length, Load;
            public ulong Physical, Available, Page, FreePage, Virtual, FreeVirtual, Extended;
        }
        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref MemoryStatus data);
        static void SampleMemory(Metrics m) {
            var data = new MemoryStatus { Length=(uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            if (!GlobalMemoryStatusEx(ref data) || data.Physical < data.Available || data.Physical == 0) return;
            m.RamTotal = data.Physical / GiB;
            m.RamUsed = (data.Physical - data.Available) / GiB;
        }

        // PDH_FMT_COUNTERVALUE_ITEM_W: the union containing the double is 8-byte aligned.
        [StructLayout(LayoutKind.Explicit, Size=24)]
        struct DiskValue {
            [FieldOffset(0)] public IntPtr Name;
            [FieldOffset(8)] public uint Status;
            [FieldOffset(16)] public double Value;
        }
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhOpenQuery(string source, IntPtr tag, out IntPtr handle);
        [DllImport("pdh.dll", CharSet=CharSet.Unicode)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhAddEnglishCounter(IntPtr handle, string name, IntPtr tag, out IntPtr counter);
        [DllImport("pdh.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhCollectQueryData(IntPtr handle);
        [DllImport("pdh.dll", ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhGetFormattedCounterArrayW(IntPtr counter,uint format,ref uint bytes,out uint count,IntPtr buffer);
        [DllImport("pdh.dll", ExactSpelling=true)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhGetRawCounterArrayW(IntPtr counter,ref uint bytes,out uint count,IntPtr buffer);
        [DllImport("pdh.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint PdhCloseQuery(IntPtr handle);
        IntPtr query, idleCounter, readCounter, writeCounter, diskBuffer;
        uint diskCapacity;
        long retryDisk;
        int diskMisses;
        readonly SortedDictionary<int,DiskSample> disks=new SortedDictionary<int,DiskSample>();
        readonly HashSet<int> priorDisks=new HashSet<int>();
        IntPtr AddDiskCounter(string name) {
            IntPtr counter;
            return PdhAddEnglishCounter(query,@"\PhysicalDisk(*)\"+name,IntPtr.Zero,out counter)==0?counter:IntPtr.Zero;
        }
        void InitDisk() {
            retryDisk=Stopwatch.GetTimestamp()+10*Stopwatch.Frequency;
            IntPtr q;
            if(PdhOpenQuery(null,IntPtr.Zero,out q)!=0)return;
            query=q;
            idleCounter=AddDiskCounter("% Idle Time");
            readCounter=AddDiskCounter("Disk Read Bytes/sec");
            writeCounter=AddDiskCounter("Disk Write Bytes/sec");
            if(idleCounter==IntPtr.Zero&&readCounter==IntPtr.Zero&&writeCounter==IntPtr.Zero)CloseDisk();
        }
        void CloseDisk() {
            if(query!=IntPtr.Zero)PdhCloseQuery(query);
            query=idleCounter=readCounter=writeCounter=IntPtr.Zero;
            priorDisks.Clear();diskMisses=0;
        }
        static uint DiskArray(IntPtr counter,bool raw,ref uint size,out uint count,IntPtr storage){
            // PDH_FMT_DOUBLE | PDH_FMT_NOCAP100
            if(raw)return PdhGetRawCounterArrayW(counter,ref size,out count,storage);
            return PdhGetFormattedCounterArrayW(counter,0x8200,ref size,out count,storage);
        }
        void ReadDiskValues(IntPtr counter,int field) {
            if(counter==IntPtr.Zero)return;
            const uint moreData=0x800007D2;
            bool raw=field<0;
            int stride=raw?48:24; // 8-byte-aligned name pointer + PDH_RAW_COUNTER or PDH_FMT_COUNTERVALUE
            // A disk may appear between the size probe and the read. Re-probe
            // with zero after a short buffer; never trust its returned size.
            for(int attempt=0;attempt<2;attempt++){
                uint size=0,count;
                if(DiskArray(counter,raw,ref size,out count,IntPtr.Zero)!=moreData||
                   size==0||size>16777216)return;
                if(size>diskCapacity){
                    int capacity=Math.Max(1024,(int)size);
                    IntPtr storage=Marshal.AllocHGlobal(capacity);
                    if(diskBuffer!=IntPtr.Zero)Marshal.FreeHGlobal(diskBuffer);
                    diskBuffer=storage;diskCapacity=(uint)capacity;
                }
                size=diskCapacity;
                if(DiskArray(counter,raw,ref size,out count,diskBuffer)!=0)continue;
                if(count>diskCapacity/stride)return;
                for(int i=0;i<count;i++){
                    IntPtr row=IntPtr.Add(diskBuffer,i*stride),namePtr=Marshal.ReadIntPtr(row);
                    long offset=namePtr.ToInt64()-diskBuffer.ToInt64();
                    if(offset<count*stride||offset>=diskCapacity)continue;
                    string name=Marshal.PtrToStringUni(namePtr);
                    if(String.IsNullOrEmpty(name)||name[0]<'0'||name[0]>'9')continue;
                    int space=name.IndexOf(' '),index;
                    if(!Int32.TryParse(space<0?name:name.Substring(0,space),out index))continue;
                    DiskSample disk;
                    if(!disks.TryGetValue(index,out disk)){
                        disk=new DiskSample{Index=index,Volumes=space<0?"":name.Substring(space+1).Trim()};
                        disks.Add(index,disk);
                    }
                    if(raw||!priorDisks.Contains(index))continue;
                    var v=(DiskValue)Marshal.PtrToStructure(row,typeof(DiskValue));
                    if(v.Status>1||Double.IsNaN(v.Value)||Double.IsInfinity(v.Value))continue;
                    if(field==0)disk.Active=Percent(100.0-v.Value);
                    else if(v.Value>=0){
                        if(field==1)disk.Read=v.Value/MiB;
                        else disk.Write=v.Value/MiB;
                    }
                }
                return;
            }
        }
        void SampleDisk(Metrics m) {
            if(query==IntPtr.Zero&&Stopwatch.GetTimestamp()>=retryDisk)InitDisk();
            if(query==IntPtr.Zero)return;
            disks.Clear();
            if(PdhCollectQueryData(query)==0){
                if(priorDisks.Count!=0){
                    ReadDiskValues(idleCounter,0);
                    ReadDiskValues(readCounter,1);
                    ReadDiskValues(writeCounter,2);
                }
                // PDH may omit the entire formatted array before a second sample.
                // Publish real instance names immediately, leaving all rates unknown.
                if(disks.Count==0)ReadDiskValues(idleCounter!=IntPtr.Zero?idleCounter:
                    readCounter!=IntPtr.Zero?readCounter:writeCounter,-1);
            }
            priorDisks.Clear();
            if(disks.Count==0){
                if(++diskMisses>=3)CloseDisk();
                return;
            }
            diskMisses=0;
            m.Disks=new DiskSample[disks.Count];
            int pos=0;
            foreach(var item in disks){
                m.Disks[pos++]=item.Value;
                priorDisks.Add(item.Key);
            }
        }

        // Win32 MIB_IF_ROW2 (netioapi.h). Omit names, hardware addresses and identifiers
        // other than the transient LUID used to compare traffic across two snapshots.
        [StructLayout(LayoutKind.Explicit, Size=1352)]
        struct IfRow {
            [FieldOffset(0)] public long Luid;
            [FieldOffset(1128)] public uint Type;
            [FieldOffset(1152)] public byte Flags;
            [FieldOffset(1156)] public int OperStatus;
            [FieldOffset(1164)] public int MediaState;
            [FieldOffset(1208)] public ulong Received;
            [FieldOffset(1280)] public ulong Sent;
        }
        [DllImport("iphlpapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern uint GetIfTable2(out IntPtr rows);
        [DllImport("iphlpapi.dll")]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern void FreeMibTable(IntPtr rows);
        struct Bytes { public ulong Down, Up; }
        Dictionary<long,Bytes> previous = new Dictionary<long,Bytes>(), next = new Dictionary<long,Bytes>();
        long networkTime;
        void SampleNic(Metrics m) {
            IntPtr table;
            if (GetIfTable2(out table)!=0 || table==IntPtr.Zero) return;
            try {
                long now = Stopwatch.GetTimestamp();
                double seconds = (now - networkTime) / (double)Stopwatch.Frequency;
                next.Clear();
                double down=0, up=0;
                bool valid=false;
                int count=Marshal.ReadInt32(table), stride=Marshal.SizeOf(typeof(IfRow));
                for (int i=0; i<count; i++) {
                    IntPtr address=IntPtr.Add(table, 8+i*stride);
                    // Connected physical Ethernet, Wi-Fi and cellular only. Reject NDIS
                    // filters, tunnels, loopback and software virtual switches.
                    byte flags=Marshal.ReadByte(address,1152);
                    if ((flags & 0xFB)!=1) continue;
                    var row = (IfRow)Marshal.PtrToStructure(address, typeof(IfRow));
                    if (row.OperStatus!=1 || row.MediaState==2 ||
                        (row.Type!=6 && row.Type!=71 && row.Type!=243 && row.Type!=244)) continue;
                    next[row.Luid] = new Bytes { Down=row.Received, Up=row.Sent };
                    Bytes last;
                    if (!previous.TryGetValue(row.Luid,out last) || row.Received<last.Down || row.Sent<last.Up) continue;
                    valid=true;
                    down += row.Received-last.Down;
                    up += row.Sent-last.Up;
                }
                var swap=previous;previous=next;next=swap;
                networkTime=now;
                if (valid && seconds>0) {
                    m.Down=down / seconds / MiB;
                    m.Up=up / seconds / MiB;
                }
            } finally { FreeMibTable(table); }
        }

        // Bind only to the system driver, never a DLL next to a downloaded executable.
        [DllImport("nvml.dll", CallingConvention=CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlInit_v2();
        [DllImport("nvml.dll", CallingConvention=CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
        [DllImport("nvml.dll", CallingConvention=CallingConvention.Cdecl, ExactSpelling=true, CharSet=CharSet.Ansi)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetName(IntPtr device, StringBuilder buffer, uint size);
        [StructLayout(LayoutKind.Sequential)]
        struct Utilization { public uint Core, Memory; }
        [DllImport("nvml.dll", CallingConvention=CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out Utilization usage);
        [DllImport("nvml.dll", CallingConvention=CallingConvention.Cdecl)]
        [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int nvmlShutdown();
        IntPtr gpu;
        bool nvml;
        string gpuName="";
        void InitGpu() {
            if (nvmlInit_v2()!=0) return;
            nvml=true;
            IntPtr device;
            if (nvmlDeviceGetHandleByIndex_v2(0,out device)!=0) return;
            gpu=device;
            var name=new StringBuilder(128);
            if (nvmlDeviceGetName(device,name,(uint)name.Capacity)==0) gpuName=name.ToString();
        }
        void SampleGpu(Metrics m) {
            if (gpu==IntPtr.Zero) return;
            m.GpuName=gpuName;
            Utilization usage;
            if (nvmlDeviceGetUtilizationRates(gpu,out usage)==0 && usage.Core<=100)
                m.Gpu=usage.Core;
        }

        public void Dispose() {
            if (closed) return;
            closed=true;
            try { CloseDisk(); } catch (Exception) { }
            if(diskBuffer!=IntPtr.Zero){Marshal.FreeHGlobal(diskBuffer);diskBuffer=IntPtr.Zero;}
            try { if (nvml) nvmlShutdown(); } catch (Exception) { }
        }
    }
}
