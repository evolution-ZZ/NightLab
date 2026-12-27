using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;

namespace NightLab {
    public sealed class Job {
        public string Key, Root, Title, Agent;
        public string State="", Turn="", Model="", WaitKind="";
        internal string WaitId="";
        public long Tokens=-1, Context=-1, Limit=-1, End=0;
        internal long Ordinal=-1; // Guard against a new turn starting between the two read-only snapshots.
        public int Depth;
        public bool Handoff,Gpt,Work,FromSidebar;
        public long Start;
        public bool Sub {get{return Depth!=0;}}
    }
    public sealed partial class Pulse {
        public readonly List<Job> Jobs = new List<Job>();
        public readonly List<Job> Agents = new List<Job>();
        static string S(IntPtr st,int i) {
            string text=Marshal.PtrToStringUni(sqlite3_column_text16(st,i))??"";
            return Regex.Replace(text,@"[\u0000-\u001f\u007f\u202a-\u202e\u2066-\u2069]+"," ").Trim();
        }
        [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_text16(IntPtr st,int index);
        public int Main,Gpt;
        public bool CatalogOk,CodexOk,SidebarOk;
        public int SidebarCount,Unmatched;
        public int Subs { get { return Agents.Count; } }
        public long Last;
        public int Total { get { return Jobs.Count + Subs; } }
        public static string Home {
            get {
                string e=Environment.GetEnvironmentVariable("CODEX_HOME");
                return !String.IsNullOrEmpty(e) ? e : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".codex");
            }
        }
        // Thread labels stay in memory. Do not query conversation text, command lines or file paths.
        const string Stats=@"WITH RECURSIVE active(id,started,nick,ordinal) AS (
            SELECT s.id, t.started_at, substr(trim(s.agent_nickname),1,32), t.rollout_ordinal
              FROM st.threads s JOIN main.thread_turns t ON t.thread_id=s.id
             WHERE s.archived=0 AND s.updated_at>=strftime('%s','now')-600
               AND t.rollout_ordinal=(SELECT max(x.rollout_ordinal) FROM main.thread_turns x WHERE x.thread_id=s.id)
               AND t.status='inProgress'
        ), climb(id,node,depth) AS (
            SELECT id,id,0 FROM active UNION ALL
            SELECT c.id,e.parent_thread_id,c.depth+1 FROM climb c JOIN st.thread_spawn_edges e ON e.child_thread_id=c.node WHERE c.depth<16
        ), finish AS (
            SELECT max(y.completed_at) AS ts FROM st.threads s JOIN main.thread_turns y ON s.id=y.thread_id
            WHERE s.archived=0 AND s.updated_at>=strftime('%s','now')-86400
              AND y.status='completed' AND y.completed_at>=strftime('%s','now')-86400
        ), labeled AS (
            SELECT a.id,c.node AS root_id,c.depth,a.started,
                   substr(coalesce(nullif(trim(r.name),''), CASE WHEN length(trim(r.title)) BETWEEN 1 AND 48
                   AND instr(r.title,char(10))=0 AND instr(r.title,char(13))=0 THEN trim(r.title) END,'主任务'),1,72) AS name,
                   CASE WHEN c.depth>0 THEN coalesce(nullif(a.nick,''),'子代理') ELSE '' END AS nickname,
                   CASE WHEN r.thread_source='chatgpt_handoff' THEN 1 ELSE 0 END AS handoff, a.ordinal
            FROM climb c JOIN active a ON a.id=c.id LEFT JOIN st.threads r ON r.id=c.node
            WHERE NOT EXISTS(SELECT 1 FROM st.thread_spawn_edges e WHERE e.child_thread_id=c.node)
        )
        SELECT l.id,l.root_id,l.depth,l.started,l.name,l.nickname,f.ts,l.handoff,l.ordinal FROM finish f LEFT JOIN labeled l ON 1=1
        ORDER BY l.depth,l.started,l.id";
        const string dll = "winsqlite3.dll";
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
        [DllImport(dll,CharSet=CharSet.Unicode,ExactSpelling=true,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare16_v2(IntPtr db, string sql,int nByte,out IntPtr stmt,IntPtr tail);
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern long sqlite3_column_int64(IntPtr stmt,int index);
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_db_readonly(IntPtr db,byte[] name);
        static byte[] Utf8(string s){return Encoding.UTF8.GetBytes(s+"\0");}
        static IntPtr Query(IntPtr db, string sql, int result) {
            IntPtr st;
            int rc=sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero);
            if(rc!=0)throw new IOException("prepare "+rc);
            rc=sqlite3_step(st);
            if(rc!=result){sqlite3_finalize(st);throw new IOException("step "+rc);}
            return st;
        }
        static string ReadUri(string file){return new Uri(Path.Combine(Home,file)).AbsoluteUri+"?mode=ro";}
        static IntPtr OpenHistory() {
            IntPtr db=IntPtr.Zero;
            try{
                if(sqlite3_open_v2(Utf8(ReadUri("thread_history_1.sqlite")),out db,1|0x40|0x40000,IntPtr.Zero)!=0)
                    throw new IOException("read-only database unavailable");
                sqlite3_finalize(Query(db,"PRAGMA query_only=ON",101));
                sqlite3_finalize(Query(db,"ATTACH DATABASE '"+ReadUri("state_5.sqlite").Replace("'","''")+"' AS st",101));
                if(sqlite3_db_readonly(db,Utf8("main"))!=1 || sqlite3_db_readonly(db,Utf8("st"))!=1)
                    throw new IOException("Read-only check failed");
                return db;
            } catch {
                if(db!=IntPtr.Zero)sqlite3_close(db);
                throw;
            }
        }
        public static Pulse Read() {
            IntPtr db=OpenHistory(), st=IntPtr.Zero;
            try{
                st=Query(db,Stats,100);
                Pulse p=new Pulse{Last=sqlite3_column_int64(st,6),CodexOk=true};
                int rc;
                do{
                    string key=S(st,0);
                    if(key.Length>0){
                        var row=new Job{Key=key,Root=S(st,1),Depth=(int)sqlite3_column_int64(st,2),Start=sqlite3_column_int64(st,3),Title=S(st,4),Agent=S(st,5)};
                        row.Handoff=sqlite3_column_int64(st,7)==1;
                        row.Ordinal=sqlite3_column_int64(st,8);
                        p.Add(row);
                    }
                    rc=sqlite3_step(st);
                }while(rc==100);
                if(rc!=101)throw new IOException("Snapshot interrupted");
                return p;
            }finally{
                if(st!=IntPtr.Zero)sqlite3_finalize(st);
                if(db!=IntPtr.Zero)sqlite3_close(db);
            }
        }
    }
}
