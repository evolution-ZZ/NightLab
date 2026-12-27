# Synthetic fixtures by default. -LocalCounts prints only anonymous aggregate counts and timings.
[CmdletBinding()]
param([switch]$LocalCounts)
$ErrorActionPreference='Stop'
$compiler=Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$box=(New-Item -ItemType Directory -Path (Join-Path $PSScriptRoot ('activity-'+[Guid]::NewGuid().ToString('N')))).FullName
$sessions=Join-Path $box 'sessions'
try {
    [void](New-Item -ItemType Directory -Path $sessions)
    $code=@'
using System;
using System.IO;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NightLab;
namespace NightLab {
    public sealed partial class Pulse {
        internal void Add(Job j) { if(j.Sub) Agents.Add(j); else Jobs.Add(j); }
    }
}
static class ActivitySpec {
    static int checks;
    static readonly Encoding Utf=new UTF8Encoding(false);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr cb,IntPtr arg,IntPtr err);
    [DllImport("winsqlite3.dll",CallingConvention=CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);
    static void Check(bool ok,string reason){
        if(!ok){ Console.Error.WriteLine("Activity check failed: "+reason); Environment.Exit(1); }
        checks++;
    }
    static void Sql(string file,string sql){
        IntPtr d;
        if(sqlite3_open_v2(Utf.GetBytes(Path.Combine(Pulse.Home,file+".sqlite")+"\0"),out d,6,IntPtr.Zero)!=0)
            throw new Exception("Fixture open");
        try {
            if(sqlite3_exec(d,Utf.GetBytes(sql+"\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero)!=0)
                throw new Exception("Fixture setup");
        } finally { sqlite3_close(d); }
    }
    static string Event(string type,string data) {
        return "{\"timestamp\":\""+DateTime.UtcNow.ToString("o")+"\",\"type\":\""+type+"\",\"payload\":"+data+"}\n";
    }
    static string Action(string name) {
        return Event("response_item","{\"type\":\"function_call\",\"name\":\""+name+"\",\"call_id\":\"req-1\"}");
    }
    static void Local(){
        var a=new ActivityReader();
        for(int i=0;i<3;i++) {
            var p=Pulse.Read();
            var w=Stopwatch.StartNew();
            var ends=a.Read(p);
            w.Stop();
            int turns=0,usage=0,context=0,limit=0,events=0;
            p.Jobs.AddRange(p.Agents);
            foreach(var j in p.Jobs) {
                if(j.Turn!="")turns++;
                if(j.Tokens>=0)usage++;
                if(j.Context>=0)context++;
                if(j.Limit>0)limit++;
                if(j.State!=""&&j.State!="running")events++;
            }
            Console.WriteLine("active={0} matched={1} totals={2} contexts={3} windows={4} classified={5} terminal={6} elapsed={7:f2}ms",
                p.Jobs.Count,turns,usage,context,limit,events,ends.Count,w.Elapsed.TotalMilliseconds);
            Check(turns==p.Jobs.Count,"Live data changed or snapshot unavailable");
            if(i==0)Check(ends.Count==0,"Startup event");
        }
    }
    static void Main(string[] args) {
        if(args.Length==1 && args[0]=="counts"){Local();return;}
        Environment.SetEnvironmentVariable("CODEX_HOME",AppDomain.CurrentDomain.BaseDirectory);
        string f=Path.Combine(Pulse.Home,"sessions","fixture.jsonl");
        string escaped=f.Replace("'","''");
        string history="thread_history_1", catalog="state_5";
        const string clock="cast(strftime('%s','now') as integer)";
        Sql(catalog,@"CREATE TABLE threads(id TEXT PRIMARY KEY,name TEXT,title TEXT,agent_nickname TEXT,updated_at INTEGER,
                        archived INTEGER,thread_source TEXT,tokens_used INTEGER,model TEXT,rollout_path TEXT);
                    CREATE TABLE thread_spawn_edges(child_thread_id TEXT PRIMARY KEY,parent_thread_id TEXT);
                    INSERT INTO threads VALUES ('r','R','','',@now,0,'user',123456,'model-x','@path'),
                        ('c','','','C',@now,0,'subagent',0,NULL,''),
                        ('d','','','D',@now,0,'subagent',0,NULL,'');
                    INSERT INTO thread_spawn_edges VALUES ('c','r'),('d','c');".Replace("@now",clock).Replace("@path",escaped));
        Sql(history,@"CREATE TABLE thread_turns(thread_id TEXT,turn_id TEXT,rollout_ordinal INTEGER,started_at INTEGER,
                      completed_at INTEGER,status TEXT,rollout_byte_offset INTEGER,rollout_end_byte_offset INTEGER);
                    INSERT INTO thread_turns VALUES ('r','old',0,@now-5,@now,'completed',0,0),
                      ('r','now',1,@now,NULL,'inProgress',0,NULL),('c','child',2,@now,NULL,'inProgress',0,NULL),
                      ('d','grand',3,@now,NULL,'inProgress',0,NULL);".Replace("@now",clock));
        string tokens=Event("event_msg","{\"type\":\"token_count\",\"info\":{\"total_token_usage\":{\"total_tokens\":123456},\"last_token_usage\":{\"total_tokens\":2234},\"model_context_window\":64000}}");
        string head=Event("event_msg","{\"type\":\"task_started\",\"turn_id\":\"now\"}");
        File.WriteAllText(f,head+tokens+Event("response_item","{\"type\":\"reasoning\"}"),Utf);
        var a=new ActivityReader();
        var p=Pulse.Read();
        Check(a.Read(p).Count==0,"Historical events");
        var j=p.Jobs[0];
        Check(j.Key=="r"&&j.Turn=="now"&&j.Model=="model-x"&&j.State=="thinking","Identity and reasoning");
        Check(j.Tokens==123456&&j.Context==2234&&j.Limit==64000,"Cumulative vs current usage");
        Check(p.Agents[0].Tokens==-1&&p.Agents[0].Context==-1&&p.Agents[0].State=="running","Missing counters");
        Check(a.Read(null).Count==0&&a.Read(new Pulse()).Count==0,"Missing snapshot");
        foreach(var pair in new[]{"read_file:reading","apply_patch:writing","exec:executing","request_user_input:waiting"}) {
            File.AppendAllText(f,Action(pair.Split(':')[0]),Utf);
            p=Pulse.Read();
            Check(a.Read(p).Count==0&&p.Jobs[0].State==pair.Split(':')[1],"Action "+pair);
        }
        Check(p.Jobs[0].WaitKind=="input","Input reason");
        File.AppendAllText(f,Event("response_item","{\"type\":\"function_call_output\",\"call_id\":\"other\"}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="waiting","Unrelated tool result");
        string answer=Event("response_item","{\"type\":\"function_call_output\",\"call_id\":\"req-1\"}");
        File.AppendAllText(f,answer.TrimEnd('\n'),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="waiting","Incomplete line");
        File.AppendAllText(f,"\n"+Event("response_item","{\"type\":\"message\",\"role\":\"user\",\"content\":[{\"type\":\"exec_approval_request\"}]}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="running","Resolve and ignore nested controls");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"exec_approval_request\",\"request_id\":\"a\"}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="approval","Approval");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"exec_approval_response\",\"request_id\":\"a\"}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="","End approval");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"request_permissions\",\"call_id\":\"b\",\"request_id\":99}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="approval","Permission request");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"server_request_resolved\",\"request_id\":99}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="","Resolve numeric request ID");
        File.AppendAllText(f,Action("functions.request_user_input")+answer,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="running","Qualified input tool");
        string ask=Action("functions.request_user_input_async");
        string approve=Event("event_msg","{\"type\":\"exec_approval_request\",\"call_id\":\"cmd\",\"request_id\":101}");
        string grant=Event("event_msg","{\"type\":\"server_request_resolved\",\"request_id\":101}");
        File.AppendAllText(f,ask+approve,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="approval","Most recent pending request");
        Check(p.Jobs[0].WaitId=="cmd","Stable notification identity");
        File.AppendAllText(f,grant,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="waiting"&&p.Jobs[0].WaitKind=="input","Approval leaves earlier input pending");
        Check(p.Jobs[0].WaitId=="req-1","Reveal the remaining request");
        File.AppendAllText(f,grant+answer,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="running","Duplicate response and last pending reply");
        File.AppendAllText(f,ask+approve+answer,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="approval","Resolving older input leaves newer approval");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"exec_approval_request\",\"call_id\":\"cmd\"}")+grant,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="running","Repeated request retains numeric alias");
        File.AppendAllText(f,approve+ask+Event("event_msg","{\"type\":\"request_user_input\",\"call_id\":\"req-1\",\"request_id\":102}")+
            Event("event_msg","{\"type\":\"request_user_input_response\",\"request_id\":102}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].WaitKind=="approval","Input alias resolves one request without removing approval");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"exec_command_begin\",\"call_id\":\"cmd\"}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="executing"&&p.Jobs[0].WaitKind=="","Command begins after final approval");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"exec_approval_request\",\"call_id\":\"cmd\"}")+
            Event("event_msg","{\"type\":\"exec_approval_request\",\"request_id\":101}")+approve+grant,Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="running","Paired IDs join two earlier observations");
        File.AppendAllText(f,Event("event_msg","{\"type\":\"request_approval\"}"),Utf);
        p=Pulse.Read();a.Read(p);Check(p.Jobs[0].State=="running","Missing IDs cannot create an unresolvable wait");
        Sql(catalog,"UPDATE threads SET updated_at="+clock+"-800 WHERE id='d'");
        Check(a.Read(Pulse.Read()).Count==0,"Inactive is not ended");
        Sql(catalog,"UPDATE threads SET updated_at="+clock+" WHERE id='d'");
        Sql(history,@"UPDATE thread_turns SET status=CASE thread_id WHEN 'r' THEN 'completed' WHEN 'c' THEN 'interrupted' ELSE 'failed' END,
                     completed_at=@now WHERE status='inProgress';
                     INSERT INTO thread_turns VALUES ('r','brief',4,@now,@now,'completed',0,0);".Replace("@now",clock));
        var ended=a.Read(Pulse.Read());
        Check(ended.Count==4,"Same-second completions");
        Check(ended.Exists(x=>x.Turn=="now"&&x.State=="completed"&&x.Title=="R"&&x.End>0),"Completed");
        Check(ended.Exists(x=>x.Turn=="child"&&x.State=="stopped"&&x.Root=="r"&&x.Agent=="C"),"Interrupted");
        Check(ended.Exists(x=>x.Turn=="grand"&&x.State=="failed"&&x.Root=="r"&&x.Depth==2&&x.Title=="R"),"Nested failure");
        Check(a.Read(Pulse.Read()).Count==0,"Deduplication");
        Sql(history,"INSERT INTO thread_turns VALUES ('c','race',5,"+clock+",NULL,'inProgress',0,NULL)");
        p=Pulse.Read();
        Sql(history,"UPDATE thread_turns SET status='completed',completed_at="+clock+" WHERE turn_id='race'");
        Check(a.Read(p).Count==0,"No contradictory turn at snapshot boundary");
        Check(a.Read(Pulse.Read()).Count==1,"Recover completion on next snapshot");
        Console.WriteLine("Activity checks passed: "+checks);
    }
}
'@
    $file=Join-Path $box 'ActivitySpec.cs'
    $exe=Join-Path $box 'ActivitySpec.exe'
    [IO.File]::WriteAllText($file,$code,[Text.UTF8Encoding]::new($false))
    & $compiler /nologo /utf8output /codepage:65001 /optimize+ /platform:x64 /target:exe /out:$exe $file (Join-Path $PSScriptRoot '../src/Activity.cs') (Join-Path $PSScriptRoot '../src/Jobs.cs')
    if ($LASTEXITCODE) {throw 'Failed to build activity test'}
    & $exe
    if ($LASTEXITCODE) {throw 'Failed activity tests'}
    if ($LocalCounts) {
        & $exe counts
        if ($LASTEXITCODE) {throw 'Live activity count check failed'}
    }
} finally {
    foreach($part in @('ActivitySpec.cs','ActivitySpec.exe','sessions/fixture.jsonl','state_5.sqlite','thread_history_1.sqlite','state_5.sqlite-journal','thread_history_1.sqlite-journal')){
        $target=Join-Path $box $part
        if(Test-Path -LiteralPath $target -PathType Leaf){ Remove-Item -LiteralPath $target -Force }
    }
    if(Test-Path -LiteralPath $sessions){[IO.Directory]::Delete($sessions,$false)}
    [IO.Directory]::Delete($box,$false)
}
