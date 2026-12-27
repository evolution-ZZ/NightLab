using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace NightLab {
    // Positive observations only. The desktop does not log every cloud turn.
    internal sealed class GptSignals {
        const int TailBytes = 128 * 1024;
        const int MaxFiles = 6;
        const int Lifetime = 300000;
        const int CatalogLifetime = 3600000;
        const int TimeLength = 24;
        const string Header = " info [electron-message-handler] chatgpt_conversation_refetch_completed ";
        const string BeginHeader = " info [electron-message-handler] chatgpt_conversation_refetch_started ";
        const string AsyncHeader = " info [electron-message-handler] chatgpt_conversation_async_status_updated ";
        const string RecoveryHeader = " info [electron-message-handler] chatgpt_completion_transport_recovery_completed ";
        const string DateFormat = "yyyy-MM-dd'T'HH:mm:ss.fff'Z'";
        const long Epoch = 621355968000000000L;
        static readonly Regex LogName = new Regex(
            @"^codex-desktop-[a-fA-F0-9]{8}(?:-[a-fA-F0-9]{4}){3}-[a-fA-F0-9]{12}-[0-9]+-t[0-9]+-i[0-9]+-[0-9]+-[0-9]+\.log$",
            RegexOptions.CultureInvariant);
        readonly string root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            @"Packages\OpenAI.Codex_2p2nqsd0c76g0\LocalCache\Local\Codex\Logs");
        readonly Dictionary<string, Cursor> cursors = new Dictionary<string, Cursor>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Signal> states = new Dictionary<string, Signal>(StringComparer.Ordinal);
        readonly byte[] scratch = new byte[TailBytes + 1];
        long lastScan, lastSweep;

        sealed class Cursor {
            public long Creation, Position, Length, Write;
        }
        struct Signal {
            public string Id, Outcome;
            public bool Active;
            public long Stamp, First, End, OutcomeAt;
        }
        static long Ms(DateTime utc) { return (utc.Ticks - Epoch) / TimeSpan.TicksPerMillisecond; }

        static void AddDay(DirectoryInfo day, long now, Dictionary<string,FileInfo> found) {
            foreach (var f in day.EnumerateFiles("codex-desktop-*.log")) {
                if (!LogName.IsMatch(f.Name) || (f.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                if (Ms(f.LastWriteTimeUtc) >= now - Lifetime) found[f.FullName] = f;
            }
        }
        // Cached files stay under incremental observation, including sessions spanning midnight.
        void Discover(long now) {
            if (!Directory.Exists(root)) return;
            var folder = new DirectoryInfo(root);
            if ((folder.Attributes & FileAttributes.ReparsePoint) != 0) return;
            var found = new Dictionary<string,FileInfo>(StringComparer.OrdinalIgnoreCase);
            if (now < lastSweep || now - lastSweep >= 900000) {
                lastSweep = now; // Full date-tree sweep at startup and every 15 minutes.
                foreach (var year in folder.EnumerateDirectories("????")) {
                    if (!IsDatePart(year, 4)) continue;
                    foreach (var month in year.EnumerateDirectories("??")) {
                        if (!IsDatePart(month, 2)) continue;
                        foreach (var day in month.EnumerateDirectories("??"))
                            if (IsDatePart(day, 2)) AddDay(day, now, found);
                    }
                }
            } else {
                var utc = DateTime.UtcNow.Date;
                var local = DateTime.Today;
                foreach (var date in new HashSet<DateTime> { utc, utc.AddDays(-1), local, local.AddDays(-1) }) {
                    var dir = folder;
                    foreach (var part in date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture).Split('-')) {
                        dir = new DirectoryInfo(Path.Combine(dir.FullName, part));
                        if (!dir.Exists || !IsDatePart(dir, part.Length)) { dir = null; break; }
                    }
                    if (dir != null) AddDay(dir, now, found);
                }
            }
            foreach (var path in cursors.Keys) {
                if (found.ContainsKey(path)) continue;
                var f = new FileInfo(path);
                if (f.Exists && (f.Attributes & FileAttributes.ReparsePoint) == 0) found[path] = f;
            }
            var candidates = new List<FileInfo>(found.Values);
            candidates.Sort(delegate(FileInfo a, FileInfo b) { return b.LastWriteTimeUtc.CompareTo(a.LastWriteTimeUtc); });
            var kept = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < Math.Min(candidates.Count, MaxFiles); ++i) {
                string path = candidates[i].FullName;
                kept.Add(path);
                if (!cursors.ContainsKey(path)) cursors.Add(path, new Cursor());
            }
            foreach (string path in new List<string>(cursors.Keys))
                if (!kept.Contains(path)) cursors.Remove(path);
        }
        static bool IsDatePart(DirectoryInfo dir, int length) {
            if (dir.Name.Length != length || (dir.Attributes & FileAttributes.ReparsePoint) != 0) return false;
            foreach (char c in dir.Name) if (c < '0' || c > '9') return false;
            return true;
        }

        static bool Match(byte[] b, int p, int end, string tag) {
            if (end - p < tag.Length) return false;
            for (int j = 0; j < tag.Length; ++j) if (b[p + j] != tag[j]) return false;
            return true;
        }
        static bool Value(byte[] b, int p, int end, string expected) {
            return end - p == expected.Length && Match(b, p, end, expected);
        }

        // Only decode the time and UUID from exact, complete desktop event records.
        static void ReadEvent(byte[] b, int start, int end, long now, List<Signal> events) {
            if (end - start > 1024) return;
            int prefix=start+TimeLength;
            string header=Match(b,prefix,end,Header)?Header:Match(b,prefix,end,BeginHeader)?BeginHeader:Match(b,prefix,end,AsyncHeader)?AsyncHeader:
                Match(b,prefix,end,RecoveryHeader)?RecoveryHeader:null;
            if(header==null)return;
            DateTime time;
            if (!DateTime.TryParseExact(Encoding.ASCII.GetString(b, start, TimeLength), DateFormat,
                CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time)) return;
            long stamp = Ms(time);
            if (stamp <= now - Lifetime || stamp > now + 2000) return;
            int id = -1, state = -1, asyncState = -1;
            string outcome="ended";
            if (b[end - 1] == 13) --end;
            for (int p = prefix + header.Length; p < end;) {
                int q = Array.IndexOf(b, (byte)32, p, end - p);
                if (q < 0) q = end;
                if (Match(b, p, q, "conversationId=")) {
                    if (id != -1 || q - p != 15 + 36) return;
                    id = p + 15;
                } else if (Match(b, p, q, "asyncStatus=")) {
                    int v=p+12;
                    if(q==v+1){
                        int code=b[v]-48;
                        if(code==1||code==3||code==5||code==6||code==7)asyncState=1;
                        else if(code==2||code==4)asyncState=0;
                    }
                } else if ((header==Header && Match(b, p, q, "statusAfter=")) ||
                           (header==BeginHeader && Match(b,p,q,"statusBefore="))) {
                    if (state != -1) return;
                    int v = p + (header==BeginHeader?13:12);
                    if (Value(b, v, q, "streaming") || Value(b, v, q, "active-tpp-turn") || Value(b,v,q,"active-async-turn")) state = 1;
                    else if (Value(b, v, q, "idle") || Value(b, v, q, "error") ||
                             Value(b, v, q, "completed") || Value(b, v, q, "failed") ||
                             Value(b, v, q, "stopped") || Value(b, v, q, "cancelled") ||
                             Value(b, v, q, "canceled") || Value(b, v, q, "interrupted") ||
                             Value(b, v, q, "finished") || Value(b, v, q, "ended")) {
                        state = 0;
                        if(Value(b,v,q,"error")||Value(b,v,q,"failed")) outcome="failed";
                        else if(Value(b,v,q,"completed")||Value(b,v,q,"finished")) outcome="completed";
                        else if(!Value(b,v,q,"idle")&&!Value(b,v,q,"ended")) outcome="stopped";
                    }
                    else return;
                }
                p = q + 1;
            }
            if(state<0)state=asyncState;
            if(header==BeginHeader&&state!=1)return;
            Guid key;
            if (id < 0 || state < 0 || !Guid.TryParseExact(Encoding.ASCII.GetString(b, id, 36), "D", out key)
                || key == Guid.Empty) return;
            events.Add(new Signal { Id = key.ToString("D"), Stamp = stamp, Active = state == 1,
                                    Outcome=outcome, OutcomeAt=stamp });
        }

        void Tail(string path, Cursor c, long now, List<Signal> events) {
            var f = new FileInfo(path);
            if (!f.Exists || (f.Attributes & FileAttributes.ReparsePoint) != 0) return;
            long length = f.Length, created = f.CreationTimeUtc.Ticks, written = f.LastWriteTimeUtc.Ticks;
            if (created == c.Creation && c.Length == length && c.Write == written) return;
            long pos = created != c.Creation || length <= c.Length ? 0 : c.Position;
            bool clipped = length - pos > TailBytes;
            if (clipped) pos = length - TailBytes - 1;
            int used = 0;
            try {
                using (var file = new FileStream(path, FileMode.Open, FileAccess.Read,
                    FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan)) {
                    file.Position = pos;
                    int need = (int)(length - pos);
                    while (used < need) {
                        int count = file.Read(scratch, used, need - used);
                        if (count == 0) return;
                        used += count;
                    }
                }
                int start = 0;
                while (start < used) {
                    int nl = Array.IndexOf(scratch, (byte)10, start, used - start);
                    if (nl < 0) break;
                    if (!clipped || start > 0) ReadEvent(scratch, start, nl, now, events);
                    start = nl + 1;
                }
                c.Creation = created;
                c.Position = pos + start; // A partial last line is retried after the next append.
                c.Length = length;
                c.Write = written;
            } finally { Array.Clear(scratch, 0, used); }
        }

        // At equal timestamps prefer explicit outcomes, even across files or polls.
        static int Priority(Signal signal) {
            if (signal.Active) return 0;
            if (signal.OutcomeAt < signal.Stamp || signal.Outcome=="ended") return 1;
            return signal.Outcome=="failed" ? 4 : signal.Outcome=="stopped" ? 3 : 2;
        }
        void Merge(long now, List<Signal> events) {
            events.Sort(delegate(Signal a, Signal b) {
                int diff = a.Stamp.CompareTo(b.Stamp);
                return diff == 0 ? Priority(a).CompareTo(Priority(b)) : diff;
            });
            foreach (Signal item in events) {
                Signal old;
                bool known = states.TryGetValue(item.Id, out old);
                if (known && (old.Stamp > item.Stamp || (old.Stamp == item.Stamp && Priority(old)>=Priority(item)))) continue;
                Signal next = item;
                next.First = known && old.Active && item.Stamp - old.Stamp < Lifetime ? old.First : item.Stamp;
                next.End = item.Active ? old.End : item.Stamp;
                // Idle advances the stale-data cutoff, but is not a new outcome.
                if (known && !old.Active && !item.Active && item.Outcome=="ended" && old.Outcome!="ended") {
                    next.Outcome=old.Outcome;
                    next.OutcomeAt=old.OutcomeAt;
                }
                states[item.Id] = next; // Keep end markers until stale to reject out-of-order older files.
            }
            foreach (string id in new List<string>(states.Keys)) {
                long stamp = states[id].Stamp;
                if (stamp <= now - (states[id].Active ? Lifetime : CatalogLifetime) || stamp > now + 2000) states.Remove(id);
            }
        }

        internal long EndedAt(string key) {
            if (String.IsNullOrEmpty(key)) return 0;
            lock (cursors) {
                Signal current;
                if (!states.TryGetValue(key.ToLowerInvariant(), out current)) return 0;
                long now = Ms(DateTime.UtcNow);
                return current.End > now - CatalogLifetime && current.End <= now + 2000 ? current.End / 1000 : 0;
            }
        }

        internal void CopyEnds(Pulse destination) {
            lock(cursors) {
                foreach(var pair in states)if(!pair.Value.Active) {
                    string k="gpt/"+pair.Key;
                    destination.Ends[k]=new Job { Key=k, Root=k, Gpt=true, End=pair.Value.OutcomeAt/1000, State=pair.Value.Outcome };
                }
            }
        }

        public Dictionary<string, long> Poll() {
            lock (cursors) {
                long now = Ms(DateTime.UtcNow);
                var events = new List<Signal>();
                if (now < lastScan || now - lastScan >= 6000) {
                    lastScan = now;
                    try { Discover(now); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                }
                foreach (var file in cursors) {
                    try { Tail(file.Key, file.Value, now, events); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                    catch (System.Security.SecurityException) { }
                }
                Merge(now, events);
                var result = new Dictionary<string, long>(StringComparer.Ordinal);
                foreach (var pair in states) if (pair.Value.Active) result.Add(pair.Key, pair.Value.First / 1000);
                return result;
            }
        }
    }
}
