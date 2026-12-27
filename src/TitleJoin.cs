using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Runtime.InteropServices;
namespace NightLab {
    internal sealed class SidebarMatch {
        public readonly List<Job> GPT=new List<Job>();
        public int Codex,Ambiguous,Unknown;
    }
    public sealed partial class Pulse {
        [DllImport(dll,CallingConvention=CallingConvention.Cdecl,CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int sqlite3_bind_text16(IntPtr st,int index,string value,int bytes,IntPtr destructor);
        internal static SidebarMatch MatchTitles(string path,IList<string> titles,long now) {
            var result=new SidebarMatch();
            if(titles==null||titles.Count==0)return result;
            var args=new List<string>();
            foreach(string s in titles){
                if(String.IsNullOrWhiteSpace(s)||s.Length>512||args.Contains(s.Trim()))continue;
                args.Add(s.Trim());
                if(args.Count>=96)break;
            }
            if(args.Count==0)return result;
            var query=new StringBuilder("WITH wanted(i,title) AS (VALUES ");
            for(int i=0;i<args.Count;i++)query.Append(i==0?"(":",(").Append(i).Append(",?)");
            query.Append(@") SELECT w.i,lower(c.thread_id),c.source_kind,c.conversation_origin
                FROM wanted w JOIN local_thread_catalog c ON trim(c.display_title)=w.title
                WHERE c.missing_candidate=0 ORDER BY c.source_updated_at DESC");
            var groups=new Dictionary<string,bool>[args.Count];
            for(int i=0;i<groups.Length;i++)groups[i]=new Dictionary<string,bool>();
            IntPtr db=IntPtr.Zero,st=IntPtr.Zero;
            try{
                string file=new Uri(Path.GetFullPath(path)).AbsoluteUri+"?mode=ro";
                if(sqlite3_open_v2(Utf8(file),out db,1|0x40|0x40000,IntPtr.Zero)!=0)throw new IOException();
                sqlite3_finalize(Query(db,"PRAGMA query_only=ON",101));
                if(sqlite3_db_readonly(db,Utf8("main"))!=1)throw new IOException();
                if(sqlite3_prepare16_v2(db,query.ToString(),-1,out st,IntPtr.Zero)!=0)throw new IOException();
                for(int i=0;i<args.Count;i++)
                    if(sqlite3_bind_text16(st,i+1,args[i],args[i].Length*2,new IntPtr(-1))!=0)throw new IOException();
                int rc;
                while((rc=sqlite3_step(st))==100){
                    int n=(int)sqlite3_column_int64(st,0);
                    string id=S(st,1);
                    if(id.Length==0)continue;
                    groups[n][S(st,2)=="chatgpt"?"gpt/"+id:"local/"+id]=S(st,3)=="tpp";
                }
                if(rc!=101)throw new IOException();
            }finally{
                if(st!=IntPtr.Zero)sqlite3_finalize(st);
                if(db!=IntPtr.Zero)sqlite3_close(db);
            }
            for(int i=0;i<groups.Length;i++){
                if(groups[i].Count==0){result.Unknown++;continue;}
                if(groups[i].Count!=1){result.Ambiguous++;continue;}
                foreach(var pair in groups[i]){
                    if(!pair.Key.StartsWith("gpt/",StringComparison.Ordinal)){result.Codex++;continue;}
                    result.GPT.Add(new Job{Key=pair.Key,Root=pair.Key,Title=args[i],Agent="",Gpt=true,Work=pair.Value,Start=now});
                }
            }
            return result;
        }
    }
}
