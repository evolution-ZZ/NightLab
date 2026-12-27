using System;
using System.IO;
using System.Collections.Generic;
using System.Text;

namespace NightLab {
    public sealed partial class Pulse {
        internal readonly Dictionary<string,Job> Ends=new Dictionary<string,Job>();
        internal void Add(Job job) {
            if(job.Sub) { Agents.Add(job); return; }
            if(job.Gpt) {
                // Interleave the two queues so that both appear even with a full first page.
                Jobs.Insert(Math.Min(Jobs.Count,Gpt*2+1),job);
                Gpt++;
            } else { Jobs.Add(job); Main++; }
        }

        // A read-only snapshot of synchronized ChatGPT titles, restricted to positive activity.
        internal static List<Job> ReadChat(string path, Dictionary<string,long> running, GptSignals events, long now) {
            var ids=new StringBuilder("(NULL)");
            foreach(var pair in running) {
                Guid id;
                if(Guid.TryParseExact(pair.Key,"D",out id)&&id!=Guid.Empty) ids.Append(",('").Append(id.ToString("D")).Append("')");
            }
            // A stream may precede the first catalog entry. Reserve a seat for the same
            // ID, but never resurrect archived rows or known non-GPT threads.
            bool stream=ids.Length>6;
            string prefix=stream?"WITH observed(id) AS (VALUES "+ids.ToString()+"), ":"WITH ";
            string extra=stream?" OR lower(thread_id) IN (SELECT id FROM observed)":"";
            string pending=stream?@" UNION ALL SELECT id,'','',-1,0,0 FROM observed
                WHERE id IS NOT NULL AND NOT EXISTS
                    (SELECT 1 FROM local_thread_catalog l WHERE lower(l.thread_id)=observed.id) ":"";
            // Only fetch titles for candidate IDs. A different host may have a newer
            // terminal row for the same ID. Sort before rounding fractional seconds.
            const string recent=@"source_updated_at BETWEEN strftime('%s','now')-3600 AND strftime('%s','now')+5";
            string sql=prefix+@"recent_active(id) AS (
                SELECT lower(thread_id) FROM local_thread_catalog
                WHERE source_kind='chatgpt' AND missing_candidate=0
                  AND chatgpt_async_status IN (1,3,5,6,7) AND "+recent+@")
                SELECT lower(thread_id),substr(trim(display_title),1,80),conversation_origin,
                coalesce(chatgpt_async_status,-1),source_updated_at,
                CASE WHEN chatgpt_async_status IN (2,4) THEN 1 ELSE 0 END
                FROM local_thread_catalog WHERE source_kind='chatgpt' AND missing_candidate=0
                AND ((chatgpt_async_status IN (1,2,3,4,5,6,7) AND "+recent+@"
                      AND lower(thread_id) IN (SELECT id FROM recent_active))
                "+extra+")"+pending+@"
                UNION ALL SELECT '','','',-1,0,0 ORDER BY 5 DESC,6 DESC";
            IntPtr db=IntPtr.Zero, st=IntPtr.Zero;
            try {
                string uri=new Uri(Path.GetFullPath(path)).AbsoluteUri+"?mode=ro";
                if(sqlite3_open_v2(Utf8(uri),out db,1|0x40|0x40000,IntPtr.Zero)!=0)throw new IOException("catalog");
                sqlite3_finalize(Query(db,"PRAGMA query_only=ON",101));
                if(sqlite3_db_readonly(db,Utf8("main"))!=1)throw new IOException("Read-only check failed");
                var rows=new List<Job>();
                var seen=new HashSet<string>();
                st=Query(db,sql,100);
                int rc;
                do {
                    string id=S(st,0);
                    int status=(int)sqlite3_column_int64(st,3);
                    long updated=sqlite3_column_int64(st,4), first;
                    bool observed=running.TryGetValue(id,out first);
                    bool live=status==1||status==3||status==5||status==6||status==7;
                    bool finished=status==2||status==4;
                    if(id.Length>0&&seen.Add(id)&&
                        ((observed&&(!finished||updated<first)) ||
                         (live&&updated>events.EndedAt(id)&&updated>=now-3600&&updated<=now+5))) {
                        string title=S(st,1);
                        if(title.Length==0)title="GPT · 标题同步中";
                        rows.Add(new Job {Key="gpt/"+id,Root="gpt/"+id,Gpt=true,Work=S(st,2)=="tpp",
                            Start=observed?Math.Min(first,now):now,Title=title,Agent=""});
                    }
                    rc=sqlite3_step(st);
                } while(rc==100);
                if(rc!=101)throw new IOException("Chat snapshot interrupted");
                return rows;
            } finally {
                if(st!=IntPtr.Zero)sqlite3_finalize(st);
                if(db!=IntPtr.Zero)sqlite3_close(db);
            }
        }
    }

    internal sealed class Conversations {
        readonly GptSignals signals=new GptSignals();
        Dictionary<string,long> starts=new Dictionary<string,long>();
        Pulse codex;
        internal Pulse Snapshot(bool refreshCodex=true) {
            if(refreshCodex||codex==null) {
                try { codex=Pulse.Read(); } catch { codex=null; }
            }
            var p=new Pulse();
            if(codex!=null){
                p.Last=codex.Last;p.CodexOk=true;
                foreach(Job j in codex.Jobs)p.Add(j);
                p.Agents.AddRange(codex.Agents);
            }
            try {
                var active=signals.Poll();
                signals.CopyEnds(p);
                long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                var rows=Pulse.ReadChat(Path.Combine(Pulse.Home,"sqlite","codex.db"),active,signals,now);
                var next=new Dictionary<string,long>();
                foreach(var row in rows) {
                    long first;
                    if(starts.TryGetValue(row.Key,out first)&&first>signals.EndedAt(row.Key.Substring(4)))row.Start=Math.Min(first,row.Start);
                    next[row.Key]=row.Start;
                }
                starts=next;
                rows.Sort(delegate(Job a,Job b) {
                    int cmp=a.Start.CompareTo(b.Start);return cmp!=0?cmp:string.CompareOrdinal(a.Key,b.Key);
                });
                foreach(var row in rows)p.Add(row);
                p.CatalogOk=true;
            } catch { p.CatalogOk=false; }
            return p.CodexOk||p.CatalogOk?p:null;
        }
    }
}
