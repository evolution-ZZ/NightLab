using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace NightLab {
    // Each published row is independent of the picker, subsequent samples and the handle.
    internal sealed class WatchRow {
        public readonly string Key, Title, Name, State;
        public readonly int Id;
        public readonly long Born;
        public readonly double Cpu, MiB, Read, Write;
        public readonly DateTime Since, Ended;

        internal WatchRow(string key, string title, string name, int id, long born, DateTime since,
                          string state, DateTime ended, double cpu, double mib, double read, double write) {
            Key=key; Title=title; Name=name; Id=id; Born=born; Since=since;
            State=state; Ended=ended; Cpu=cpu; MiB=mib; Read=read; Write=write;
        }
    }

    internal sealed class WatchPool : IDisposable {
        const int Capacity=32;
        const double BytesPerMiB=1048576.0;
        const uint QueryLimited=0x1000, Synchronize=0x100000, WaitTimeout=258;
        const string Kernel="kernel32.dll";
        [StructLayout(LayoutKind.Sequential)]
        struct IoCounters {
            public ulong ReadOps, WriteOps, OtherOps, ReadBytes, WriteBytes, OtherBytes;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct MemoryCounters {
            public uint Size, Faults;
            public UIntPtr PeakWorkingSet, WorkingSet, PeakPaged, Paged, PeakNonPaged, NonPaged, Pagefile, PeakPagefile;
        }
        [DllImport(Kernel)] static extern SafeProcessHandle OpenProcess(uint rights, bool inherit, int pid);
        [DllImport(Kernel)] static extern uint WaitForSingleObject(SafeProcessHandle process, uint millis);
        [DllImport(Kernel)] static extern bool GetProcessTimes(SafeProcessHandle process, out long born,
                                                               out long exit, out long kernel, out long user);
        [DllImport(Kernel)] static extern bool GetProcessIoCounters(SafeProcessHandle process, out IoCounters io);
        [DllImport(Kernel)] static extern bool K32GetProcessMemoryInfo(SafeProcessHandle process, ref MemoryCounters mem, uint size);
        [DllImport(Kernel)] static extern uint GetActiveProcessorCount(ushort group);
        static readonly double Cores=Math.Max(1u,GetActiveProcessorCount(0xffff));
        static readonly uint MemorySize=(uint)Marshal.SizeOf(typeof(MemoryCounters));

        sealed class Entry : IDisposable {
            internal SafeProcessHandle Handle;
            internal string Key, Title, Name;
            internal int Id;
            internal long Born;
            internal DateTime Since;
            long previous, ticks;
            IoCounters lastIo;
            bool hadIo;
            WatchRow terminal;

            public void Dispose() {
                if (Handle!=null) { Handle.Dispose(); Handle=null; }
            }
            WatchRow Row(string state, DateTime end, double cpu=-1, double mib=-1, double read=-1, double write=-1) {
                return new WatchRow(Key,Title,Name,Id,Born,Since,state,end,cpu,mib,read,write);
            }
            internal WatchRow Sample(bool resetRates) {
                if (terminal!=null) return terminal;
                if(resetRates)previous=0;
                long born,exit,kernel,user;
                uint wait=WaitForSingleObject(Handle,0);
                bool timed=GetProcessTimes(Handle,out born,out exit,out kernel,out user) && born==Born;
                if (wait==0 || (timed && exit>0)) {
                    // This is the original kernel object even if the numeric PID is now reused.
                    DateTime end=timed && exit>0 ? DateTime.FromFileTime(exit) : DateTime.Now;
                    terminal=Row("exited",end);
                    Dispose();
                    return terminal;
                }
                if (!timed || wait!=WaitTimeout) {
                    previous=0;
                    return Row("unavailable",DateTime.MinValue);
                }
                long stamp=Stopwatch.GetTimestamp();
                double cpu=-1,read=-1,write=-1;
                var mem=new MemoryCounters{ Size=MemorySize };
                double mib=K32GetProcessMemoryInfo(Handle,ref mem,MemorySize) ?
                    mem.WorkingSet.ToUInt64()/BytesPerMiB : -1;
                // Ignore closely spaced UI refreshes rather than magnifying tiny deltas.
                double dt=(stamp-previous)/(double)Stopwatch.Frequency;
                if (previous==0 || dt>=0.1) {
                    IoCounters io;
                    bool ok=GetProcessIoCounters(Handle,out io);
                    long current=kernel+user;
                    if (previous!=0) {
                        if (current>=ticks)
                            cpu=Math.Min(100.0,(current-ticks)*100.0/TimeSpan.TicksPerSecond/dt/Cores);
                        // Process transfer counters include non-disk I/O.
                        if (ok && hadIo) {
                            if (io.ReadBytes>=lastIo.ReadBytes) read=(io.ReadBytes-lastIo.ReadBytes)/BytesPerMiB/dt;
                            if (io.WriteBytes>=lastIo.WriteBytes) write=(io.WriteBytes-lastIo.WriteBytes)/BytesPerMiB/dt;
                        }
                    }
                    previous=stamp; ticks=current; lastIo=io; hadIo=ok;
                }
                return Row("running",DateTime.MinValue,cpu,mib,read,write);
            }
        }

        readonly object gate=new object();
        readonly List<Entry> entries=new List<Entry>();
        bool closed;
        int Find(string key) {
            for (int i=0;i<entries.Count;i++) if (entries[i].Key==key) return i;
            return -1;
        }

        public bool Add(string key, string title, ProcInfo info) {
            if (String.IsNullOrWhiteSpace(key) || info==null || info.Id<=4 || String.IsNullOrWhiteSpace(info.Name)) return false;
            lock (gate) {
                int index=Find(key);
                if (closed || (index<0 && entries.Count>=Capacity)) return false;
                // Never reopen a PID while sampling. A replacement must pass every check
                // before we release an existing watch, so a failed pick is harmless.
                SafeProcessHandle handle=OpenProcess(QueryLimited|Synchronize,false,info.Id);
                try {
                    long born,exit,kernel,user;
                    if (handle==null || handle.IsInvalid ||
                        !GetProcessTimes(handle,out born,out exit,out kernel,out user) ||
                        born<=0 || exit!=0 || (info.SnapshotAt!=0 && born>info.SnapshotAt) ||
                        WaitForSingleObject(handle,0)!=WaitTimeout) return false;
                    if (index>=0 && entries[index].Id==info.Id && entries[index].Born==born) {
                        entries[index].Title=title??"";
                        return true;
                    }
                    var e=new Entry { Key=key,Title=title??"",Name=info.Name,Id=info.Id,Born=born,
                                      Since=DateTime.Now,Handle=handle };
                    if (index>=0) { entries[index].Dispose(); entries[index]=e; }
                    else entries.Add(e);
                    handle=null;
                    return true;
                } finally { if (handle!=null) handle.Dispose(); }
            }
        }
        public void Remove(string key) {
            lock (gate) {
                int i=Find(key);
                if (i<0) return;
                entries[i].Dispose();
                entries.RemoveAt(i);
            }
        }
        public List<WatchRow> Sample(bool resetRates=false) {
            lock (gate) {
                var rows=new List<WatchRow>(entries.Count);
                foreach (Entry entry in entries) rows.Add(entry.Sample(resetRates));
                return rows;
            }
        }
        public void Dispose() {
            lock (gate) {
                closed=true;
                foreach (Entry e in entries) e.Dispose();
                entries.Clear();
            }
        }
    }
}
