using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace NightLab {
    // One Toolhelp snapshot per refresh. No process handles, paths or identities survive Classify.
    internal static class ProcessTree {
        const uint SnapshotProcesses = 2, QueryLimited = 0x1000;
        const int NoMoreFiles = 18;
        const string K = "kernel32.dll";
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct Entry {
            internal uint Size, Usage, Pid;
            internal UIntPtr Heap;
            internal uint Module, Threads, Parent;
            internal int Priority;
            internal uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] internal string Name;
        }
        [DllImport(K, SetLastError=true)] static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport(K, ExactSpelling=true, SetLastError=true)] static extern bool Process32FirstW(IntPtr handle, ref Entry item);
        [DllImport(K, ExactSpelling=true, SetLastError=true)] static extern bool Process32NextW(IntPtr handle, ref Entry item);
        [DllImport(K)] static extern bool CloseHandle(IntPtr handle);
        [DllImport(K)] static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport(K)] static extern bool GetProcessTimes(IntPtr handle, out long start, out long end, out long kernel, out long user);
        [DllImport(K)] static extern void GetSystemTimePreciseAsFileTime(out long stamp);
        [DllImport(K, ExactSpelling=true, CharSet=CharSet.Unicode)]
        static extern bool QueryFullProcessImageNameW(IntPtr handle, uint flags, StringBuilder name, ref uint length);

        sealed class Node {
            internal uint Id, Parent;
            internal string Name, Resources;
            internal Node Root;
            internal long Created;
            internal int Kind; // -1 uncertain link, 0 ordinary, 1 GPT, 2 helper, 3 descendant, 4 Codex
            internal bool Pending, Resolved;
        }
        static bool Same(string a, string b) { return String.Equals(a,b,StringComparison.OrdinalIgnoreCase); }
        static bool Codex(string s) {
            return Same(s,"codex.exe") || (s!=null && s.StartsWith("codex-",StringComparison.OrdinalIgnoreCase));
        }

        // Never infer a link through a process born after the snapshot or after its own child.
        static long Birth(Node n, long cutoff) {
            if (n.Created != 0) return n.Created;
            n.Created = -1;
            IntPtr h = OpenProcess(QueryLimited,false,n.Id);
            if (h == IntPtr.Zero) return -1;
            try {
                long born,end,k,u;
                if (GetProcessTimes(h,out born,out end,out k,out u) && end==0 && born>0 && born<=cutoff)
                    n.Created=born;
            } finally { CloseHandle(h); }
            return n.Created;
        }

        // Called only for a confirmed GPT root and its verified, non-Codex descendants.
        // Re-check creation time on the very handle used for the image path.
        static string Image(Node n) {
            IntPtr h = OpenProcess(QueryLimited,false,n.Id);
            if (h==IntPtr.Zero) return null;
            try {
                long born,end,k,u;
                if (!GetProcessTimes(h,out born,out end,out k,out u) || end!=0 || born!=n.Created) return null;
                var text = new StringBuilder(1024);
                uint length = (uint)text.Capacity;
                return QueryFullProcessImageNameW(h,0,text,ref length) ? text.ToString() : null;
            } finally { CloseHandle(h); }
        }
        static bool Bundled(Node n, Node root) {
            if (root==null) return false;
            if (root.Resources==null) {
                string exe=Image(root);
                int slash=exe==null ? -1 : exe.LastIndexOf('\\');
                root.Resources=slash<0 ? "" : exe.Substring(0,slash+1)+"resources\\";
            }
            if (root.Resources.Length==0) return false;
            string path=Image(n);
            return path!=null && path.StartsWith(root.Resources,StringComparison.OrdinalIgnoreCase);
        }
        static int Resolve(Dictionary<uint,Node> byId, Node n, int depth, long cutoff) {
            if (n.Resolved) return n.Kind;
            if (n.Pending || depth>96) return -1;
            n.Pending=true;
            if (Codex(n.Name)) {
                // The desktop hosts both products. A Codex boundary always wins, including
                // when a descendant is itself named ChatGPT.exe.
                n.Kind=4;
            } else {
                Node p;
                int parent = n.Parent>4 && byId.TryGetValue(n.Parent,out p)
                    ? Resolve(byId,p,depth+1,cutoff) : 0;
                bool app=Same(n.Name,"ChatGPT.exe") || Same(n.Name,"GPT.exe");
                bool helper=n.Name.StartsWith("ChatGPT-",StringComparison.OrdinalIgnoreCase);
                if (parent<0) n.Kind=-1;
                else if (parent==0) {
                    if (app || helper) {
                        n.Kind=Birth(n,cutoff)<0 ? -1 : (app ? 1 : 2);
                        if (n.Kind==1) n.Root=n;
                    }
                } else if (parent==4) {
                    // Only used for exclusion. No need to query the lifetime of the
                    // entire Codex tree just to discard it from the GPT overlay.
                    n.Kind=4;
                } else {
                    p=byId[n.Parent];
                    long parentStart=Birth(p,cutoff), childStart=Birth(n,cutoff);
                    if (parentStart<0 || childStart<parentStart) n.Kind=-1;
                    else {
                        n.Root=p.Root;
                        n.Kind=app || helper || Bundled(n,n.Root) ? 2 : n.Root!=null ? 3 : 0;
                    }
                }
            }
            n.Pending=false;
            n.Resolved=true;
            return n.Kind;
        }

        internal static int[] Classify(List<ProcInfo> snapshot) {
            int[] result=new int[snapshot==null ? 0 : snapshot.Count];
            if (result.Length==0) return result;
            for (int i=0;i<result.Length;i++)
                if (snapshot[i]!=null && Codex(snapshot[i].Name)) result[i]=4;
            var byId=new Dictionary<uint,Node>(result.Length);
            IntPtr h=CreateToolhelp32Snapshot(SnapshotProcesses,0);
            if (h==IntPtr.Zero || h==new IntPtr(-1)) return result;
            long cutoff;
            try {
                GetSystemTimePreciseAsFileTime(out cutoff);
                Entry e=new Entry { Size=(uint)Marshal.SizeOf(typeof(Entry)) };
                if (!Process32FirstW(h,ref e)) return result;
                do {
                    if (e.Pid>4 && !String.IsNullOrEmpty(e.Name))
                        byId[e.Pid]=new Node { Id=e.Pid, Parent=e.Parent, Name=e.Name };
                } while (Process32NextW(h,ref e));
                if (Marshal.GetLastWin32Error()!=NoMoreFiles) return result;
            } finally { CloseHandle(h); }
            for (int i=0;i<result.Length;i++) {
                ProcInfo item=snapshot[i];
                Node n;
                if (item==null || item.Id<=4 || !byId.TryGetValue((uint)item.Id,out n) || !Same(item.Name,n.Name)) continue;
                result[i]=Math.Max(0,Resolve(byId,n,0,cutoff));
            }
            return result;
        }
    }
}
