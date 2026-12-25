// EXT TV - Developed by EXT Ali
// جدول القنوات: يتحدّث لحاله من أكثر من مصدر، يفحص الروابط، ويصلّح القناة المقطوعة
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace ExtTv
{
    public class Catalog
    {
        // أول شي جدولنا (ومراياه)، وإذا وقف نرجع للمصادر العامة مباشرة
        public static readonly string[] Mirrors = { "https://raw.githubusercontent.com/EXTali/ext-tv/main/ui/", "https://cdn.jsdelivr.net/gh/EXTali/ext-tv@main/ui/" };
        static readonly string[][] Upstream = {
            new[] { "https://iptv-org.github.io/iptv/index.m3u", "https://cdn.jsdelivr.net/gh/iptv-org/iptv@gh-pages/index.m3u" },
            new[] { "https://raw.githubusercontent.com/Free-TV/IPTV/master/playlist.m3u8", "https://cdn.jsdelivr.net/gh/Free-TV/IPTV@master/playlist.m3u8" } };
        static readonly Regex Bad = new Regex(@"omxx\.net|ranapkz|freem3u|pishow|ektv\.in|tangotv|smartplaytv|185\.9\.2\.18|37\.122\.|klowdtv|skygo\.mn|iptvperu|ottlive|giatvcdn|telewebion|duckdns|dpdns|alwaysdata\.net|workers\.dev|onrender|rundle\.tv|\.cfd|iptvcat|antik\.sk|onnethn|godstands|team-tv\.co|taksimbilisim|githubusercontent|tvplayer\.online|radyotv|rtmp\.org|4utv|radyotelekom|protv\.ro|youtube\.com|youtu\.be|twitch\.tv", RegexOptions.IgnoreCase);
        readonly string bundled, dir; readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 50 };
        public Dictionary<string, object> Doc; public string Text = ""; Dictionary<string, List<string>> extra = new Dictionary<string, List<string>>(); Dictionary<string, string> feeds = new Dictionary<string, string>(); /* رابط ← أي نسخة من القناة (لغتها) */ DateTime extraAt, missed; readonly SemaphoreSlim one = new SemaphoreSlim(1); readonly SemaphoreSlim loading = new SemaphoreSlim(1);
        Dictionary<string, List<string>> found = new Dictionary<string, List<string>>();   // روابط لگتها الأداة بنفسها وتنحفظ
        public Dictionary<string, int> Health = new Dictionary<string, int>(); readonly object hl = new object(); readonly Dictionary<string, DateTime> sure = new Dictionary<string, DateTime>(); /* متى تأكدنا بعينا إنها شغالة */ readonly SemaphoreSlim fresh = new SemaphoreSlim(1); public readonly HashSet<string> Sites = new HashSet<string>(StringComparer.OrdinalIgnoreCase); public int Done, Total; public bool Checking; public DateTime CheckedAt; public string Source = ""; public Func<bool> Busy = () => false;   // المستخدم جاي يشاهد: افحص على كيفك
        public Catalog(string uiDir, string dataDir)
        {
            bundled = Path.Combine(uiDir, "channels.json"); dir = dataDir; try { found = js.Deserialize<Dictionary<string, List<string>>>(File.ReadAllText(Path.Combine(dir, "found.json"))) ?? found; } catch { } string ours = Path.Combine(dir, "channels.json"); var ts = new[] { bundled, ours }.Select(f => { try { string t = File.ReadAllText(f, Encoding.UTF8); return Valid(t) ? t : null; } catch { return null; } }).ToArray();
            Use(ts[1] ?? ts[0] ?? File.ReadAllText(bundled, Encoding.UTF8));
            try { foreach (System.Collections.ArrayList l in (System.Collections.ArrayList)js.Deserialize<Dictionary<string, object>>(File.ReadAllText(bundled, Encoding.UTF8))["links"]) { Uri x; if (Uri.TryCreate(l[2] as string, UriKind.Absolute, out x)) Sites.Add(x.Host); } } catch { }
            try { var h = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(dir, "health.json"))); CheckedAt = DateTime.Parse((string)h["at"], null, System.Globalization.DateTimeStyles.RoundtripKind); foreach (var k in (Dictionary<string, object>)h["h"]) Health[k.Key] = Convert.ToInt32(k.Value); object st; if (h.TryGetValue("s", out st)) lock (stuck) foreach (var k in (Dictionary<string, object>)st) stuck[k.Key] = (string)k.Value; } catch { }
            // نسخة جديدة من الأداة جابت جدول أحدث من المحفوظ: ندخله مثل التحديث اليومي، حتى القناة اللي تصلحت بيه ما تبقى مخفية بحكم فحص قديم
            if (ts[0] != null && ts[1] != null && string.CompareOrdinal(Date(ts[0]), Date(ts[1])) > 0) { Use(ts[0]); try { File.Delete(ours); } catch { } SaveHealth(); }
        }
        static string Date(string t) { return Regex.Match(t.Substring(0, Math.Min(400, t.Length)), "\"date\":\"([^\"]*)\"").Groups[1].Value; }
        // صف واحد خربان بالجدول المنشور يطيّح كل الأجهزة سوية: نفحص كل صف، وأي خلل = نرفض الجدول كله ويبقى القديم شغال
        bool Valid(string t) { try { var d = js.Deserialize<Dictionary<string, object>>(t); return Convert.ToInt32(d["v"]) == 1 && d["countries"] is Dictionary<string, object> && d["links"] is System.Collections.ArrayList && ((System.Collections.ArrayList)d["channels"]).Cast<Dictionary<string, object>>().Count(c => new[] { "i", "n", "e", "g", "k" }.All(f => ((string)c[f]).Length > 0) && Urls(c).All(u => u[0].Length > 0)) >= 300; } catch { return false; } }
        void Use(string t)
        {
            lock (found)
            {
                var was = new Dictionary<string, List<string>>(); if (Doc != null) foreach (var c in Channels) was[(string)c["i"]] = Urls(c).Select(u => u[0]).ToList();
                Doc = js.Deserialize<Dictionary<string, object>>(t); Text = t; bool any = false, drop = false;
                foreach (var c in Channels)
                {
                    string id = (string)c["i"]; List<string> w, f; var us = Urls(c); if (!found.TryGetValue(id, out f)) f = null;
                    bool renewed = was.TryGetValue(id, out w) && us.Any(u => !w.Contains(u[0])) && !(f != null && c.ContainsKey("d"));   // مقطوعة بالجدول وإحنا لگينا إلها رابط شغال: رابطنا يبقى الأول
                    if (renewed) lock (hl) Health.Remove(id);   // جدول اليوم جاب إلها رابط جديد: ننسى حكم فحص البارحة، حتى ما تبقى مخفية
                    if (f != null)
                    {
                        var l = (System.Collections.ArrayList)c["u"]; int at = renewed ? l.Count : 0;
                        foreach (var u in f) if (us.All(k => k[0] != u)) { l.Insert(at++, new System.Collections.ArrayList { u, null, null, null }); any = true; }
                        if (renewed) { found.Remove(id); drop = true; }   // رابطنا القديم يبقى احتياط لهاي الجلسة بس
                    }
                    int p; if (w != null) lock (hl) if (Health.TryGetValue(id, out p) && p > 0 && p <= w.Count) { int q = Urls(c).FindIndex(u => u[0] == w[p - 1]); if (q >= 0) Health[id] = q + 1; }   // ترتيب الروابط تبدل: نحفظ مكان الشغال الجديد
                }
                if (drop) SaveFound(); if (any) Text = js.Serialize(Doc);
            }
        }
        void SaveFound() { try { File.WriteAllText(Path.Combine(dir, "found.json"), js.Serialize(found)); } catch { } }
        // الروابط الشغالة تصير بالأول، والجديد منها ينحفظ على الجهاز
        void Put(Dictionary<string, object> c, List<string[]> ok, HashSet<string> known)
        {
            lock (found)
            {
                string id = (string)c["i"]; c = Channels.FirstOrDefault(z => (string)z["i"] == id) ?? c; var l = (System.Collections.ArrayList)c["u"];   // الجدول ممكن تبدل وإحنا ندوّر
                List<string> mine; if (!found.TryGetValue(id, out mine)) mine = new List<string>(); ok = ok.Where(o => known.Contains(o[0])).Concat(ok.Where(o => !known.Contains(o[0])).Take(4)).ToList(); foreach (var o in Enumerable.Reverse(ok)) { var e = l.Cast<System.Collections.ArrayList>().FirstOrDefault(z => (string)z[0] == o[0]); if (e != null) l.Remove(e); l.Insert(0, e ?? new System.Collections.ArrayList { o[0], o[1], o[2], null }); }
                while (l.Count > 12) l.Remove(l.Cast<System.Collections.ArrayList>().LastOrDefault(z => mine.Contains((string)z[0])) ?? l[l.Count - 1]); /* روابط الجدول الأصلية آخر شي ينشال */ c.Remove("d"); var fresh = ok.Select(o => o[0]).Where(u => !known.Contains(u)).ToList();
                if (fresh.Count > 0) { List<string> old; if (found.TryGetValue(id, out old)) fresh.AddRange(old.Where(u => !fresh.Contains(u))); found[id] = fresh.Take(4).ToList(); SaveFound(); }
                Text = js.Serialize(Doc);
            }
            lock (hl) { Health[(string)c["i"]] = 1; sure[(string)c["i"]] = DateTime.UtcNow; }
        }
        // القناة اشتغلت عند المستخدم بهذا الرابط
        public void Good(string id, string url) { int n, was; lock (found) { var c = Channels.FirstOrDefault(z => (string)z["i"] == id); n = c == null ? -1 : Urls(c).FindIndex(u => u[0] == url); } if (n < 0) return; lock (hl) { Health.TryGetValue(id, out was); Health[id] = n + 1; sure[id] = DateTime.UtcNow; } if (was != n + 1) SaveHealth(); }
        public IEnumerable<Dictionary<string, object>> Channels { get { return ((System.Collections.ArrayList)Doc["channels"]).Cast<Dictionary<string, object>>(); } }
        public static List<string[]> Urls(Dictionary<string, object> c) { return ((System.Collections.ArrayList)c["u"]).Cast<System.Collections.ArrayList>().Select(u => new[] { u[0] as string, u.Count > 1 ? u[1] as string : null, u.Count > 2 ? u[2] as string : null }).Where(u => Net.Web(u[0]) && !Net.Local(u[0])).ToList(); }

        // يرجع true إذا وصل جدول أحدث
        public async Task<bool> Refresh()
        {
            await fresh.WaitAsync().ConfigureAwait(false);
            try
            {
            string now = Date(Text);
            foreach (var m in Mirrors)
            {
                try { var g = await Net.Get(Net.Strict, m + "channels.json", "EXT-TV", null, 0, 0, 30000, 20 << 20, CancellationToken.None).ConfigureAwait(false); string t = g.Text; if (!Valid(t)) continue; Source = m; if (string.CompareOrdinal(Date(t), now) <= 0) return false;   // شركة نت حاجبة الموقع وترجع صفحة: نجرب المراية الثانية
                    App.Save(Path.Combine(dir, "channels.json"), t); Use(t); SaveHealth(); return true; }
                catch { }
            }
            Source = ""; return false;
            }
            finally { fresh.Release(); }
        }
        static string Plain(string n) { return Regex.Replace(Regex.Replace(n, @"\([^)]*\)|\[[^\]]*\]|[^\p{L}\p{Nd}+()\[\]]", "").ToLowerInvariant(), @"[^\p{L}\p{Nd}+]|hd$", ""); }
        async Task LoadUpstream()
        {
            await loading.WaitAsync().ConfigureAwait(false);
            try
            {
                if ((DateTime.UtcNow - extraAt).TotalHours < 2 && extra.Count > 0 || (DateTime.UtcNow - missed).TotalSeconds < 90) return;   // المصادر ما جاوبت قبل شوي: ما ننطرها لكل قناة وحدها
                var x = new Dictionary<string, List<string>>(); var y = new Dictionary<string, string>();
                await Task.WhenAll(Upstream.Select(async mir =>
                {
                    foreach (var u in mir)
                    {
                        try
                        {
                            var g = await Net.Get(Net.Strict, u, "EXT-TV", null, 0, 0, 20000, 12 << 20, CancellationToken.None).ConfigureAwait(false); string info = null;
                            foreach (var raw in g.Text.Split('\n'))
                            {
                                string s = raw.Trim(); if (s.StartsWith("#EXTINF")) { info = s; continue; } if (s.Length == 0 || s[0] == '#' || info == null) continue;
                                var m = Regex.Match(info, "tvg-id=\"([^\"@]*)@?([^\"]*)"); string id = mir == Upstream[0] ? m.Groups[1].Value : "" /* Free-TV بيها أرقام قنوات غلط، نصدّگ اسمها بس */, key = id.Length > 0 ? id : "n:" + Plain(info.Substring(info.LastIndexOf(',') + 1)); info = null; if (!Net.Web(s) || Net.Local(s) || Bad.IsMatch(s) || Regex.IsMatch(s, @"^https?://[\d.]+(:\d+)?/")) continue;   // عناوين أرقام مجهولة ما ناخذها
                                lock (x) { List<string> z; if (!x.TryGetValue(key, out z)) x[key] = z = new List<string>(); if (!z.Contains(s)) z.Add(s); if (id.Length > 0) y[s] = m.Groups[2].Value; }
                            }
                            return;
                        }
                        catch { }
                    }
                })).ConfigureAwait(false);
                if (x.Count > 0) { extra = x; feeds = y; extraAt = DateTime.UtcNow; } else missed = DateTime.UtcNow;
            }
            finally { loading.Release(); }
        }
        // قناة مقطوعة: دوّر إلها رابط بكل المصادر، جرّب الروابط سوية، واحفظ الشغال. deep = جرّب حتى الروابط القديمة مرة ثانية
        public async Task<List<string[]>> Repair(string id, bool deep)
        {
            Dictionary<string, object> c; lock (found) c = Channels.FirstOrDefault(z => (string)z["i"] == id); if (c == null) return new List<string[]>();
            await LoadUpstream().ConfigureAwait(false); List<string[]> cur; object fo; string kind, name; lock (found) { cur = Urls(c); c.TryGetValue("f", out fo); kind = (string)c["k"]; name = (string)c["e"]; } var known = new HashSet<string>(cur.Select(u => u[0])); var cand = new List<string[]>(); List<string> l;
            // f = نسخ القناة اللي بلغتها. بدونها «حدّث القناة» يقلب الجزيرة العربي إنكليزي ويحفظها
            string fd; var F = fo is System.Collections.ArrayList ? ((System.Collections.ArrayList)fo).Cast<string>().ToList() : null; Func<string, bool> same = u => F == null || feeds.TryGetValue(u, out fd) && F.Contains(fd);
            foreach (var k in new[] { id.Split('#')[0], kind == "ara" || kind == "kur" ? "n:" + Plain(name) : "" }) if (k.Length > (k.StartsWith("n:") ? 6 : 0) /* الاسم القصير ممكن يكون لقناة ثانية، والرقم لا */ && extra.TryGetValue(k, out l)) cand.AddRange(l.Where(u => !known.Contains(u) && same(u)).Select(u => new[] { u, null, null }));
            cand = cand.Take(deep ? Math.Max(6, 16 - cur.Count) : 14).ToList(); if (deep) cand.AddRange(cur); var ok = (await Task.WhenAll(cand.Select(async u => await Alive(u[0], u[1], u[2]).ConfigureAwait(false) ? u : null)).ConfigureAwait(false)).Where(u => u != null).ToList();
            if (ok.Count > 0) Put(c, ok, known); else if (await Still().ConfigureAwait(false)) lock (hl) Health[id] = 0; return ok;   // النت مقطوع = ما نحكم على القناة
        }
        public object UrlsOf(string id) { lock (found) { var c = Channels.FirstOrDefault(z => (string)z["i"] == id); return c == null ? new object[0] : ((System.Collections.ArrayList)c["u"]).ToArray(); } }
        // فحص سريع لقنوات المستخدم أول ما تنفتح الأداة، والمقطوع يتصلّح بمكانه
        public async Task<bool> Quick(string[] ids)
        {
            var want = new HashSet<string>(ids); List<Dictionary<string, object>> list; lock (found) list = Channels.Where(c => want.Contains((string)c["i"])).Take(120).ToList(); if (list.Count == 0) return false; var gate = new SemaphoreSlim(40); var calm = new SemaphoreSlim(6); var dead = new List<string>(); int changed = 0;
            Func<Dictionary<string, object>, Task<bool>> ask = async c => { string id = (string)c["i"]; int h; lock (hl) Health.TryGetValue(id, out h); int r = (await First(c).ConfigureAwait(false)).Key; if (r > 0 && r != h) { lock (hl) Health[id] = r; Interlocked.Increment(ref changed); } return r > 0; };
            await one.WaitAsync().ConfigureAwait(false);   // هذا الفحص والفحص اليومي ما يشتغلون سوية، حتى النت الضعيف ما يختنگ
            try
            {
            await Task.WhenAll(list.Select(async c =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                bool slow = Busy(); if (slow) await calm.WaitAsync().ConfigureAwait(false);
                try { if (!await ask(c).ConfigureAwait(false)) lock (dead) dead.Add((string)c["i"]); }
                catch { }
                finally { if (slow) calm.Release(); gate.Release(); }
            })).ConfigureAwait(false);
            if (dead.Count > list.Count * .65) return false;   // النت مقطوع، مو القنوات
            var few = new SemaphoreSlim(4); var ok = await Task.WhenAll(dead.Select(async id => { await few.WaitAsync().ConfigureAwait(false); try { return await ask(list.First(z => (string)z["i"] == id)).ConfigureAwait(false) ? id : null; } finally { few.Release(); } })).ConfigureAwait(false); dead.RemoveAll(id => ok.Contains(id));   // نسألها مرة ثانية على مهل قبل ما نحكم، وقبل ما يبدي الفحص اليومي
            }
            finally { one.Release(); }
            foreach (var id in dead) { await Repair(id, false).ConfigureAwait(false); changed++; }
            SaveHealth(); return changed > 0;
        }
        void SaveHealth() { try { Dictionary<string, string> s; lock (stuck) s = new Dictionary<string, string>(stuck); lock (hl) File.WriteAllText(Path.Combine(dir, "health.json"), js.Serialize(new { at = CheckedAt.ToString("o"), h = Health, s = s })); } catch { } }
        DateTime onAt; async Task<bool> Still() { if ((DateTime.UtcNow - onAt).TotalSeconds < 20) return true; bool b = await Online().ConfigureAwait(false); if (b) onAt = DateTime.UtcNow; return b; }   // مئة قناة مقطوعة سوية = سؤال واحد عن النت
        public static async Task<bool> Online()
        {
            var t = new[] { "http://www.msftconnecttest.com/connecttest.txt", "https://cdn.jsdelivr.net/gh/iptv-org/iptv@gh-pages/countries/iq.m3u" }.Select(async u => { try { return (await Net.Get(Net.Strict, u, "EXT-TV", null, 0, 0, 5000, 200000, CancellationToken.None).ConfigureAwait(false)).Text.Contains(u[4] == 's' ? "#EXTM3U" : "Microsoft Connect Test"); /* صفحة دخول الواي فاي ترد على كل عنوان */ } catch { return false; } }).ToArray();
            return await await Task.WhenAny(t).ConfigureAwait(false) || (await Task.WhenAll(t).ConfigureAwait(false)).Any(b => b);
        }
        // روابط تفتح وقطعها تنزل، بس مصدرها واقف ويعيد نفس آخر ثواني. نحفظ آخر قطعة بكل واحد، وما ينحسب شغال لحد ما تتغير
        static readonly Dictionary<string, string> stuck = new Dictionary<string, string>();
        public class Look { public Look Also; public string Link, Url, UA, Ref, Mark; public double Gap; public DateTime At = DateTime.UtcNow; }
        public static async Task<bool> Alive(string u, string ua, string re) { return await See(u, ua, re, false).ConfigureAwait(false) != null; }
        public static async Task<bool> Moving(string u, string ua, string re) { lock (stuck) if (!stuck.ContainsKey(u)) return true; return await See(u, ua, re, false).ConfigureAwait(false) != null; }
        public static async Task Freeze(string u, string ua, string re) { if (!Net.Web(u) || Net.Local(u)) return; for (var l = await See(u, ua, re, true).ConfigureAwait(false); l != null; l = l.Also) Stick(l); }   // أقل جودة وأعلى جودة، حتى ما يعبر الرابط بالثانية
        // نظرة ثانية بعد فترة: القائمة اللي ما تحركت أبد مصدرها واقف. أي شك = نعتبرها شغالة
        static async Task<bool> Moves(Look l) { try { var p = Playlist.Parse((await Net.Get(Net.Media, l.Url, l.UA, l.Ref, 0, 0, 8000, 2 << 20, CancellationToken.None).ConfigureAwait(false)).Text, l.Url); if (p.Segs.Count == 0 || p.Mark() != l.Mark) return true; Stick(l); return false; } catch { return true; } }
        public static Task<Look> See(string u, string ua, string re, bool any) { return See(u, u, ua, re, any, 0, true); }   // null = ما تشتغل. any = حتى المسجّل والواقف
        static async Task<Look> See(string link, string u, string ua, string re, bool any, int deep, bool low)
        {
            try
            {
                var g = await Net.Get(Net.Media, u, ua, re, 0, 0, 8000, 2 << 20, CancellationToken.None).ConfigureAwait(false); var p = Playlist.Parse(g.Text, g.Url);
                if (p.Master)
                {
                    // الجودات تموت وحدة وحدة: أقل جودة مقطوعة أو واقفة ما يعني القناة كلها، نشوف أعلى وحدة
                    var vs = Live.Shown(p); if (deep > 1 || vs.Count == 0) return null; string a = vs[vs.Count - 1]["URI"], b = vs[0]["URI"];
                    var x = await See(link, a, ua, re, any, deep + 1, low).ConfigureAwait(false); if (a == b || x != null && !any) return x;
                    var y = await See(link, b, ua, re, any, deep + 1, false).ConfigureAwait(false); if (x == null) return y; x.Also = y; return x;
                }
                if (p.Segs.Count == 0 || p.End && !any) return null; string m = null; var l = new Look { Link = link, Url = g.Url, UA = ua, Ref = re, Mark = p.Mark(), Gap = p.Patience };
                bool back; lock (stuck) { back = !any && stuck.TryGetValue(link, out m); if (back && m.Split('\n').Contains(l.Mark)) return null; }
                var s = await Net.Get(Net.Media, p.Segs[Math.Max(0, p.Segs.Count - 2)].Url, ua, re, 0, 0, 8000, 1500, CancellationToken.None).ConfigureAwait(false); if (s.Data.Length <= 1000 || s.Type.Contains("html")) return null; if (back && low) lock (stuck) stuck.Remove(link); return l;   // القطعة اللي قبل الأخيرة: الأخيرة أحياناً بعدها ما وصلت
            }
            catch { return null; }
        }
        static void Stick(Look l) { lock (stuck) { string m; if (stuck.Count > 3000) stuck.Clear(); var k = stuck.TryGetValue(l.Link, out m) ? m.Split('\n').ToList() : new List<string>(); if (!k.Contains(l.Mark)) k.Add(l.Mark); stuck[l.Link] = string.Join("\n", k.Skip(Math.Max(0, k.Count - 4))); } }
        // يفحص كل القنوات. 1 = شغالة، 0 = مقطوعة. رقم الرابط الشغال = القيمة-1
        public void Begin() { lock (found) Total = Channels.Count(); Done = 0; Checking = true; }   // قبل ما ينزل الجدول، حتى شريط الفحص يطلع من أول ضغطة
        async Task<KeyValuePair<int, Look>> First(Dictionary<string, object> c) { int n = 0; List<string[]> us; lock (found) us = Urls(c); foreach (var u in us) { n++; var l = await See(u[0], u[1], u[2], false).ConfigureAwait(false); if (l != null) return new KeyValuePair<int, Look>(n, l); } return new KeyValuePair<int, Look>(0, null); }   // أول رابط شغال
        int checkOn; public async Task Check(int width, bool all)   // all = المستخدم طلبه بنفسه، نبدي من الصفر
        {
            if (Interlocked.Exchange(ref checkOn, 1) == 1) return; Begin(); var start = DateTime.UtcNow; string part = Path.Combine(dir, "check.json"); bool held = false;
            try
            {
            await one.WaitAsync().ConfigureAwait(false); held = true;
            List<Dictionary<string, object>> list; lock (found) list = Channels.ToList(); var h = new Dictionary<string, int>(); var look = new Dictionary<string, Look>(); var stop = new List<string>(); DateTime since = start; int n = 0;
            // الأداة انسدت قبل ما يخلص الفحص؟ نكمل من وين وگف، ما نعيد كلشي
            if (!all) try { var d = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(part)); var at = DateTime.Parse((string)d["at"], null, System.Globalization.DateTimeStyles.RoundtripKind); if ((start - at).TotalHours < 12) { since = at; var ids = new HashSet<string>(list.Select(c => (string)c["i"])); foreach (var k in (Dictionary<string, object>)d["h"]) if (ids.Contains(k.Key)) h[k.Key] = Convert.ToInt32(k.Value); } } catch { }
            Total = list.Count; Done = h.Count; list.RemoveAll(c => h.ContainsKey((string)c["i"]));
            var gate = new SemaphoreSlim(width); var calm = new SemaphoreSlim(3); var few = new SemaphoreSlim(4);
            Func<SemaphoreSlim, Func<Task>, Task> turn = async (g, f) => { await g.WaitAsync().ConfigureAwait(false); bool slow = Busy(); if (slow) await calm.WaitAsync().ConfigureAwait(false); try { await f().ConfigureAwait(false); } catch { } finally { if (slow) calm.Release(); g.Release(); } };
            Func<Dictionary<string, object>, bool, Task> ask = async (c, again) =>
            {
                string id = (string)c["i"]; var r = await First(c).ConfigureAwait(false); if (again && r.Key == 0) return; lock (look) if (r.Value != null) look[id] = r.Value; else look.Remove(id);
                lock (h) { h[id] = r.Key; if (!again && ++n % 60 == 0) try { File.WriteAllText(part, js.Serialize(new { at = since.ToString("o"), h = h.Where(k => k.Value > 0).ToDictionary(k => k.Key, k => k.Value) })); } catch { } }
            };
            await Task.WhenAll(list.Select(c => turn(gate, async () => { try { await ask(c, false).ConfigureAwait(false); } finally { Interlocked.Increment(ref Done); } }))).ConfigureAwait(false);
            bool net = h.Values.Count(v => v > 0) > Total * .35;   // إذا أغلبها فشل فالمشكلة بالنت مو بالقنوات: لا تخفي شي
            if (net)
            {
                // النت الضعيف يختنگ من 40 سؤال سوية: القناة اللي چانت شغالة وطلعت مقطوعة نسألها مرة ثانية على مهل
                await Task.WhenAll(list.Where(c => { int v; string id = (string)c["i"]; if (!h.TryGetValue(id, out v) || v > 0) return false; lock (hl) return Health.TryGetValue(id, out v) ? v > 0 : !c.ContainsKey("d"); }).ToList().Select(c => turn(few, () => ask(c, true)))).ConfigureAwait(false);
                // نظرة ثانية بعد دقيقة: القائمة اللي ما تحركت مصدرها واقف، نشوف إذا اكو رابط غيره
                await Task.WhenAll(look.ToList().Select(async k =>
                {
                    double w = k.Value.Gap - (DateTime.UtcNow - k.Value.At).TotalSeconds; if (w > 0) await Task.Delay(TimeSpan.FromSeconds(w)).ConfigureAwait(false);
                    await turn(gate, async () => { if (await Moves(k.Value).ConfigureAwait(false)) return; lock (h) h[k.Key] = 0; lock (stop) stop.Add(k.Key); }).ConfigureAwait(false);
                })).ConfigureAwait(false);
                await Task.WhenAll(stop.Select(async id =>
                {
                    Dictionary<string, object> c; List<string[]> us; lock (found) { c = Channels.FirstOrDefault(z => (string)z["i"] == id); us = c == null ? new List<string[]>() : Urls(c); } Look[] ls = null;
                    await turn(gate, async () => { ls = await Task.WhenAll(us.Select(u => See(u[0], u[1], u[2], false))).ConfigureAwait(false); }).ConfigureAwait(false); if (ls == null || ls.All(l => l == null)) return;
                    await Task.Delay(TimeSpan.FromSeconds(ls.Max(l => l == null ? 0 : l.Gap))).ConfigureAwait(false);
                    await turn(gate, async () => { var ok = await Task.WhenAll(ls.Select(async l => l != null && await Moves(l).ConfigureAwait(false))).ConfigureAwait(false); lock (h) h[id] = Array.IndexOf(ok, true) + 1; }).ConfigureAwait(false);
                })).ConfigureAwait(false);
                if (!await Online().ConfigureAwait(false)) net = false;   // النت انقطع بنص الفحص: ما نحكم على ولا قناة
                }
                if (net)
                {
                lock (hl) { foreach (var s in sure) { int v; if (s.Value >= start && h.ContainsKey(s.Key) && Health.TryGetValue(s.Key, out v)) h[s.Key] = v; } Health = h; CheckedAt = DateTime.UtcNow; } SaveHealth();   // اللي اشتغلت وإحنا نفحص ما نرجعها مقطوعة
            }
            try { File.Delete(part); } catch { }
            if (net) { var fix = new SemaphoreSlim(12); await Task.WhenAll(h.Where(k => k.Value == 0).Select(k => k.Key).ToList().Select(id => turn(fix, () => Repair(id, false)))).ConfigureAwait(false); SaveHealth(); }
            }
            finally { if (held) one.Release(); Checking = false; checkOn = 0; }
        }
        public string HealthJson() { lock (hl) return js.Serialize(new { at = CheckedAt == DateTime.MinValue ? "" : CheckedAt.ToString("o"), checking = Checking, done = Done, total = Total, h = Health }); }
    }
}
