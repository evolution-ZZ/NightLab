using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Globalization;

namespace NightLab {
    public sealed partial class Pulse {
        // Keep the SQLite transaction short. Session files are opened only after it closes.
        internal sealed class ActivityRow {
            internal Job Job;
            internal string File;
            internal long Begin, Until;
        }

        // Preserve *all* recently closed turns, including two turns in the same second.
        // Rely on explicit final states. Missing rows, a quiet agent or a missing log
        // never signify completion. Only the newest turn may use thread-wide metadata.
        const string ActivitySql = @"WITH RECURSIVE wanted AS (
            SELECT s.id,t.turn_id,t.rollout_ordinal,t.started_at,t.completed_at,t.status,
                   substr(trim(s.agent_nickname),1,32) AS nick,
                   (SELECT max(x.rollout_ordinal) FROM main.thread_turns x WHERE x.thread_id=s.id) AS latest,
                   s.tokens_used,s.model,s.rollout_path,t.rollout_byte_offset,t.rollout_end_byte_offset
              FROM st.threads s JOIN main.thread_turns t ON t.thread_id=s.id
             WHERE s.archived=0 AND s.updated_at>=@since-600 AND t.turn_id IS NOT NULL AND (
                 (t.status='inProgress' AND s.updated_at>=strftime('%s','now')-600)
                 OR (t.status IN ('completed','failed','interrupted','cancelled','canceled','aborted')
                     AND t.completed_at BETWEEN @since AND @now+5))
        ), climb(id,node,depth) AS (
            SELECT DISTINCT id,id,0 FROM wanted UNION ALL
            SELECT c.id,e.parent_thread_id,c.depth+1 FROM climb c
            JOIN st.thread_spawn_edges e ON e.child_thread_id=c.node WHERE c.depth<16
        )
        SELECT w.id,w.turn_id,w.rollout_ordinal,w.started_at,w.completed_at,w.status,
               c.node,c.depth,CASE WHEN c.depth>0 THEN coalesce(nullif(w.nick,''),'子代理') ELSE '' END,
               CASE WHEN w.status<>'inProgress' THEN
                   substr(coalesce(nullif(trim(r.name),''),CASE WHEN length(trim(r.title)) BETWEEN 1 AND 48
                   AND instr(r.title,char(10))=0 AND instr(r.title,char(13))=0 THEN trim(r.title) END,'主任务'),1,72) END,
               CASE WHEN w.latest=w.rollout_ordinal AND w.tokens_used>0 THEN w.tokens_used ELSE -1 END,
               CASE WHEN w.latest=w.rollout_ordinal THEN substr(w.model,1,80) END,
               w.rollout_path,coalesce(w.rollout_byte_offset,0),coalesce(w.rollout_end_byte_offset,-1),
               CASE WHEN r.thread_source='chatgpt_handoff' THEN 1 ELSE 0 END
          FROM wanted w JOIN climb c ON c.id=w.id LEFT JOIN st.threads r ON r.id=c.node
         WHERE (w.status<>'inProgress' OR w.latest=w.rollout_ordinal)
           AND NOT EXISTS(SELECT 1 FROM st.thread_spawn_edges e WHERE e.child_thread_id=c.node)
         ORDER BY w.completed_at,w.rollout_ordinal,w.id";

