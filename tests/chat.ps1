# Offline Windows/.NET Framework 4.8 test. All fixture I/O is under a new work subfolder.
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc -PathType Leaf)) { throw 'Framework csc.exe not found' }
$tag = 'chat-spec-' + [Guid]::NewGuid().ToString('N')
$box = (New-Item -Path (Join-Path $PSScriptRoot $tag) -ItemType Directory).FullName
$utc = [DateTime]::UtcNow
$folders = @('sqlite', 'logs', ('logs\{0:yyyy}' -f $utc), ('logs\{0:yyyy}\{0:MM}' -f $utc), ('logs\{0:yyyy}\{0:MM}\{0:dd}' -f $utc))
$logRel = Join-Path $folders[-1] 'codex-desktop-bafe0000-0000-4033-8144-000000000123-1-t1-i1-1-1.log'
$dbs = @('sqlite\codex.db','state_5.sqlite','thread_history_1.sqlite')
$files = @('Spec.cs','Spec.exe',$logRel)
foreach ($db in $dbs) { $files += @($db, ($db+'-journal'), ($db+'-wal'), ($db+'-shm')) }
try {
    foreach ($folder in $folders) {
        [void](New-Item -ItemType Directory -Path (Join-Path $box $folder))
    }
    $spec = @'
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using NightLab;

static class ChatSpec {
    static string home, log;
    static long now;
    static int checks;
    static readonly Encoding Utf = new UTF8Encoding(false);
    const BindingFlags Fields = BindingFlags.NonPublic | BindingFlags.Instance;
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)]
    static extern int sqlite3_open_v2(byte[] path, out IntPtr db, int flags, IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)]
    static extern int sqlite3_exec(IntPtr db,byte[] sql,IntPtr cb,IntPtr data,IntPtr msg);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)]
    static extern int sqlite3_close(IntPtr db);

    static void Check(bool ok, string name) {
        if (!ok) throw new Exception(name);
        checks++;
    }
    static void Db(string file, string sql) {
        IntPtr db = IntPtr.Zero;
        try {
            int code = sqlite3_open_v2(Utf.GetBytes(Path.Combine(home,file)+"\0"),out db,6,IntPtr.Zero);
            if (code != 0) throw new Exception("fixture open: "+code);
            code = sqlite3_exec(db,Utf.GetBytes("BEGIN;"+sql+";COMMIT;\0"),IntPtr.Zero,IntPtr.Zero,IntPtr.Zero);
            if (code != 0) throw new Exception("fixture SQL: "+code);
        } finally { if (db!=IntPtr.Zero) sqlite3_close(db); }
    }
    static string Id(int n) { return "abcd0000-0000-4000-8000-"+n.ToString("D12"); }
    static string Cat(int n, string title, string status, int age, string type, int missing, bool work, bool alt) {
        string id = alt ? Id(n).ToUpperInvariant() : Id(n);
        return "INSERT INTO local_thread_catalog VALUES ('"+(alt?"duplicate":"main")+"','"+id+"','"+
            title+"','"+type+"',"+missing+","+(work?"'tpp'":"NULL")+","+status+","+(now-age)+");";
    }
    static void Seed() {
        Db("sqlite\\codex.db",
           @"CREATE TABLE local_thread_catalog(host_id TEXT,thread_id TEXT,display_title TEXT,
             source_kind TEXT,missing_candidate INT,conversation_origin TEXT,chatgpt_async_status INT,
             source_updated_at REAL,PRIMARY KEY(host_id,thread_id));"+
           Cat(1,"  \u661f\u56fe\tA  ","NULL",7200,"chatgpt",0,false,true)+
           Cat(1,"Older duplicate","NULL",8000,"chatgpt",0,false,false)+
           Cat(2,"Work","NULL",30,"chatgpt",0,true,false)+
           Cat(3,"Catalog 3","3",150,"chatgpt",0,false,false)+
           Cat(4,"Unread","4",3,"chatgpt",0,false,false)+
           Cat(5,"Too old","3",7200,"chatgpt",0,false,false)+
           Cat(6,"Missing","3",25,"chatgpt",1,false,false)+
           Cat(7,"Foreign","3",25,"vscode",0,false,false)+
           Cat(8,"Expired log","NULL",25,"chatgpt",0,false,false)+
           Cat(9,"Unknown","NULL",25,"chatgpt",0,false,false)+
           Cat(10,"Finished","2",2,"chatgpt",0,false,false)+
           Cat(11,"Catalog 5","5",60,"chatgpt",0,true,false)+
           Cat(12,"Catalog 6","6",60,"chatgpt",0,false,false)+
           Cat(13,"Future","3",-7200,"chatgpt",0,false,false)+
           Cat(14,"Previous unread","4",360,"chatgpt",0,false,false));
        Db("state_5.sqlite",@"
           CREATE TABLE threads(id TEXT PRIMARY KEY,name TEXT,title TEXT,agent_nickname TEXT,
               updated_at INTEGER,archived INTEGER,thread_source TEXT);
           CREATE TABLE thread_spawn_edges(parent_thread_id TEXT,child_thread_id TEXT PRIMARY KEY);
           INSERT INTO threads VALUES
           ('root','Root','Fallback',NULL,@t,0,'user'),
           ('hand',NULL,'Transferred',NULL,@t,0,'chatgpt_handoff'),
           ('child',NULL,'','Agent A',@t,0,'subagent'),
           ('grand',NULL,'','Agent B',@t,0,'subagent'),
           ('hidden','Hidden','',NULL,@t,1,'user'),
           ('stale','Stale','',NULL,@t-1200,0,'user'),
           ('done','Done','',NULL,@t,0,'user');
           INSERT INTO thread_spawn_edges VALUES('root','child'),('child','grand')".Replace("@t",now.ToString()));
        Db("thread_history_1.sqlite",@"
           CREATE TABLE thread_turns(thread_id TEXT,rollout_ordinal INTEGER,status TEXT,
              started_at INTEGER,completed_at INTEGER,PRIMARY KEY(thread_id,rollout_ordinal));
           INSERT INTO thread_turns VALUES
           ('root',1,'inProgress',@t-60,NULL), ('hand',1,'inProgress',@t-30,NULL),
           ('child',1,'inProgress',@t-31,NULL), ('grand',1,'inProgress',@t-21,NULL),
           ('hidden',1,'inProgress',@t-10,NULL), ('stale',1,'inProgress',@t-1200,NULL),
           ('done',1,'inProgress',@t-65,NULL), ('done',2,'completed',@t-45,@t-15)".Replace("@t",now.ToString()));
    }
    static string Event(int n, string state, int age) {
        string stamp=DateTimeOffset.FromUnixTimeSeconds(now-age).UtcDateTime.ToString(
            "yyyy-MM-dd'T'HH:mm:ss.fff'Z'",CultureInfo.InvariantCulture);
        return stamp+" info [electron-message-handler] chatgpt_conversation_refetch_completed "+
            "asyncStatus=null conversationId="+Id(n).ToUpperInvariant()+" statusAfter="+state+" statusBefore=idle\r\n";
    }
    static Job Find(Pulse p, int n) {
        return p.Jobs.Find(delegate(Job j){return j.Key=="gpt/"+Id(n);});
    }
    static Pulse Snapshot(Conversations c, int gpt) {
        Pulse p=c.Snapshot();
        Check(p!=null && p.CodexOk && p.CatalogOk,"read-only snapshots");
        Check(p.Main==2 && p.Subs==2 && p.Last==now-15,"latest turn, archive, cutoff, finish");
        Check(p.Gpt==gpt && p.Jobs.Count==gpt+2 && p.Total==gpt+4,"main vs agent counts; GPT expected "+
              gpt+", got "+p.Gpt);
        var seen = new HashSet<string>();
        foreach(var j in p.Jobs) Check(!j.Sub && j.Key==j.Root && seen.Add(j.Key),"unique main seats");
        return p;
    }
    static void CheckEndMarkers(Conversations c, GptSignals signals) {
        File.AppendAllText(log,Event(61,"failed",55)+Event(61,"idle",50)+
            Event(62,"idle",53)+Event(62,"error",53)+
            Event(63,"failed",52)+Event(63,"streaming",52)+Event(63,"idle",52)+
            Event(64,"ended",50)+Event(64,"completed",54)+Event(65,"cancelled",52),Utf);
        var p=c.Snapshot(false);
        Check(p.Ends["gpt/"+Id(61)].State=="failed" && p.Ends["gpt/"+Id(61)].End==now-55,
              "idle cannot erase a failure or change its time");
        Check(p.Ends["gpt/"+Id(62)].State=="failed" && p.Ends["gpt/"+Id(63)].State=="failed" &&
              Find(p,63)==null,"same-millisecond terminal precedence in either order");
        Check(p.Ends["gpt/"+Id(64)].State=="completed" && p.Ends["gpt/"+Id(64)].End==now-54,
              "out-of-order generic end after completion");
        File.AppendAllText(log,Event(61,"streaming",52)+Event(65,"idle",49)+Event(66,"idle",46),Utf);
        p=c.Snapshot(false);
        Check(Find(p,61)==null && signals.EndedAt(Id(61))==now-50 && p.Ends["gpt/"+Id(61)].State=="failed",
              "latest idle still blocks late activity");
        Check(p.Ends["gpt/"+Id(65)].State=="stopped","explicit stop survives a later idle poll");
        File.AppendAllText(log,Event(61,"streaming",42)+Event(66,"failed",46),Utf);
        p=c.Snapshot(false);
        Check(Find(p,61).Start==now-42 && !p.Ends.ContainsKey("gpt/"+Id(61)),"new activity resets the old outcome");
        Check(p.Ends["gpt/"+Id(66)].State=="failed","stronger equal-time evidence in a later poll");
        File.AppendAllText(log,Event(61,"idle",36),Utf);
        Check(c.Snapshot(false).Ends["gpt/"+Id(61)].State=="ended","failure does not leak into next turn");
    }
    static void CheckHostOrder(Conversations c) {
        Db("sqlite\\codex.db",Cat(71,"Stale","3",100,"chatgpt",0,false,false)+
            Cat(71,"Finished","4",20,"chatgpt",0,false,true)+
            Cat(72,"Old end","2",100,"chatgpt",0,false,true)+
            Cat(72,"Restarted","1",20,"chatgpt",0,true,false)+
            Cat(73,"Tied active","5",50,"chatgpt",0,false,false)+
            Cat(73,"Tied end","2",50,"chatgpt",0,false,true)+
            Cat(74,"Old end","4",40,"chatgpt",0,false,false)+
            Cat(74,"Later fraction","3",40,"chatgpt",0,false,true)+
            Cat(75,"Active","7",50,"chatgpt",0,false,false)+
            Cat(75,"Hidden","2",20,"chatgpt",1,false,true)+
            Cat(76,"Active","6",50,"chatgpt",0,false,false)+
            Cat(76,"Other","4",20,"vscode",0,false,true)+
            "UPDATE local_thread_catalog SET source_updated_at=source_updated_at+0.25 WHERE display_title='Later fraction';");
        var p=c.Snapshot(false);
        Check(p.CatalogOk && Find(p,71)==null,"newer end vetoes stale activity from another host without a log");
        Check(Find(p,72).Work && Find(p,72).Title=="Restarted","newer active row wins across hosts");
        Check(Find(p,73)==null,"equal-time catalog end takes precedence");
        Check(Find(p,74).Title=="Later fraction","compare unrounded catalog timestamps");
        Check(Find(p,75)!=null && Find(p,76)!=null,"hidden and unrelated rows cannot close a seat");
        File.AppendAllText(log,Event(71,"streaming",10)+Event(73,"streaming",65),Utf);
        p=c.Snapshot(false);
        Check(Find(p,71).Start==now-10 && Find(p,73)==null,"new log can reopen, old log cannot override end");
        // The view raises integer overflow if a noncandidate title is evaluated.
        Db("sqlite\\codex.db",Cat(77,"Recent idle","2",5,"chatgpt",0,false,false)+
            Cat(78,"Expired active","3",7200,"chatgpt",0,false,false)+@"
            ALTER TABLE local_thread_catalog RENAME TO fixture_rows;
            CREATE VIEW local_thread_catalog AS SELECT host_id,thread_id,
                CASE WHEN display_title IN ('Recent idle','Expired active')
                     THEN abs(-9223372036854775808+missing_candidate) ELSE display_title END AS display_title,
                source_kind,missing_candidate,conversation_origin,chatgpt_async_status,source_updated_at FROM fixture_rows;");
        p=c.Snapshot(false);
        Check(p.CatalogOk && Find(p,72)!=null && Find(p,77)==null && Find(p,78)==null,
              "skip titles outside active and observed IDs");
    }
    static void Run(string relativeLog) {
        CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
        home=AppDomain.CurrentDomain.BaseDirectory;
        log=Path.GetFullPath(Path.Combine(home,relativeLog));
        Check(log.StartsWith(home,StringComparison.OrdinalIgnoreCase) && !File.Exists(log),"isolated log");
        // This environment change only affects this short-lived test process.
        Environment.SetEnvironmentVariable("CODEX_HOME",home);
        Check(Pulse.Home==home,"isolated databases");
        var c=new Conversations();
        GptSignals signals=(GptSignals)typeof(Conversations).GetField("signals",Fields).GetValue(c);
        FieldInfo root=typeof(GptSignals).GetField("root",Fields);
        string logs=Path.Combine(home,"logs");
        root.SetValue(signals,logs);
        Check((string)root.GetValue(signals)==logs,"isolated log reader");
        now=DateTimeOffset.UtcNow.ToUnixTimeSeconds()-3;
        Seed();
        string split=Event(2,"active-tpp-turn",55);
        File.WriteAllText(log,new string('x',140000)+"\n"+Event(8,"streaming",600)+
            Event(9,"streaming",30).Replace("electron-message-handler","other")+
            Event(9,"unknown",30)+Event(9,"streaming",-100)+Event(9,"streaming",30).Replace("conversationId=", "otherId=")+
            Event(99,"streaming",30).Replace(Id(99).ToUpperInvariant(),Guid.Empty.ToString("D"))+split.Substring(0,70),Utf);
        var p=Snapshot(c,3);
        Check(Find(p,3)!=null && Find(p,11).Work && Find(p,12)!=null,"catalog activity 3/5/6");
        Check(Find(p,2)==null && Find(p,8)==null && Find(p,9)==null,"partial, expired, malformed");
        Check(p.Agents[0].Depth==1 && p.Agents[1].Depth==2 && p.Agents[1].Root=="root" &&
              p.Agents[1].Title=="Root" && p.Agents[1].Agent=="Agent B","recursive agent isolation");
        Check(p.Jobs.Exists(delegate(Job j){return j.Handoff && !j.Gpt && j.Title=="Transferred";}),"Codex handoff");
        File.AppendAllText(log,split.Substring(70)+Event(1,"streaming",70)+Event(1,"streaming",65)+
            Event(3,"streaming",60)+Event(4,"streaming",60)+Event(6,"streaming",60)+Event(7,"streaming",60)+
            Event(10,"streaming",60)+Event(14,"streaming",60),Utf);
        p=Snapshot(c,6);
        Check(Find(p,1).Title=="\u661f\u56fe A" && !Find(p,1).Work && Find(p,1).Start==now-70,"title and earliest signal");
        Check(Find(p,2).Work && Find(p,2).Title=="Work","Work title from completed log line");
        foreach(int n in new int[]{4,5,6,7,8,9,10,13,99}) Check(Find(p,n)==null,"excluded "+n);
        Check(Find(p,14)!=null,"new event after old unread marker");
        Check(Find(Snapshot(c,6),1).Start==now-70,"incremental poll and stable time");
        File.AppendAllText(log,Event(1,"idle",25)+Event(2,"error",25)+Event(3,"completed",20)+
            Event(1,"streaming",50)+Event(14,"cancelled",5),Utf);
        p=Snapshot(c,2);
        Check(Find(p,1)==null && Find(p,2)==null && Find(p,3)==null,"idle, error, old catalog veto");
        Check(signals.EndedAt(Id(3))==now-20 && signals.EndedAt(Id(7))==0,"terminal timestamps");
        File.AppendAllText(log,Event(1,"streaming",10),Utf);
        p=Snapshot(c,3);
        Check(Find(p,1).Start==now-10 && signals.EndedAt(Id(1))==now-25,"restart after end");
        File.WriteAllText(log,Event(1,"ended",1),Utf);
        Check(Find(Snapshot(c,2),1)==null,"truncated file");
        string tag="chatgpt_conversation_refetch_completed";
        string asyncTag="chatgpt_conversation_async_status_updated";
        File.AppendAllText(log,Event(1,"active-async-turn",0)+Event(2,"idle",0)
            .Replace(tag,"chatgpt_conversation_refetch_started").Replace("statusBefore=idle","statusBefore=active-tpp-turn")
            +Event(99,"streaming",0)+Event(9,"unknown",0).Replace(tag,asyncTag).Replace("asyncStatus=null","asyncStatus=3"),Utf);
        p=Snapshot(c,6);
        Check(Find(p,1)!=null&&Find(p,2)!=null&&Find(p,9)!=null,"async, active before refresh, async transition");
        Check(Find(p,99)!=null&&Find(p,99).Title.Contains("GPT"),"stream precedes title");
        long seen=Find(p,99).Start;
        Db("sqlite\\codex.db",Cat(99,"Synced title","3",1,"chatgpt",0,false,false));
        p=c.Snapshot(false);
        Check(p.Main==2&&p.Subs==2&&p.Gpt==6&&Find(p,99).Title=="Synced title"&&Find(p,99).Start==seen,"update same seat + keep Codex");
        File.AppendAllText(log,Event(9,"unknown",-1).Replace(tag,asyncTag).Replace("asyncStatus=null","asyncStatus=4")
            +Event(1,"idle",-1)+Event(2,"idle",-1)+Event(99,"idle",-1),Utf);
        p=Snapshot(c,2);
        Check(Find(p,99)==null&&Find(p,9)==null,"end events retire seats");
        string catalog=Path.Combine(home,"sqlite","codex.db");
        Db("sqlite\\codex.db",Cat(51,"Side Job","NULL",9000,"chatgpt",0,false,false)+
            Cat(52,"Same","NULL",3,"chatgpt",0,false,false)+Cat(53,"Same","NULL",4,"vscode",0,false,false)+
            Cat(54,"O''Brien","NULL",3,"chatgpt",0,true,false)+Cat(55,"Archived","NULL",12,"chatgpt",1,true,false));
        // Start the virtual sidebar clock after the real catalog observation.
        // On slower disks the fixture writes can straddle several wall-clock seconds.
        now=Math.Max(now,Find(p,11).Start);
        var matched=Pulse.MatchTitles(catalog,new[]{"  Side Job","Side Job","Foreign","Same","Unknown title","O'Brien","Archived"},now);
        Check(matched.GPT.Count==2 && matched.Codex==1 && matched.Ambiguous==1 && matched.Unknown==2,"sidebar identity, quotes, duplicate, unknown and missing");
        var tracker=new SeatTracker();
        var foreground=tracker.Update(matched,now,s=>true);
        var joined=LiveSeats.Combine(p,foreground);
        Check(joined.Gpt==4&&joined.Main==2&&joined.Subs==2&&joined.SidebarCount==2,"live overlay without altering source");
        Check(Find(joined,51).Title=="Side Job"&&Find(joined,51).FromSidebar,"spinner before async status");
        var both=Pulse.MatchTitles(catalog,new[]{"Catalog 5","Side Job"},now+1);
        var joined2=LiveSeats.Combine(p,tracker.Update(both,now+1,s=>true));
        Check(joined2.Gpt==4 && Find(joined2,51).Start==now && Find(joined2,11).FromSidebar,"deduplicate and preserve observed start");
        var cleared=new SidebarMatch();
        var joined3=LiveSeats.Combine(p,tracker.Update(cleared,now+2,s=>true));
        Check(joined3.Gpt==3&&Find(joined3,54)==null&&Find(joined3,51)!=null,"two clear reads");
        var joined4=LiveSeats.Combine(p,tracker.Update(cleared,now+3,s=>true));
        Check(joined4.Gpt==1&&Find(joined4,11)==null&&Find(joined4,51)==null,"end suppresses stale catalog");
        var resumed=LiveSeats.Combine(p,tracker.Update(both,now+4,s=>true));
        Check(resumed.Gpt==3&&Find(resumed,51).Start==now+4,"restart after stop");
        tracker.Update(cleared,now+5,s=>false);
        var hidden=LiveSeats.Combine(p,tracker.Update(cleared,now+6,s=>false));
        Check(hidden.Gpt==2&&Find(hidden,11)!=null,"scrolled out keeps independent evidence");
        Check(Object.ReferenceEquals(LiveSeats.Combine(p,tracker.Update(null,now+7,s=>false)),p),"offline fallback");
        CheckEndMarkers(c,signals);
        CheckHostOrder(c);
        Console.WriteLine("PASS: "+checks+" offline checks, including sidebar merge. Synthetic SQLite and events only.");
    }
    public static int Main(string[] args) {
        try { Run(args[0]); return 0; }
        catch(Exception e) { Console.Error.WriteLine(e.ToString()); return 1; }
    }
}
'@
    $src = Join-Path $box 'Spec.cs'
    $exe = Join-Path $box 'Spec.exe'
    [IO.File]::WriteAllText($src,$spec,[Text.UTF8Encoding]::new($true))
    $parts = @('Chat.cs','Jobs.cs','GptSignals.cs','TitleJoin.cs','SeatMerge.cs') | ForEach-Object { Join-Path $PSScriptRoot '../src' $_ }
    & $csc /nologo /langversion:5 /codepage:65001 /target:exe "/out:$exe" $src @parts
    if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
    & $exe $logRel
    if ($LASTEXITCODE -ne 0) { throw 'Offline tests failed' }
} finally {
    # No recursive cleanup. Unexpected files are never removed.
    if ([IO.Path]::GetFileName($box) -ne $tag -or [IO.Path]::GetDirectoryName($box) -ne $PSScriptRoot) {
        throw 'Refusing cleanup outside the new test directory'
    }
    foreach ($file in $files) {
        $path = Join-Path $box $file
        if ([IO.File]::Exists($path)) { [IO.File]::Delete($path) }
    }
    [array]::Reverse($folders)
    foreach ($folder in $folders) {
        $dir = Join-Path $box $folder
        if ([IO.Directory]::Exists($dir)) { [IO.Directory]::Delete($dir,$false) }
    }
    [IO.Directory]::Delete($box,$false)
}