        internal static List<ActivityRow> ActivityRows(long since,long now) {
            var rows=new List<ActivityRow>();
            IntPtr db=OpenHistory(), st=IntPtr.Zero;
            try {
                string sql=ActivitySql.Replace("@since",since.ToString(CultureInfo.InvariantCulture))
                                      .Replace("@now",now.ToString(CultureInfo.InvariantCulture));
                if(sqlite3_prepare16_v2(db,sql,-1,out st,IntPtr.Zero)!=0) throw new IOException("Activity schema unavailable");
                int rc;
                while((rc=sqlite3_step(st))==100) {
                    string status=S(st,5);
                    var j=new Job {
                        Key=S(st,0), Turn=S(st,1), Ordinal=sqlite3_column_int64(st,2),
                        Start=sqlite3_column_int64(st,3), End=sqlite3_column_int64(st,4),
                        State=status=="inProgress"?"running":status=="completed"?"completed":status=="failed"?"failed":"stopped",
                        Root=S(st,6), Depth=(int)sqlite3_column_int64(st,7), Agent=S(st,8), Title=S(st,9),
                        Tokens=sqlite3_column_int64(st,10), Model=S(st,11), Handoff=sqlite3_column_int64(st,15)==1
                    };
                    if(j.Key.Length!=0 && j.Turn.Length!=0) rows.Add(new ActivityRow {
                        Job=j, File=S(st,12), Begin=sqlite3_column_int64(st,13), Until=sqlite3_column_int64(st,14)
                    });
                }
                if(rc!=101) throw new IOException("Activity snapshot interrupted");
                return rows;
            } finally {
                if(st!=IntPtr.Zero) sqlite3_finalize(st);
                sqlite3_close(db);
            }
        }
    }

    // Called serially for each fresh Codex snapshot. Does not read the ChatGPT catalog.
    public sealed class ActivityReader {
        const int Window=256*1024;
        readonly byte[] buffer=new byte[Window];
        readonly Dictionary<string,long> seen=new Dictionary<string,long>(StringComparer.Ordinal);
        Dictionary<string,Cursor> cursors=new Dictionary<string,Cursor>(StringComparer.Ordinal);
        long baseline,previous;

        public List<Job> Read(Pulse pulse) {
            var results=new List<Job>();
            if(pulse==null || !pulse.CodexOk) return results;
            var active=new Dictionary<string,Job>(StringComparer.Ordinal);
            foreach(var job in pulse.Jobs) if(!job.Gpt) active[job.Key]=job;
            foreach(var job in pulse.Agents) if(!job.Gpt) active[job.Key]=job;
            foreach(var job in active.Values) {
                job.State="running"; job.WaitKind=job.WaitId="";
            }
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            // Overlap protects against late projections. A missing source keeps the last
            // successful watermark. Limit recovery after a long sleep to one hour.
            long since=previous==0?now-90:Math.Max(now-3600,previous-90);
            List<Pulse.ActivityRow> rows;
            try { rows=Pulse.ActivityRows(since,now); }
            catch(IOException) { return results; }
            bool initial=baseline==0;
            if(initial) baseline=now;
            var next=new Dictionary<string,Cursor>(StringComparer.Ordinal);
            foreach(string k in new List<string>(seen.Keys)) if(seen[k]<since) seen.Remove(k);
            foreach(var row in rows) {
                Job j=row.Job;
                string identity=j.Key+"\n"+j.Turn;
                bool ended=j.State!="running";
                if(ended) {
                    // This turn may have closed between Pulse.Read and ActivityRows.
                    // Deliver it with the next fresh snapshot rather than showing the
                    // same turn as both active and closed on this refresh.
                    Job stillActive;
                    if(active.TryGetValue(j.Key,out stillActive) && stillActive.Ordinal>=0 &&
                       stillActive.Ordinal==j.Ordinal) continue;
                    if(j.End<baseline || seen.ContainsKey(identity)) continue;
                    seen[identity]=j.End;
                    if(initial) continue;
                } else {
                    Job live;
                    if(!active.TryGetValue(j.Key,out live) || (live.Ordinal>=0 && live.Ordinal!=j.Ordinal)
                       || (live.Start>0 && live.Start!=j.Start)) continue;
                    live.Turn=j.Turn; live.Tokens=j.Tokens; live.Model=j.Model;
                    live.Context=live.Limit=-1;
                    j=live;
                }
                Cursor cursor;
                if(!cursors.TryGetValue(identity,out cursor)) cursor=new Cursor();
                if(!ended) next[identity]=cursor;
                try { Tail(row,cursor,ended); }
                catch(IOException) { }
                catch(UnauthorizedAccessException) { }
                catch(ArgumentException) { }
                catch(NotSupportedException) { }
                cursor.Apply(j,now,ended);
                if(ended) results.Add(j);
            }
            previous=now;
            cursors=next;
            return results;
        }

        void Tail(Pulse.ActivityRow row,Cursor cursor,bool ended) {
            string path=row.File;
            if(path.StartsWith(@"\\?\",StringComparison.Ordinal)) path=path.Substring(4);
            // Never follow arbitrary paths from the index. Only regular, local rollout
            // files below CODEX_HOME/sessions qualify. No log or title is persisted.
            if(path.Length<4 || path[1]!=':' || !Path.IsPathRooted(path) ||
               path.IndexOf(':',2)>=0 || !path.EndsWith(".jsonl",StringComparison.OrdinalIgnoreCase)) return;
            path=Path.GetFullPath(path);
            string folder=Path.GetFullPath(Path.Combine(Pulse.Home,"sessions"))+Path.DirectorySeparatorChar;
            if(!path.StartsWith(folder,StringComparison.OrdinalIgnoreCase)) return;
            for(string p=path; p!=null && p.Length>=folder.Length-1; p=Path.GetDirectoryName(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) return;
            if(ended && row.Until<0) return;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)) {
                long end=ended?Math.Min(f.Length,row.Until):f.Length;
                long begin=Math.Max(0,row.Begin);
                if(end<cursor.Offset || end-cursor.Offset>Window) cursor.Reset();
                long from=Math.Max(Math.Max(begin,cursor.Offset),end-Window);
                if(from>=end) return;
                bool skipped=from>Math.Max(begin,cursor.Offset);
                f.Position=from;
                int count=0;
                try {
                    while(count<end-from) {
                        int amount=f.Read(buffer,count,(int)(end-from)-count);
                        if(amount==0) break;
                        count+=amount;
                    }
                    int at=0;
                    while(at<count) {
                        int newline=Array.IndexOf(buffer,(byte)10,at,count-at);
                        if(newline<0) break; // an unfinished record is retried next time
                        if(!skipped) cursor.Event(new Json(buffer,at,newline),row.Job.Turn);
                        at=newline+1;
                        skipped=false;
                    }
                    cursor.Offset=from+at;
                } finally { Array.Clear(buffer,0,count); }
            }
        }

        sealed class Cursor {
            internal long Offset;
            long total=-1,context=-1,limit=-1,activityAt;
            string state="running",model="";
            bool differentTurn;

            // A tool call and its server request can report different IDs for the
            // same pending action. Keep both until either one receives a reply.
            sealed class Pending {
                internal string Kind,Identity;
                internal readonly HashSet<string> Ids=new HashSet<string>(StringComparer.Ordinal);
                internal bool Matches(string call,string request) {
                    return Ids.Contains(call) || Ids.Contains(request);
                }
            }
            readonly List<Pending> pending=new List<Pending>();

            void Request(string kind,string call,string request) {
                if(call.Length==0 && request.Length==0) return;
                var item=new Pending { Kind=kind, Identity=call.Length==0?request:call };
                if(call.Length!=0) item.Ids.Add(call);
                if(request.Length!=0) item.Ids.Add(request);
                // An event containing both IDs can join two earlier observations.
                for(int i=pending.Count-1;i>=0;i--) {
                    if(!pending[i].Matches(call,request)) continue;
                    item.Identity=pending[i].Identity;
                    item.Ids.UnionWith(pending[i].Ids);
                    pending.RemoveAt(i);
                }
                pending.Add(item);
            }

            internal void Reset() {
                Offset=activityAt=0; total=context=limit=-1;
                state="running"; model=""; pending.Clear(); differentTurn=false;
            }
            internal void Apply(Job j,long now,bool ended) {
                // Thread token consumption can include repeated cached inputs. Context
                // is the latest inference's reported usage, never the running sum.
                if(total>=0) j.Tokens=Math.Max(j.Tokens,total);
                j.Context=context; j.Limit=limit;
                if(model.Length>0) j.Model=model;
                if(ended) return;
                if(pending.Count!=0) {
                    var latest=pending[pending.Count-1];
                    j.State="waiting"; j.WaitKind=latest.Kind; j.WaitId=latest.Identity;
                }
                else if(activityAt>=now-30 && activityAt<=now+5) j.State=state;
            }

            static string Action(string kind) {
                switch(kind) {
                    case "reasoning": case "Reasoning": case "agent_reasoning": return "thinking";
                    case "message": case "agent_message": case "AgentMessage":
                    case "FileChange": case "apply_patch": case "write_file": case "edit_file":
                    case "patch_apply_begin": return "writing";
                    case "ImageView": case "WebSearch": case "WebSearchCall": case "view_image":
                    case "web_search": case "web_search_call": case "web_search_begin":
                    case "read_file": case "read_mcp_resource": case "list_mcp_resources":
                    case "list_dir": case "grep_files": return "reading";
                    case "CommandExecution": case "McpToolCall": case "SubAgentActivity":
                    case "exec_command_begin": case "mcp_tool_call_begin": case "local_shell_call":
                    case "code_interpreter_call": return "executing";
                }
                return "";
            }
            static string WaitingFor(string kind) {
                switch(kind) {
                    case "request_user_input": case "request_user_input_async":
                    case "mcp_elicitation_request": return "input";
                    case "exec_approval_request": case "apply_patch_approval_request":
                    case "request_permissions": case "request_permissions_approval":
                    case "request_approval": return "approval";
                }
                return "";
            }

            internal void Event(Json record,string turn) {
                string type=record.Get("type").Tag();
                if(type!="event_msg" && type!="response_item" && type!="turn_context" && type!="token_usage_record") return;
                Json p=record.Get("payload");
                string kind=p.Get("type").Tag(), turnId=p.Get("turn_id").Tag();
                if(type=="turn_context" || (type=="event_msg" && (kind=="task_started" || kind=="turn_started"))) {
                    differentTurn=turnId.Length!=0 && turnId!=turn;
                    if(differentTurn) return;
                    string name=p.Get("model").Tag();
                    if(name.Length>0) model=name;
                    long window=p.Get("model_context_window").Integer();
                    if(window>0) limit=window;
                    return;
                }
                if(differentTurn || (turnId.Length!=0 && turnId!=turn)) return;
                if(type=="event_msg" && (kind=="context_compacted" || kind=="context_compaction")) {
                    context=-1;
                    return;
                }
                if(type=="token_usage_record") {
                    long used=p.Get("thread_token_usage").Get("total_tokens").Integer();
                    if(used>=0) total=used;
                    return;
                }
                if(type=="event_msg" && kind=="token_count") {
                    Json info=p.Get("info");
                    long used=info.Get("total_token_usage").Get("total_tokens").Integer();
                    long last=info.Get("last_token_usage").Get("total_tokens").Integer();
                    long window=info.Get("model_context_window").Integer();
                    if(used>=0) total=used;
                    if(last>=0) context=last;
                    if(window>0) limit=window;
                    return;
                }
                bool tool=type=="response_item" && (kind=="function_call" || kind=="custom_tool_call");
                bool answer=kind=="function_call_output" || kind=="custom_tool_call_output" ||
                    kind=="user_input_response" || kind=="request_user_input_response" ||
                    kind=="exec_approval_response" || kind=="apply_patch_approval_response" ||
                    kind=="mcp_elicitation_response" || kind=="server_request_resolved" ||
                    kind=="exec_command_begin" || kind=="patch_apply_begin" || kind=="request_permissions_response";
                string action=tool?p.Get("name").Tag():kind;
                if(tool) action=action.Substring(action.LastIndexOf('.')+1);
                string reason=WaitingFor(action);
                if(answer || reason.Length!=0) {
                    string id=p.Get("call_id").Id(), other=p.Get("request_id").Id();
                    if(reason.Length!=0) {
                        Request(reason,id,other);
                        return;
                    }
                    if(pending.RemoveAll(item=>item.Matches(id,other))!=0) state="running";
                }
                if(type=="event_msg" && (kind=="item_completed" || kind=="item_started")) {
                    Json item=p.Get("item");
                    action=item.Get("type").Tag();
                    if(action=="McpToolCall" && item.Get("readOnlyHint").IsTrue) action="read_file";
                }
                if(action=="message" && p.Get("role").Tag()!="assistant") return;
                string next=Action(action);
                if(next.Length==0 && tool) next="executing";
                if(next.Length==0) return;
                DateTimeOffset stamp;
                if(!DateTimeOffset.TryParse(record.Get("timestamp").Tag(),CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out stamp)) return;
                state=next; activityAt=stamp.ToUnixTimeSeconds();
            }
        }

        // A bounded view of a JSON value, with direct-child lookup. Skip nested strings
        // and objects in place, so command arguments, output, reasoning and messages
        // never become .NET strings or act as control signals.
        struct Json {
            readonly byte[] data;
            readonly int start, end;
            internal Json(byte[] bytes,int from,int until) { data=bytes; start=from; end=until; }
            int Space(int i) { while(i<end && data[i]<=32) i++; return i; }
            int Quoted(int i) {
                while(++i<end) {
                    if(data[i]=='"') return i+1;
                    if(data[i]=='\\') i++;
                }
                return end+1;
            }
            int Skip(int i) {
                if(data[i]=='"') return Quoted(i);
                if(data[i]!='{' && data[i]!='[') {
                    while(i<end && data[i]!=',' && data[i]!='}' && data[i]>32) i++;
                    return i;
                }
                int depth=0;
                for(; i<end; i++) {
                    byte b=data[i];
                    if(b=='"') i=Quoted(i)-1;
                    else if(b=='{' || b=='[') depth++;
                    else if((b=='}'||b==']') && --depth==0) return i+1;
                }
                return end+1;
            }
            bool Match(int i,string key) {
                for(int n=0;n<key.Length;n++) if(data[i+n]!=key[n]) return false;
                return true;
            }
            internal Json Get(string key) {
                int i=Space(start);
                if(i>=end || data[i++]!='{') return default(Json);
                while((i=Space(i))<end && data[i]=='"') {
                    int after=Quoted(i);
                    if(after>end) break;
                    bool found=after-i==key.Length+2 && Match(i+1,key);
                    i=Space(after);
                    if(i>=end || data[i++]!=':') break;
                    i=Space(i);
                    if(i>=end) break;
                    after=Skip(i);
                    if(after>end || after==i) break;
                    if(found) return new Json(data,i,after);
                    i=Space(after);
                    if(i>=end || data[i++]!=',') break;
                }
                return default(Json);
            }
            internal string Tag() {
                if(end-start<3 || end-start>162 || data[start]!='"' || data[end-1]!='"') return "";
                for(int i=start+1;i<end-1;i++) if(data[i]<33 || data[i]>126 || data[i]=='\\') return "";
                return Encoding.ASCII.GetString(data,start+1,end-start-2);
            }
            internal bool IsTrue { get { return end-start==4 && Match(start,"true"); } }
            internal string Id() {
                long n=Integer();
                return n<0?Tag():n.ToString(CultureInfo.InvariantCulture);
            }
            internal long Integer() {
                if(end<=start || end-start>18) return -1;
                long value=0;
                for(int i=start;i<end;i++) {
                    int digit=data[i]-48;
                    if(digit<0 || digit>9) return -1;
                    value=value*10+digit;
                }
                return value;
            }
        }
    }
}
