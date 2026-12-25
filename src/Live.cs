// EXT TV - Developed by EXT Ali
// المسجّل الداخلي: يسحب بث القناة، يحفظ آخر دقايق على القرص، ويقدّمها للمشغّل المدمج. لهذا نگدر نوقف ونرجّع أي قناة مباشرة.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ExtTv
{
    public static class Net
    {
        public const string PlayerUA = "VLC/3.0.20 LibVLC/3.0.20";
        // للبث بس: كثير قنوات شهاداتها منتهية. التحديثات وجدول القنوات تروح من Strict
        public static readonly HttpClient Media = Make(true), Strict = Make(false);
        static HttpClient Make(bool lax)
        {
            // 0 = ويندوز يختار أحدث تشفير يعرفه. تثبيت رقم TLS 1.3 باليد يوقف الشبكة كلها على .NET 4.7.2 (ويندوز 10 القديم)
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)0; } catch (NotSupportedException) { ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; }
            ServicePointManager.DefaultConnectionLimit = 200; ServicePointManager.Expect100Continue = false;
            var h = new HttpClientHandler { AllowAutoRedirect = true, MaxAutomaticRedirections = 8, UseCookies = lax, AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate };
            if (lax) { h.ServerCertificateCustomValidationCallback = delegate { return true; }; h.CookieContainer = new CookieContainer(4000, 60, 8192); }
            var c = new HttpClient(h); c.Timeout = TimeSpan.FromSeconds(60); return c;
        }
        public static HttpClient Session() { return Make(true); }   // لكل قناة كوكيزها، حتى فحص القنوات ما يخربط اللي جاي ينشاف
        // سرعة النت المقاسة (بت بالثانية)، تنحفظ حتى أول قناة تنفتح بالجودة المناسبة
        public static double Bps; public static long Total; static readonly object bl = new object(); static DateTime at; public static bool Known { get { lock (bl) return (DateTime.UtcNow - at).TotalMinutes < 10; } }   // انقاس النت قبل شوية
        static double top; static DateTime topAt; public static double Top { get { lock (bl) return (DateTime.UtcNow - topAt).TotalMinutes < 15 ? top : 0; } }   // أعلى سرعة شفناها قريب: بيها نعرف البطء من السيرفر لو من النت
        public static void Measure(double x) { lock (bl) { at = DateTime.UtcNow; if (x > top || (at - topAt).TotalMinutes > 15) { top = x; topAt = at; } else if (x > top * .7) topAt = at; } lock (bl) Bps = Bps <= 0 ? x : x > Bps ? Bps * .5 + x * .5 : Math.Exp(Math.Log(Bps) * .6 + Math.Log(Math.Max(1e4, x)) * .4); }
        // عنوان داخل شبكة البيت: القنوات العامة ممنوعة توصل إله
        public static bool Local(string u)
        {
            Uri x; if (!Uri.TryCreate(u, UriKind.Absolute, out x)) return false; string h = x.Host.Trim('[', ']').ToLowerInvariant(); IPAddress ip;
            if (h == "localhost" || h.EndsWith(".localhost") || h.EndsWith(".local") || h.EndsWith(".lan") || h.EndsWith(".home")) return true; if (!IPAddress.TryParse(h, out ip)) return false;
            if (IPAddress.IsLoopback(ip) || ip.IsIPv6LinkLocal || ip.IsIPv6SiteLocal || ip.IsIPv4MappedToIPv6) return true; var b = ip.GetAddressBytes(); if (b.Length != 4) return (b[0] & 0xfe) == 0xfc;
            return b[0] == 0 || b[0] == 10 || b[0] == 127 || b[0] == 169 && b[1] == 254 || b[0] == 172 && (b[1] & 0xf0) == 16 || b[0] == 192 && b[1] == 168;
        }
        public static bool Web(string u) { Uri x; return Uri.TryCreate(u, UriKind.Absolute, out x) && (x.Scheme == "http" || x.Scheme == "https"); }
        public class Got { public byte[] Data; public string Url; public string Type; public string Text { get { return Encoding.UTF8.GetString(Data); } } }
        // للقوائم الصغيرة: أحياناً أول اتصال يضيع. إذا ما جاوب خلال ثانيتين ونص نفتح ثاني ونشتغل على الأسرع
        // twice = فشل بسرعة؟ نسأل مرة ثانية: اكو سيرفرات وحدة من نسخها خربانة وترد «غير موجود» مرة من كل ثلاثة
        public static async Task<Got> Quick(HttpClient c, string url, string ua, string re, int ms, int max, CancellationToken ct, bool twice = false)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            try
            {
                var a = Get(c, url, ua, re, 0, 0, ms, max, cts.Token); if (await Task.WhenAny(a, Task.Delay(2500, ct)).ConfigureAwait(false) == a || ct.IsCancellationRequested) { if (!twice || a.Status == TaskStatus.RanToCompletion || ct.IsCancellationRequested) return await a.ConfigureAwait(false); await Task.Delay(800, ct).ConfigureAwait(false); return await Get(c, url, ua, re, 0, 0, ms, max, cts.Token).ConfigureAwait(false); }
                var b = Get(c, url, ua, re, 0, 0, ms, max, cts.Token); var f = await Task.WhenAny(a, b).ConfigureAwait(false); if (f.Status != TaskStatus.RanToCompletion) f = f == a ? b : a;
                return await f.ConfigureAwait(false);
            }
            finally { Drop(cts, null); }
        }
        // ويندوز يكمّل آخر 64 كيلوبايت قبل ما يسد الاتصال، وعلى سيرفر بطيء تاخذ ثواني: نسده بخيط ثاني حتى ما ينتظره أحد
        static void Drop(CancellationTokenSource c, IDisposable r) { ThreadPool.QueueUserWorkItem(delegate { try { c.Cancel(); } catch { } try { if (r != null) r.Dispose(); } catch { } c.Dispose(); }); }
        static HttpRequestMessage Ask(string url, string ua, string re, long off, long len)
        {
            var q = new HttpRequestMessage(HttpMethod.Get, url); q.Headers.TryAddWithoutValidation("User-Agent", string.IsNullOrEmpty(ua) ? PlayerUA : ua); if (!string.IsNullOrEmpty(re)) q.Headers.TryAddWithoutValidation("Referer", re);
            if (len > 0) q.Headers.Range = new RangeHeaderValue(off, off + len - 1); return q;
        }
        // قطعة كبيرة من سيرفر يحدد سرعة كل اتصال: إذا طلع بطيء والنت بيه مجال، كم اتصال زيادة ينزّلون القطعة من آخرها لحد ما يلتقون بالأول.
        // help(بايت بالثانية، الثواني الباقية، حجم القطعة) = كم مساعد نريد. نفس البايتات تنزل، بس من أكثر من باب
        public static async Task<Got> Pull(HttpClient c, string url, string ua, string re, int ms, Func<double, double, int, int> help, CancellationToken ct)
        {
            var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); HttpResponseMessage r = null;
            try
            {
                cts.CancelAfter(ms); r = await c.SendAsync(Ask(url, ua, re, 0, 0), HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false);
                {
                    string to = r.RequestMessage.RequestUri.AbsoluteUri; r.EnsureSuccessStatusCode(); if (!Local(url) && Local(to)) throw new InvalidDataException("local"); long? cl = r.Content.Headers.ContentLength;
                    string type = r.Content.Headers.ContentType == null ? "" : r.Content.Headers.ContentType.ToString().ToLowerInvariant(), tag = r.Headers.ETag == null ? null : r.Headers.ETag.Tag;
                    cts.Token.Register(delegate { try { r.Dispose(); } catch { } }); var s = await r.Content.ReadAsStreamAsync().ConfigureAwait(false);
                    {
                        if (cl == null || cl < 600000 || cl > 64 << 20 || r.StatusCode != HttpStatusCode.OK || type.Contains("html"))
                        {
                            var all = new MemoryStream(); var buf = new byte[65536]; int g; while ((g = await s.ReadAsync(buf, 0, buf.Length, cts.Token).ConfigureAwait(false)) > 0) { all.Write(buf, 0, g); Interlocked.Add(ref Total, g); if (all.Length > 200 * 1024 * 1024) throw new IOException("too big"); }
                            cts.Token.ThrowIfCancellationRequested(); return new Got { Data = all.ToArray(), Url = to, Type = type };
                        }
                        int n = (int)cl.Value, lo = 0, hi = n, next = n, size = 0, lame = 0; var d = new byte[n]; var k = new object(); var ends = new Dictionary<int, int>(); var cuts = new List<int>(); bool team = false; var met = new TaskCompletionSource<bool>(); var w = System.Diagnostics.Stopwatch.StartNew();
                        Func<Task> aide = async () =>
                        {
                            try
                            {
                                while (true)
                                {
                                    int b, z; lock (k) { z = Math.Min(size, next - lo); if (z < 65536) return; b = next -= z; }
                                    using (var q = await c.SendAsync(Ask(to, ua, re, b, z), HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false))
                                    {
                                        var h = q.Content.Headers; if (q.StatusCode != HttpStatusCode.PartialContent || h.ContentLength != z || h.ContentRange == null || h.ContentRange.From != b || h.ContentRange.HasLength && h.ContentRange.Length != n || tag != null && q.Headers.ETag != null && q.Headers.ETag.Tag != tag) { help(0, 0, -1); return; }
                                        using (cts.Token.Register(delegate { try { q.Dispose(); } catch { } }))
                                        using (var t = await q.Content.ReadAsStreamAsync().ConfigureAwait(false)) { int g = 0, x; while (g < z && (x = await t.ReadAsync(d, b + g, z - g, cts.Token).ConfigureAwait(false)) > 0) { g += x; Interlocked.Add(ref Total, x); } if (g < z) throw new IOException("short"); }
                                        lock (k) { ends[b + z] = b; cuts.Add(b); int st; while (ends.TryGetValue(hi, out st)) { ends.Remove(hi); hi = st; } if (hi <= lo) met.TrySetResult(true); }
                                    }
                                }
                            }
                            catch (Exception) { if (!cts.IsCancellationRequested && Interlocked.Increment(ref lame) > 1) help(0, 0, -1); }
                        };
                        while (true)
                        {
                            int want; lock (k) want = Math.Min(65536, hi - lo); if (want <= 0) break;
                            var rd = s.ReadAsync(d, lo, want, cts.Token); if (team && await Task.WhenAny(rd, met.Task).ConfigureAwait(false) != rd) { var no = rd.ContinueWith(t => { var e = t.Exception; }); break; }
                            int got = await rd.ConfigureAwait(false); if (got <= 0) { cts.Token.ThrowIfCancellationRequested(); throw new IOException("short"); } lock (k) lo += got; Interlocked.Add(ref Total, got);
                            double sec = w.Elapsed.TotalSeconds; if (!team && sec > 1 && n - lo > 300000) { int y = help(lo / sec, (n - lo) / (lo / sec), n); if (y > 0) { team = true; size = Math.Max(131072, Math.Min(1 << 20, (n - lo) / (y * 5))); for (int i = 0; i < y; i++) { var no = aide(); } } }
                        }
                        ct.ThrowIfCancellationRequested();
                        lock (k) if (d[0] == 0x47 && n % 188 == 0) foreach (int b in cuts) { int p = (b + 187) / 188 * 188; if (p < n && d[p] != 0x47 || p >= 188 && d[p - 188] != 0x47) throw new InvalidDataException("parts"); }   // نسخة ثانية من القطعة بسيرفر ثاني
                        return new Got { Data = d, Url = to, Type = type };
                    }
                }
            }
            finally { Drop(cts, r); }
        }
        public static async Task<Got> Get(HttpClient c, string url, string ua, string re, long off, long len, int ms, int max, CancellationToken ct)
        {
            using (var cts = CancellationTokenSource.CreateLinkedTokenSource(ct))
            {
                cts.CancelAfter(ms);
                using (var r = await c.SendAsync(Ask(url, ua, re, off, len), HttpCompletionOption.ResponseHeadersRead, cts.Token).ConfigureAwait(false))
                {
                    r.EnsureSuccessStatusCode(); if (!Local(url) && Local(r.RequestMessage.RequestUri.AbsoluteUri)) throw new InvalidDataException("local");
                    using (cts.Token.Register(delegate { try { r.Dispose(); } catch { } }))
                    using (var s = await r.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        var ms2 = new MemoryStream(); var b = new byte[max > 0 && max < 65536 ? max : 65536]; int n;
                        while ((n = await s.ReadAsync(b, 0, b.Length, cts.Token).ConfigureAwait(false)) > 0)
                        {
                            ms2.Write(b, 0, n); Interlocked.Add(ref Total, n);
                            if (max > 0 && ms2.Length >= max) break;
                            if (ms2.Length > 200 * 1024 * 1024) throw new IOException("too big");
                        }
                        cts.Token.ThrowIfCancellationRequested();
                        return new Got { Data = ms2.ToArray(), Url = r.RequestMessage.RequestUri.AbsoluteUri, Type = r.Content.Headers.ContentType == null ? "" : r.Content.Headers.ContentType.ToString().ToLowerInvariant() };
                    }
                }
            }
        }
    }

    public class Seg { public long Sn; public double Dur, Took; public string Url, Key, File; /* Key = رابط المفتاح + سطر + IV */ public long Off, Len, Size; public int Map = -1, Cc = -1, Cuts; /* Cc = عدّاد فواصل المصدر، Cuts = كم فاصل نكتب قبلها */ public bool Disc, Dark; /* Dark = بلا صورة تنفك */ public DateTime Pdt, At; /* At = متى كانت آخر البث */ }

    // ملف m3u8 مقروء
    public class Playlist
    {
        public bool Master, End, Numbered; public double Target = 6; public long Seq; public List<Seg> Segs = new List<Seg>();
        public List<Dictionary<string, string>> Variants = new List<Dictionary<string, string>>(), Audio = new List<Dictionary<string, string>>();
        public List<string[]> Maps = new List<string[]>();
        public static Dictionary<string, string> Attr(string s)
        {
            var d = new Dictionary<string, string>();
            foreach (Match m in Regex.Matches(s, "([A-Z0-9-]+)=(\"[^\"]*\"|[^,]*)")) d[m.Groups[1].Value] = m.Groups[2].Value.Trim('"');
            return d;
        }
        // علامة آخر قطعة. إذا بقت نفسها فترة طويلة فالمصدر واقف ويعيد نفس آخر ثواني (ممكن من أشهر)، حتى لو الرابط يفتح والقطعة تنزل
        public string Mark() { var s = Segs[Segs.Count - 1]; string n = s.Url.Split('?')[0]; return s.Sn + " " + n.Substring(n.LastIndexOf('/') + 1) + " " + (s.Pdt > DateTime.MinValue ? s.Pdt.Ticks : 0); }
        public double Patience { get { return Math.Max(45, Math.Min(80, 4 * Segs.Skip(Math.Max(0, Segs.Count - 5)).Average(s => s.Dur))); } }   // مو أقل: العراقية سليمة وتنزّل قطعها دفعة كل 30 ثانية
        static string Abs(string b, string u) { string r = new Uri(new Uri(b), u).AbsoluteUri; if (Net.Local(r) && !Net.Local(b)) throw new InvalidDataException("local"); return r; }
        static double D(string s) { double d; double.TryParse(Regex.Match(s, @"[\d.]+").Value, NumberStyles.Float, CultureInfo.InvariantCulture, out d); return d; }
        public static Playlist Parse(string text, string url)
        {
            var p = new Playlist(); var g = new Seg(); Dictionary<string, string> v = null; string key = null; int map = -1; long sn = 0, next = 0; int cc = -1; bool disc = false; DateTime pdt = DateTime.MinValue;
            if (text.IndexOf("#EXTM3U", StringComparison.Ordinal) < 0) throw new InvalidDataException("not hls");
            foreach (var raw in text.Split('\n'))
            {
                string l = raw.Trim(); if (l.Length == 0) continue;
                if (l[0] == '#')
                {
                    int c = l.IndexOf(':'); string t = c < 0 ? l : l.Substring(0, c), a = c < 0 ? "" : l.Substring(c + 1);
                    if (t == "#EXT-X-STREAM-INF") { p.Master = true; v = Attr(a); }
                    else if (t == "#EXT-X-MEDIA") { var m = Attr(a); if (m.ContainsKey("TYPE") && m["TYPE"] == "AUDIO") { if (m.ContainsKey("URI")) m["URI"] = Abs(url, m["URI"]); p.Audio.Add(m); } }   // بلا رابط = الصوت داخل الصورة
                    else if (t == "#EXT-X-TARGETDURATION") p.Target = Math.Max(1, D(a));
                    else if (t == "#EXT-X-MEDIA-SEQUENCE") { p.Numbered = long.TryParse(a.Trim(), out sn); p.Seq = sn; }
                    else if (t == "#EXTINF") g.Dur = D(a);
                    else if (t == "#EXT-X-DISCONTINUITY") { disc = true; if (cc >= 0) cc++; }
                    else if (t == "#EXT-X-DISCONTINUITY-SEQUENCE") { if (!int.TryParse(a.Trim(), out cc)) cc = -1; }
                    else if (t == "#EXT-X-ENDLIST") p.End = true;
                    else if (t == "#EXT-X-PROGRAM-DATE-TIME") { DateTimeOffset o; if (DateTimeOffset.TryParse(a, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out o)) pdt = o.UtcDateTime; }
                    else if (t == "#EXT-X-BYTERANGE") { var x = a.Split('@'); g.Len = long.Parse(x[0]); g.Off = x.Length > 1 ? long.Parse(x[1]) : next; next = g.Off + g.Len; }
                    else if (t == "#EXT-X-KEY")
                    {
                        var k = Attr(a); string me = k.ContainsKey("METHOD") ? k["METHOD"] : "NONE";
                        if (me == "NONE") key = null;
                        else if (me == "AES-128" && k.ContainsKey("URI")) key = Abs(url, k["URI"]) + "\n" + (k.ContainsKey("IV") ? k["IV"] : "");
                        else throw new NotSupportedException("drm");
                    }
                    else if (t == "#EXT-X-MAP") { var m = Attr(a); var e = new[] { Abs(url, m["URI"]), m.ContainsKey("BYTERANGE") ? m["BYTERANGE"] : "" }; map = p.Maps.FindIndex(z => z[0] == e[0] && z[1] == e[1]); if (map < 0) { p.Maps.Add(e); map = p.Maps.Count - 1; } }
                }
                else if (v != null) { v["URI"] = Abs(url, l); p.Variants.Add(v); v = null; }
                else
                {
                    if (g.Dur <= 0) g.Dur = p.Target;
                    g.Url = Abs(url, l); g.Sn = sn++; g.Key = key != null && key.EndsWith("\n") ? key + "0x" + g.Sn.ToString("x32") : key;   // بلا IV: رقم القطعة الأصلي هو IV
                    g.Map = map; g.Disc = disc; g.Cc = cc; g.Pdt = pdt; if (pdt > DateTime.MinValue) pdt = pdt.AddSeconds(g.Dur);
                    p.Segs.Add(g); g = new Seg(); disc = false;
                }
            }
            return p;
        }
    }

    // مسار واحد (صورة أو صوت): يتابع القائمة وينزّل كل قطعة جديدة
    public class Track
    {
        readonly Live L; public readonly string Name; public string Url; public string Error; public bool Ended;
        public readonly List<Seg> Segs = new List<Seg>(); readonly Dictionary<string, int> mapIx = new Dictionary<string, int>(); readonly List<string> maps = new List<string>(), keys = new List<string>(); readonly Dictionary<string, int> keyIx = new Dictionary<string, int>(); readonly Dictionary<string, byte[]> keyData = new Dictionary<string, byte[]>();
        long last = -1, again = -1; string lastUrl, lastFrom; double target = 2, beat = 6; int discSeq, active, turn, laid; bool force; int srcCc = -1, era, told = -1, rim = -1; /* عدّاد فواصل المصدر عند آخر البث */ bool even; DateTime behind = DateTime.MaxValue, edgeAt, lastEnd; CancellationTokenSource cut = new CancellationTokenSource(); public double Speed = 99, Rate;   // 99 = بعد ما انقاست. Rate = بت بالثانية الواحدة من القناة نفسها
        int pic = -1, fogOf = -1, dim; double fog; /* pic = آخر جودة شفنا بيها صورة. fog = ثواني متتالية بلا صورة، dim = كم قطعة */ volatile Seg head; bool dat, num, met; double typ;   // أول قطعة اختاريناها، حتى الصوت والصورة يبدون سوية
        public long Sent { get { return Interlocked.Read(ref outSn); } }
        public long Bytes; long outSn = -1, asked = -1; DateTime since = DateTime.UtcNow, added;
        public bool Quiet, Frozen;   // Quiet = نزّلنا كل الموجود وننتظر المصدر. Frozen = انتظرنا هواي وما نزّل شي: واقف
        public bool Overdue { get { return Quiet && (DateTime.UtcNow - since).TotalSeconds > Math.Max(8, beat * 1.5); } }
        public bool Dry { get { return Quiet && Interlocked.Read(ref asked) >= outSn; } }   // المشاهد خلّص كل اللي عندنا والمصدر ساكت
        public bool Near { get { return Busy || (DateTime.UtcNow - added).TotalSeconds < 8; } }   // قطعة وصلت هسه أو جاي تنزل
        public readonly SemaphoreSlim Fresh = new SemaphoreSlim(0);
        public Track(Live l, string name, string url) { L = l; Name = name; Url = url; }
        public int Turn { get { return turn; } }   // كم مرة تبدلت الجودة
        public bool Busy { get { return Thread.VolatileRead(ref active) > 0; } }
        public double Window { get { lock (Segs) return Segs.Sum(s => s.Dur); } }
        public void Switch(string url, bool now) { lock (mapIx) { Url = url; turn++; Rate = 0; since = DateTime.UtcNow; Frozen = false; gate = null; helped = false; Interlocked.Exchange(ref due, 0); if (now) Cut(); } }
        public void Link(string url) { lock (mapIx) Url = url; }   // نفس الجودة برابط مجدد
        // الإلغاء نفسه يصير بخيط ثاني، حتى ما يكمّل شغل غيرنا وإحنا ماسكين القفل
        void Cut() { CancellationTokenSource c; lock (mapIx) { c = cut; cut = new CancellationTokenSource(); } ThreadPool.QueueUserWorkItem(delegate { try { c.Cancel(); } catch { } }); }
        static double Mean(List<Seg> S) { return S.Skip(Math.Max(0, S.Count - 5)).Average(s => s.Dur); }   // طول القطعة المعتاد
        internal static string Bare(string u) { return u.Split('?')[0]; }
        static string Tail(string u) { string n = Bare(u); n = n.Substring(n.LastIndexOf('/') + 1); int e = n.LastIndexOf('.'); if (e > 0) n = n.Substring(0, e); var m = Regex.Match(n, @"(\d{3,})\D*$"); return m.Success ? m.Groups[1].Value : n; }   // رقم القطعة من اسم ملفها
        int Same(List<Seg> S, Func<string, string> f) { string x = f(lastUrl); int i = S.FindIndex(s => f(s.Url) == x); return i >= 0 && S.FindLastIndex(s => f(s.Url) == x) == i ? i : -1; }   // اسم مكرر بأكثر من قطعة ما نصدّقه
        // وين وصلنا بهاي القائمة؟ نحتاجها لما يتبدل الرابط أو الجودة، لأن هواي قنوات ترقّم كل جودة برقم يختلف. نصدّق وقت البث، بعده اسم الملف، بعده الرقم،
        // بشرط «الجديد» ما يطلع أطول من الوقت اللي مر فعلاً. وإذا ولا واحد ينصدّق، نحسبها من آخر القائمة بالوقت اللي مر
        int Place(Playlist p, bool dated)
        {
            var S = p.Segs; int n = S.Count, i, k = n - 1; double gone = (DateTime.UtcNow - edgeAt).TotalSeconds, d = S[k].Dur, end = d, typ = Mean(S), tol = Math.Max(p.Target, beat) * 1.5 + 2; Func<int, bool> fits = x => x >= n ? gone <= end + tol /* ما ننطر قطعة جديدة للأبد */ : S.Skip(x).Sum(s => s.Dur) <= gone + tol;
            if (dated && lastEnd > DateTime.MinValue && (lastEnd - S[k].Pdt).TotalSeconds <= d + tol) { i = S.FindIndex(s => s.Pdt.AddSeconds(s.Dur / 2) > lastEnd); if (i < 0) i = n; if (fits(i)) return i; }
            i = Same(S, Tail) + 1; if (i == 0) i = Same(S, Bare) + 1; if (i > 0 && fits(i)) return i;
            if (p.Numbered && S[k].Sn >= last - 2 && S[0].Sn <= last + 6) { i = S.FindIndex(s => s.Sn > last); if (i < 0) i = n; if (fits(i)) return i; }
            if (gone < Math.Min(typ, beat * 1.5)) return n;   // ننطر قطعة جديدة أكيدة، بس مو أطول من صبر المشاهد: جودة مقصوصة قطع أطول ما توگف الصورة
            while (k > 0 && d + S[k - 1].Dur < gone + beat * .25) d += S[--k].Dur; return k;
        }
        // قائمة الصوت أو قائمة الصورة تتأخر أحياناً عن الثانية بقطعة، والمشغّل ما يبدي إلا بقطعة موجودة بالاثنين، ويعيد قراءة القائمة بعد عشر ثواني. نبدي الاثنين من نفس المكان
        async Task<List<Seg>> Meet(List<Seg> S, bool dated, bool numbered, double mean)
        {
            dat = dated; num = numbered; typ = mean; head = S[0]; var o = this == L.A ? L.V : L.A; for (int i = 0; i < 40 && o.head == null && o.Error == null; i++) await Task.Delay(40, L.Cts.Token).ConfigureAwait(false);
            var h = o.head; bool by; lock (L) { by = o.met; met = true; } if (h == null) return S; int k = dated && o.dat ? S.FindIndex(s => (s.Pdt - h.Pdt).TotalSeconds + s.Dur > Math.Min(1, s.Dur * .3)) : numbered && o.num && Math.Abs(mean - o.typ) < mean * .25 ? S.FindIndex(s => s.Sn >= h.Sn) : 0;
            var R = k > 0 && k <= 2 && k < S.Count ? S.Skip(k).ToList() : S;   // فرق أكبر من قطعتين = كل واحد يعد لحاله
            if (by && !dated && !o.dat && numbered && o.num && Math.Abs(R[0].Sn - h.Sn) <= 2 && Math.Abs(mean - o.typ) < mean * .25) { var t = h.Pdt.AddSeconds((R[0].Sn - h.Sn) * o.typ); foreach (var s in R) { s.Pdt = t; t = t.AddSeconds(s.Dur); } head = R[0]; }   // المصدر ما كاتب وقت، وإحنا حسبناه من آخر كل قائمة: نفس القطعة لازم إلها نفس الوقت
            return R;
        }
        // بيها بداية صورة تنفك؟ (ترويسة H.264 أو H.265 أو MPEG-2)
        internal static bool Lit(byte[] d) { for (int i = 3; i < d.Length - 1; i++) { if (d[i - 1] != 1 || d[i - 2] != 0 || d[i - 3] != 0) continue; byte b = d[i]; if ((b & 0x9F) == 7 || b == 0x42 && d[i + 1] == 1 || b == 0xB3) return true; } return false; }
        internal static bool Blind(double sum, int n) { return sum >= 8 || sum >= 6 && n > 1; }
        async Task<Net.Got> Fetch(string u, long off, long len, int ms) { return await Net.Get(L.Http, u, L.UA, L.Ref, off, len, ms, 0, L.Cts.Token).ConfigureAwait(false); }
        public async Task Run()
        {
            int fails = 0, lost = 0, tried = 0;
            while (!L.Cts.IsCancellationRequested)
            {
                double wait = 1; bool bad = false; var stop = CancellationToken.None;
                try
                {
                    string from; int was; lock (mapIx) { from = Url; was = turn; stop = cut.Token; }   // تبدلت الجودة والقائمة القديمة بعدها تنزل: تنلغي هي هم
                    Net.Got g; using (var c = CancellationTokenSource.CreateLinkedTokenSource(L.Cts.Token, stop)) g = await Net.Quick(L.Http, from, L.UA, L.Ref, 9000, 0, c.Token).ConfigureAwait(false);
                    var p = Playlist.Parse(g.Text, g.Url); if (p.End && !L.Own) { if (Segs.Count == 0) { if (L.Swap(this, false)) continue; Error = "frozen"; Pulse(); return; } p.End = false; }   // قناة مباشرة قائمتها «منتهية» = المصدر طفّى وترك آخر تسجيل
                    int count = p.Segs.Count, at = -1; if (count > 0) rim = Math.Max(0, p.Segs[count - 1].Cc); double mean = count > 0 ? Mean(p.Segs) : 0; if (mean > 0) p.Target = Math.Min(p.Target, Math.Ceiling(mean * 3)); /* قناة كاتبة 55617 ثانية وقطعها 8 */ bool dated = count > 0 && p.Segs[0].Pdt > DateTime.MinValue;
                    target = Math.Max(target, p.Target); double z = 0; for (int i = count - 1; i >= 0; i--) { p.Segs[i].At = DateTime.UtcNow.AddSeconds(-z); z += p.Segs[i].Dur; }
                    if (count > 0 && last >= 0 && !p.End)
                    {
                        if (from != lastFrom) at = Place(p, dated); else if (!p.Numbered) { at = Same(p.Segs, Bare) + 1; if (at == 0) at = Same(p.Segs, u => u) + 1; if (at == 0) { at = Place(p, dated); force = true; } }   // مصدر بلا ترقيم: نعرف مكاننا من الرابط
                        if (!p.Numbered) for (int i = 0; i < count; i++) p.Segs[i].Sn = last + 1 + i - at;
                        if (at >= 0) { behind = DateTime.MaxValue; if (at < count && p.Segs[at].Sn != last + 1) force = true; }
                    }
                    if (count > 0 && last >= 0 && at < 0)
                    {
                        long lo = p.Segs[0].Sn, hi = p.Segs[p.Segs.Count - 1].Sn;
                        if (hi >= last) behind = DateTime.MaxValue; else if (behind == DateTime.MaxValue) behind = DateTime.UtcNow;
                        if (hi < last && (DateTime.UtcNow - behind).TotalSeconds > (hi < last - 20 ? 6 : Math.Max(12, p.Target * 3))) { at = Place(p, dated); force = true; L.Break(); }   // المصدر بدا الترقيم من جديد. ما نصدّگ من أول مرة: أحياناً يرسل لحظة قائمة مقصوصة من قبل ساعتين
                        else if (lo > last + 1) { force = true; if ((lo - last - 1) * mean > 8) L.Break(); if (z > (DateTime.UtcNow - edgeAt).TotalSeconds + p.Target * 3) at = Place(p, dated); }   // فاتتنا قطع: نگول للمشغّل اكو فجوة. وإذا الترقيم قفز والقائمة طويلة، ما نعيد اللي انشاف
                    }
                    if (p.Segs.Count > 0 && p.Segs[0].Pdt == DateTime.MinValue) { var t = DateTime.UtcNow.AddSeconds(-p.Segs.Sum(s => s.Dur)); foreach (var s in p.Segs) { s.Pdt = t; t = t.AddSeconds(s.Dur); } }
                    var fresh = (at >= 0 ? p.Segs.Skip(at) : p.Segs.Where(s => s.Sn > last)).ToList();
                    // أول فتحة: نبدي قبل النهاية بثلاث أضعاف طول القطعة مثل ما يوصي المعيار، لأن بعض القنوات تنزّل قطعها دفعات. ونفس الشي إذا غبنا أكثر من 10 دقايق (نوم الحاسبة): ما ننزّل كل اللي فات
                    if (!p.End && (last < 0 || fresh.Sum(s => s.Dur) > 600)) { if (last >= 0) { force = true; L.Break(); } double d = 0, want = Math.Max(14, Math.Min(36, 3 * p.Target)); int n = 0; while (n < fresh.Count && (n < 2 || d < want)) { d += fresh[fresh.Count - 1 - n].Dur; n++; } fresh = fresh.Skip(fresh.Count - n).ToList(); }
                    if (last < 0 && !p.End && L.A != null && fresh.Count > 0) fresh = await Meet(fresh, dated, p.Numbered, mean).ConfigureAwait(false);
                    Quiet = fresh.Count == 0 && count > 0; if (!Quiet) { since = DateTime.UtcNow; Frozen = false; } else if ((DateTime.UtcNow - since).TotalSeconds > p.Patience) Frozen = true;
                    // أول القطع تنزل سوية حتى تنفتح القناة بسرعة، وتنضاف بالترتيب
                    var jobs = new Queue<KeyValuePair<Seg, Task<bool>>>(); int ix = 0; bool drop = false, retry = false;
                    while (ix < fresh.Count || jobs.Count > 0)
                    {
                        while (p.End && outSn - Interlocked.Read(ref asked) > 40) await Task.Delay(400, L.Cts.Token).ConfigureAwait(false);   // رابط مسجّل مو مباشر: ننزّل كم دقيقة لگدام المشاهد بس
                        bool alone = Window <= 0 && ix < fresh.Count && this != L.A && (fresh[ix].Dur > 4 || Speed < 99 && fresh[ix].Dur / Speed > .7);   // أول قطعة إلها النت كله، حتى الصورة تطلع بسرعة
                        int par = alone || Speed < 2.5 ? 1 : Speed < 5 ? 2 : 3;
                        while (jobs.Count < par && ix < fresh.Count) { var f = fresh[ix++]; jobs.Enqueue(new KeyValuePair<Seg, Task<bool>>(f, Down(f, p, stop))); }
                        var j = jobs.Dequeue(); if (Window <= 0) { Interlocked.Exchange(ref due, 0); helped = false; gate = j.Key; }
                        if (alone && ix < fresh.Count) { long had = Interlocked.Read(ref Net.Total); if (await Task.WhenAny(j.Value, Task.Delay(2500, L.Cts.Token)).ConfigureAwait(false) != j.Value && !helped && (Interlocked.Read(ref Net.Total) - had) * 3.2 < Net.Bps * .5) while (jobs.Count < 2 && ix < fresh.Count) { var f = fresh[ix++]; jobs.Enqueue(new KeyValuePair<Seg, Task<bool>>(f, Down(f, p, stop))); } }   // السيرفر هو البطيء والنت بيه مجال: ننزّل البقية وياها
                        bool ok = await j.Value.ConfigureAwait(false);
                        if (ok && from == Url && pic != was)
                        {
                            // صوت بلا صورة: هاي الجودة خربانة عند المصدر، ناخذ غيرها. قناة سليمة ممكن تجيها قطعة بلا بداية صورة، فما نحكم إلا على ست ثواني متتالية وأكثر
                            if (fogOf != was) { fogOf = was; fog = 0; dim = 0; }
                            bool yes = !j.Key.Dark, next = false; if (!yes)
                            {
                                fog += j.Key.Dur; dim++; double sum = fog; int c = dim; var q = new Queue<KeyValuePair<Seg, Task<bool>>>(jobs);
                                while (!yes && !Blind(sum, c))
                                {
                                    if (q.Count == 0) { if (ix >= fresh.Count) break; var f = fresh[ix++]; var add = new KeyValuePair<Seg, Task<bool>>(f, Down(f, p, stop)); jobs.Enqueue(add); q.Enqueue(add); }
                                    var x = q.Dequeue(); if (!await x.Value.ConfigureAwait(false)) break; if (x.Key.Dark) { sum += x.Key.Dur; c++; } else yes = next = true;
                                }
                                if (!yes && Blind(sum, c) && from == Url) { if (L.Swap(this, laid != was || Segs.Count > 0, true)) { ok = false; try { File.Delete(j.Key.File); } catch { } } else yes = true; }   // ماكو غيرها: راديو
                            }
                            if (next && Segs.Count == 0) { try { File.Delete(j.Key.File); } catch { } continue; }   // أول قطعة بلا بداية صورة: نبدي من اللي بيها، حتى المشغّل ما يفتح القناة صوت بس
                            if (yes) { pic = was; L.Proved(this); }
                        }
                        bool moved = from != Url;
                        if (drop || moved && (!ok || Segs.Count == 0 && pic != was && j.Key.Dark)) { drop = true; ix = fresh.Count; if (ok) try { File.Delete(j.Key.File); } catch { } continue; }   // تبدلت الجودة: الباقي ننزله من الجودة الجديدة
                        if (!ok && !L.Cts.IsCancellationRequested)
                        {
                            // القطعة انرفضت: يا الرابط المؤقت خلص (نجدده)، يا انكتبت بالقائمة قبل ما توصل للسيرفر. بالحالتين نقرأ القائمة ونطلب نفس القطعة، ثلاث محاولات بين وحدة ووحدة ثانية
                            lost++; if (again != j.Key.Sn) { again = j.Key.Sn; tried = 0; } await L.Renew().ConfigureAwait(false); if (lost >= 3) L.Doubt(this);
                            if (from == Url && lost >= (Segs.Count > 0 ? 3 : 4) && L.Swap(this, laid != was)) { lost = 0; drop = true; ix = fresh.Count; continue; }
                            if (from != Url || j.Key.Took < 5 && ++tried <= (Segs.Count > 0 ? 3 : 1)) { retry = drop = true; ix = fresh.Count; Cut(); continue; }
                            if (Segs.Count == 0 && lost >= 6) { Error = "segments"; Pulse(); return; }   // القائمة تفتح وكل قطعها مقفولة: لا ننطر، خلي الأداة تروح لرابط ثاني
                        }
                        bool other = from != lastFrom; last = j.Key.Sn; lastFrom = from; lastUrl = j.Key.Url; beat = mean; edgeAt = j.Key.At; lastEnd = dated ? j.Key.Pdt.AddSeconds(j.Key.Dur) : DateTime.MinValue;
                        if (ok && Segs.Count == 0 && pic != was && j.Key.Dark) { try { File.Delete(j.Key.File); } catch { } fails = lost = 0; again = -1; continue; }   // بعدنا ما شفنا صورة ولا تأكدنا إنها راديو: ننطر اللي بعدها، لأن المشغّل إذا بدا بصوت بس يبقى بلا صورة
                        if (ok)
                        {
                            // المشغّل يطابق الصوت المنفصل ويه الصورة برقم الفاصل. فاصل زايد على واحد منهم = الصوت يسبق أو توگف، فناخذ فواصل المصدر نفسه، والمشترك بس من L.Era
                            var s = j.Key; if (L.A == null) s.Cuts = s.Disc || force || laid != was ? 1 : 0;
                            else { int e = L.Era, d = s.Cc >= 0 && srcCc >= 0 ? s.Cc - srcCc : s.Disc ? 1 : 0; if (d < 0 || other && d > 3) d = s.Disc ? 1 : 0; /* رابط ثاني بعدّاد مختلف */ if (outSn < 0) discSeq = Math.Max(0, s.Cc); else s.Cuts = d + e - era; era = e; }
                            s.Disc = s.Cuts > 0; srcCc = s.Cc; force = false; laid = was; Add(s); fails = lost = 0; again = -1;
                        }
                        else force = true;
                        if (moved) ix = fresh.Count;
                        if (L.Cts.IsCancellationRequested) return;
                    }
                    if (p.End && !drop && from == Url) { Ended = true; Pulse(); return; }
                    wait = from != Url ? .05 : retry ? 1 : fresh.Count > 0 ? Math.Max(.8, Math.Min(p.Target, mean) * .5) : Math.Max(.6, (mean > 0 ? Math.Min(p.Target, mean) : p.Target) * .25);
                }
                catch (NotSupportedException) { Error = "drm"; Pulse(); return; }
                catch (Exception e) { if (stop.IsCancellationRequested && !L.Cts.IsCancellationRequested) continue; bad = true; Quiet = false; fails++; if (fails >= 2 && L.Swap(this, laid != turn)) { fails = 0; continue; } if (Segs.Count == 0 && fails >= 2 || fails > 400) { /* النت مقطوع 8 دقايق */ Error = e.GetType().Name; Pulse(); return; } }
                if (bad) { wait = 1.2; if (Segs.Count > 0 && fails % 3 == 0) L.Doubt(this); if (Segs.Count > 0 && fails % 4 == 2) await L.Renew().ConfigureAwait(false); }   // الرابط المؤقت خلص: جيب واحد جديد والتسجيل يبقى
                try { await Task.Delay((int)(wait * 1000), L.Cts.Token).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
            }
        }
        // السيرفر هو البطيء مو النت؟ بأول الفتح نساعد إذا الباقي أكثر من ثانية، وبعده بس إذا التنزيل قريب من سرعة العرض. رابط المستخدم نفسه ما نفتح عليه أكثر من باب: بعض الاشتراكات تسمح باتصال واحد
        volatile bool solo, helped; volatile Seg aided, gate; long due, back; double pace, lone;   // gate = القطعة اللي ينطرها المشاهد بأول الفتح، due = متى تخلص حسب سرعتها، pace = سرعتها
        public double Left { get { long d = Interlocked.Read(ref due); return d == 0 ? -1 : Math.Max(0, (new DateTime(d) - DateTime.UtcNow).TotalSeconds); } }
        public double Pace { get { var g = gate; return g == null ? 0 : pace * Math.Min(1, 4 / Math.Max(1, g.Dur)); } }   // جودة تنزل قطعتها بأربع ثواني
        public bool Helped { get { return helped; } }
        int Aides(Seg s, double rate, double left, int n)
        {
            bool first = s == gate && Window <= 0;
            if (n < 0) { solo = true; helped = false; if (first) { pace = lone; Interlocked.Exchange(ref due, back); } return 0; }   // السيرفر ما يعطي أجزاء من القطعة
            if (first) { pace = lone = rate * 8; back = DateTime.UtcNow.AddSeconds(left).Ticks; Interlocked.Exchange(ref due, back); }
            if (solo || L.Own || this != L.V || s.Dur < 1) return 0; double f = rate * s.Dur / n, all = rate * 8 * Math.Max(1, active); if (Net.Top > 0 && Net.Top < all * 1.7) return 0;
            int y; if (Window <= 0) { y = left <= 1 || active > 1 && !first ? 0 : f < 1.5 ? 3 : 2; if (first) { if (helped = y > 0) { pace *= y + 1; Interlocked.Exchange(ref due, DateTime.UtcNow.AddSeconds(left / (y + 1)).Ticks); if (Net.Top > 0) L.Anew(); } } } else y = f < 1.5 ? f < .8 ? 3 : 2 : 0; if (y > 0) aided = s; return y;
        }
        async Task<bool> Down(Seg s, Playlist p, CancellationToken stop)
        {
            var all = System.Diagnostics.Stopwatch.StartNew(); for (int t = 0; t < 2; t++)
            {
                var w = System.Diagnostics.Stopwatch.StartNew(); int with = Interlocked.Increment(ref active); bool on = true;
                try
                {
                    Net.Got g; using (var c = CancellationTokenSource.CreateLinkedTokenSource(L.Cts.Token, stop)) g = s.Len > 0 ? await Net.Get(L.Http, s.Url, L.UA, L.Ref, s.Off, s.Len, (int)Math.Max(9000, s.Dur * 2500), 0, c.Token).ConfigureAwait(false) : await Net.Pull(L.Http, s.Url, L.UA, L.Ref, (int)Math.Max(9000, s.Dur * 2500), (a, b, n) => Aides(s, a, b, n), c.Token).ConfigureAwait(false);
                    on = false; with = Math.Max(with, Interlocked.Decrement(ref active) + 1);
                    if (g.Data.Length < 100 || g.Type.Contains("html")) { s.Took = all.Elapsed.TotalSeconds; return false; }
                    double sec = Math.Max(.02, w.Elapsed.TotalSeconds), v = Math.Min(50, s.Dur * with / sec); Speed = Speed >= 99 ? v : Speed * .5 + .5 * v; if (g.Data.Length > 60000) { if (this == L.V) Net.Measure(g.Data.Length * 8.0 * with / sec); /* قطع الصوت صغيرة ووقتها كله انتظار: تطلّع النت أبطأ من حقيقته */ if (s.Dur > .5) { double br = g.Data.Length * 8 / s.Dur; Rate = Rate <= 0 ? br : Rate * .5 + br * .5; } }
                    if (s.Key != null) await Key(s.Key.Split('\n')[0]).ConfigureAwait(false);   // المفتاح ينحفظ ويه القطعة، حتى الترجيع يشتغل بعد ما يتبدل
                    if (s.Map >= 0) { var m = p.Maps[s.Map]; string k = m[0] + "|" + m[1]; int ix; bool have; lock (mapIx) have = mapIx.TryGetValue(k, out ix);
                        if (!have) { long o = 0, l = 0; if (m[1].Length > 0) { var x = m[1].Split('@'); l = long.Parse(x[0]); o = x.Length > 1 ? long.Parse(x[1]) : 0; } var im = await Fetch(m[0], o, l, 9000).ConfigureAwait(false);
                            lock (mapIx) if (!mapIx.TryGetValue(k, out ix)) { string mf = Path.Combine(L.Dir, Name + "_init" + maps.Count); File.WriteAllBytes(mf, im.Data); maps.Add(mf); ix = maps.Count - 1; mapIx[k] = ix; } }
                        s.Map = ix; }
                    s.Dark = this == L.V && s.Key == null && s.Map < 0 && g.Data[0] == 0x47 && !Lit(g.Data);
                    s.File = Path.Combine(L.Dir, Name + "_" + Guid.NewGuid().ToString("N").Substring(0, 10)); s.Size = g.Data.Length;
                    using (var fs = new FileStream(s.File, FileMode.Create, FileAccess.Write, FileShare.Read, 65536, true)) await fs.WriteAsync(g.Data, 0, g.Data.Length).ConfigureAwait(false);
                    return true;
                }
                catch (Exception e) { if (L.Cts.IsCancellationRequested || stop.IsCancellationRequested) return false; if (e is InvalidDataException || aided == s) solo = true; /* وقعت والمساعدين وياها: ممكن السيرفر ما يقبل أكثر من اتصال */ if (w.Elapsed.TotalSeconds > 6) Speed = Math.Min(Speed * .5, .5); }   // انتهت المهلة = النت أبطأ من الجودة
                finally { if (on) Interlocked.Decrement(ref active); }
            }
            s.Took = all.Elapsed.TotalSeconds; return false;
        }
        async Task<byte[]> Key(string u)
        {
            byte[] b; lock (keyData) if (keyData.TryGetValue(u, out b)) return b;
            b = (await Fetch(u, 0, 0, 8000).ConfigureAwait(false)).Data; if (b.Length != 16) throw new InvalidDataException("key"); lock (keyData) keyData[u] = b; return b;
        }
        void Add(Seg s)
        {
            var old = new List<Seg>();
            lock (Segs)
            {
                outSn = outSn < 0 ? s.Sn : outSn + 1; added = DateTime.UtcNow;
                s.Sn = outSn; Segs.Add(s); Bytes += s.Size; double w = Segs.Sum(x => x.Dur);
                while (Segs.Count > 4 && (w > L.KeepSec || Bytes > L.KeepBytes)) { var x = Segs[0]; Segs.RemoveAt(0); w -= x.Dur; Bytes -= x.Size; discSeq += Segs[0].Cuts; old.Add(x); }
            }
            foreach (var x in old) try { File.Delete(x.File); } catch { }
            Pulse();
        }
        void Pulse() { Fresh.Release(8); }
        public async Task<string> M3u8()
        {
            for (var end = DateTime.UtcNow.AddSeconds(14); DateTime.UtcNow < end && Error == null && !L.Cts.IsCancellationRequested; )
            {
                lock (Segs) if (Segs.Count > 0)
                    {
                        if (this != L.A) break; if (!even && L.V.rim >= 0) { even = true; int d = L.V.rim - rim; if (Math.Abs(d) > 3) discSeq = Math.Max(0, discSeq + d); } if (discSeq <= L.V.told) break;
                    }
                await Fresh.WaitAsync(120).ConfigureAwait(false);
            }
            var b = new StringBuilder("#EXTM3U\n#EXT-X-VERSION:7\n"); var ci = CultureInfo.InvariantCulture;
            lock (Segs)
            {
                if (Segs.Count == 0) return null;
                b.Append("#EXT-X-TARGETDURATION:" + (int)Math.Ceiling(Math.Max(target, Segs.Max(s => s.Dur))) + "\n#EXT-X-MEDIA-SEQUENCE:" + Segs[0].Sn + "\n#EXT-X-DISCONTINUITY-SEQUENCE:" + discSeq + "\n");
                string k = null; int m = -1, cc = discSeq, top = this == L.A ? L.V.told : int.MaxValue; bool first = true, part = false;   // قائمة الصوت ما تسبق الصورة بفاصل، حتى المشغّل ما يعلگ بأول الفتح
                foreach (var s in Segs)
                {
                    if (!first && s.Cuts > 0) { if (cc + s.Cuts > top) { part = true; break; } cc += s.Cuts; for (int c = 0; c < s.Cuts; c++) b.Append("#EXT-X-DISCONTINUITY\n"); }
                    if (s.Key != k) { k = s.Key; if (k == null) b.Append("#EXT-X-KEY:METHOD=NONE\n"); else { var kv = k.Split('\n'); int ki; lock (keys) if (!keyIx.TryGetValue(kv[0], out ki)) { keys.Add(kv[0]); keyIx[kv[0]] = ki = keys.Count - 1; } b.Append("#EXT-X-KEY:METHOD=AES-128,URI=\"" + Name + "-key-" + ki + "\",IV=" + kv[1] + "\n"); } }
                    if (s.Map != m) { m = s.Map; if (m >= 0) b.Append("#EXT-X-MAP:URI=\"" + Name + "-init-" + m + ".mp4\"\n"); }
                    if (first || s.Disc) b.Append("#EXT-X-PROGRAM-DATE-TIME:" + s.Pdt.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", ci) + "\n");
                    b.Append("#EXTINF:" + s.Dur.ToString("0.0####", ci) + ",\n" + Name + "-seg-" + s.Sn + (m >= 0 ? ".m4s" : ".ts") + "\n"); first = false;
                }
                told = cc; if (Ended && !part) b.Append("#EXT-X-ENDLIST\n");
            }
            return b.ToString();
        }
        public string FileOf(string kind, long n)
        {
            if (kind == "seg") lock (Segs) { asked = n; var s = Segs.FirstOrDefault(x => x.Sn == n); return s == null ? null : s.File; }
            if (kind == "init") lock (mapIx) return n < maps.Count ? maps[(int)n] : null;
            return null;
        }
        public async Task<byte[]> KeyOf(int n) { string k; lock (keys) { if (n >= keys.Count) return null; k = keys[n]; } return await Key(k).ConfigureAwait(false); }
    }

    public class Live
    {
        public string Id = Guid.NewGuid().ToString("N").Substring(0, 8), Dir, UA, Ref, Err; public CancellationTokenSource Cts = new CancellationTokenSource();
        public double KeepSec = Keep; static double Keep { get { try { return double.Parse(File.ReadAllText(Path.Combine(App.Data, "keep"))); } catch { return 40 * 60; } } }   // ملف keep للتجربة بس
        public long KeepBytes = 1500L * 1024 * 1024; public Track V, A; public readonly HttpClient Http = Net.Session(); string codecs = "", bw = "3000000", src; bool master; int maxH; List<Dictionary<string, string>> ladder = new List<Dictionary<string, string>>(); int rung, drops; DateTime moved = DateTime.UtcNow, noUp = DateTime.MinValue, renewed = DateTime.MinValue, fair = DateTime.MinValue; public int Height; public bool Own; /* رابط ضافه المستخدم: ممكن يكون مسجّل */ public volatile int Era; DateTime broke; Task saver, climb; DateTime savedAt; bool hopeless; /* شفنا كل الجودات وكلها واقفة */ int tries; readonly object ql = new object(); Task renewing;
        // جودات شفناها ميتة أو واقفة والباقي ماشي: ما نرجعلها ثلث ساعة، حتى لو انفتحت القناة من جديد
        static readonly Dictionary<string, DateTime> dull = new Dictionary<string, DateTime>(); readonly List<string> sick = new List<string>(); readonly HashSet<string> shy = new HashSet<string>(); Task doubt;
        static void Shun(string k) { lock (dull) { if (dull.Count > 500) dull.Clear(); dull[k] = DateTime.UtcNow; } }
        string Rung(Dictionary<string, string> v) { int n = 0; foreach (var x in ladder) if (x == v) break; else if (H(x) == H(v) && B(x) == B(v)) n++; return src + " " + H(v) + " " + B(v) + " " + n; }   // رابط الجودة نفسه يتبدل بكل فتحة عند هواي سيرفرات
        bool Dull(Dictionary<string, string> v) { DateTime t; lock (dull) return dull.TryGetValue(Rung(v), out t) && (DateTime.UtcNow - t).TotalMinutes < 20; }
        public void Proved(Track t) { if (t == V) lock (ql) { sick.ForEach(Shun); sick.Clear(); } }   // الجودة الثانية اشتغلت: العيب چان باللي قبلها مو بالنت
        static int H(Dictionary<string, string> v) { string r; int h; return v.TryGetValue("RESOLUTION", out r) && int.TryParse(r.Split('x').Last(), out h) ? h : 0; }
        static long B(Dictionary<string, string> v) { string r; long h; return v.TryGetValue("BANDWIDTH", out r) && long.TryParse(r, out h) ? h : 0; }
        public async Task<bool> Open(string url, string ua, string re, int max, string root)
        {
            UA = ua; Ref = re; Dir = Path.Combine(root, Id); Directory.CreateDirectory(Dir);
            try { long free = new DriveInfo(Path.GetPathRoot(Dir)).AvailableFreeSpace; KeepBytes = Math.Max(80L << 20, Math.Min(KeepBytes, (free - (2L << 30)) / 3)); } catch { }
            try
            {
                src = url; maxH = max; var g = await Net.Quick(Http, url, ua, re, 9000, 4 << 20, Cts.Token, true).ConfigureAwait(false); var p = Playlist.Parse(g.Text, g.Url); string au = null;
                if (p.Master)
                {
                    master = true; ladder = Fit(p); if (ladder.Count == 0) throw new InvalidDataException("empty");
                    // يبدي بأعلى جودة يتحملها النت حسب آخر قياس. أول مرة بالعمر: جودة وسط ويصعد بعد ثواني
                    double can = Net.Bps > 0 ? Net.Bps / 1.3 : 4.5e6; rung = ladder.FindIndex(v => B(v) <= can && !Dull(v)); if (rung < 0) rung = ladder.FindLastIndex(v => !Dull(v)); if (rung < 0) rung = ladder.Count - 1;
                    var c = ladder[rung]; url = c["URI"]; Height = H(c); bw = B(c).ToString(); if (c.ContainsKey("CODECS")) codecs = c["CODECS"]; au = Aud(p, c); if (au == url) au = null;
                }
                else url = g.Url;
                V = new Track(this, "v", url); if (au != null) A = new Track(this, "a", au); if (Net.Bps > 0 && ladder.Count > 0 && B(ladder[rung]) > 0) V.Speed = Math.Min(50, Net.Bps / B(ladder[rung]));
                var t1 = Task.Run(() => V.Run()); if (A != null) { var t2 = Task.Run(() => A.Run()); }
                var tw = Task.Run(() => Watch());
                return true;
            }
            catch (Exception e) { Err = e is NotSupportedException ? "drm" : e.GetType().Name; return false; }
        }
        // الدرجات اللي تنشاف: بلا صوت فقط، وبلا ترميز ما يعرفه المشغّل، من الأعلى للأخف
        List<Dictionary<string, string>> Fit(Playlist p)
        {
            var vs = Shown(p); var fit = vs.Where(v => H(v) <= maxH).ToList(); if (fit.Count == 0) fit = vs.OrderBy(H).Take(1).ToList(); return fit.OrderByDescending(B).ToList();
        }
        public static List<Dictionary<string, string>> Shown(Playlist p)
        {
            Func<Dictionary<string, string>, string, bool> has = (v, x) => v.ContainsKey("CODECS") && Regex.IsMatch(v["CODECS"], x); var vs = p.Variants;
            Action<Func<Dictionary<string, string>, bool>> keep = f => { var k = vs.Where(f).ToList(); if (k.Count > 0) vs = k; };
            keep(v => H(v) > 0 || !has(v, "mp4a|ac-3|ec-3|opus") || has(v, "avc|hvc|hev|mp4v")); keep(v => H(v) > 0 || has(v, "avc|hvc|hev|mp4v"));   // درجة بلا قياس وبلا ترميز = صوت بس
            keep(v => !has(v, "dvh|vp09|av01")); if (vs.Any(v => has(v, "avc1"))) keep(v => !has(v, "hvc1|hev1"));
            return vs.OrderByDescending(B).ToList();
        }
        static string Aud(Playlist p, Dictionary<string, string> c)
        {
            if (!c.ContainsKey("AUDIO")) return null; var a = p.Audio.Where(x => x.ContainsKey("GROUP-ID") && x["GROUP-ID"] == c["AUDIO"]).ToList();
            var pick = a.FirstOrDefault(x => x.ContainsKey("DEFAULT") && x["DEFAULT"] == "YES") ?? a.FirstOrDefault(); return pick == null || !pick.ContainsKey("URI") ? null : pick["URI"];
        }
        // روابط مؤقتة خلصت: نرجع للرابط الأصلي ونجيب غيرها، والتسجيل القديم يبقى بمكانه
        public Task Renew() { lock (ql) { if (renewing != null && !renewing.IsCompleted) return renewing; if ((DateTime.UtcNow - renewed).TotalSeconds < 8) return Task.FromResult(0); renewed = DateTime.UtcNow; return renewing = Task.Run(() => Again()); } }   // الصورة والصوت ينتظرون نفس التجديد
        async Task Again()
        {
            try
            {
                var g = await Net.Get(Http, src, UA, Ref, 0, 0, 9000, 4 << 20, Cts.Token).ConfigureAwait(false); if (!master) { V.Link(g.Url); return; }
                var p = Playlist.Parse(g.Text, g.Url); if (!p.Master) return; var l = Fit(p); if (l.Count == 0) return;
                lock (ql)
                {
                    long b = B(ladder[rung]); int r = l.FindIndex(v => B(v) <= b); if (r < 0) r = l.Count - 1;
                    ladder = l; rung = r; if (H(l[r]) != Height) { Height = H(l[r]); V.Switch(l[r]["URI"], false); } else V.Link(l[r]["URI"]); if (A != null) { string a = Aud(p, l[r]); if (a != null) A.Link(a); }
                }
            }
            catch { }
        }
        // انقطاع أو ترقيم جديد: الصوت والصورة ياخذون نفس الفاصل، مرة وحدة للاثنين
        public void Break() { lock (ql) if ((DateTime.UtcNow - broke).TotalSeconds > 20) { broke = DateTime.UtcNow; Era++; } }
        // جودة ميتة: إذا بدينا بيها نجرب الباقي قبل ما نترك الرابط، وإذا صعدنا إلها (climbed) نرجع للي قبلها
        public bool Swap(Track t, bool climbed, bool blind = false)
        {
            lock (ql)
            {
                if (blind && t == V && t.Window > 0 && ladder.Count > 1 && rung >= ladder.Count - 1)   // أخف جودة وبلا صورة: نرجع للي فوگها
                {
                    int u = rung - 1; while (u >= 0 && (Dull(ladder[u]) || sick.Contains(Rung(ladder[u])))) u--; if (u < 0) return false;
                    Shun(Rung(ladder[rung])); noUp = DateTime.UtcNow.AddSeconds(40); Go(u, true, -1); return true;
                }
                if (t != V || (t.Window <= 0 ? ++tries >= ladder.Count : !climbed || rung >= ladder.Count - 1)) return false;
                sick.Add(Rung(ladder[rung])); noUp = DateTime.UtcNow.AddSeconds(40); int r = (rung + 1) % ladder.Count; for (int i = 1; i < ladder.Count && (Dull(ladder[r]) || sick.Contains(Rung(ladder[r]))); i++) r = (r + 1) % ladder.Count; Go(r, true, -1); return true;
            }
        }
        // جودة اشتغلت وبعدها صارت تفشل: إذا هي ما تفتح والأخف منها تفتح فالعيب بيها مو بالنت، ننزل والتسجيل يبقى
        public void Doubt(Track t) { lock (ql) if (t == V && t.Window > 0 && rung < ladder.Count - 1 && (doubt == null || doubt.IsCompleted)) doubt = Yield(t, ladder[rung]["URI"], ladder[rung + 1]["URI"]); }
        async Task Yield(Track t, string me, string next)
        {
            var a = Catalog.See(me, UA, Ref, true); var b = Catalog.See(next, UA, Ref, true); await Task.WhenAll(a, b).ConfigureAwait(false);
            if (a.Result == null && b.Result != null) lock (ql) if (rung < ladder.Count && Track.Bare(ladder[rung]["URI"]) == Track.Bare(me)) Swap(t, true);
        }
        public bool Frozen { get { return A != null && A.Frozen || V.Frozen && (ladder.Count < 2 || hopeless); } }
        async Task<string> Peek(string u) { try { var p = Playlist.Parse((await Net.Get(Http, u, UA, Ref, 0, 0, 8000, 2 << 20, Cts.Token).ConfigureAwait(false)).Text, u); return p.Segs.Count > 0 ? p.Mark() : null; } catch (Exception) { return null; } }
        // جودة وحدة واقفة والباقي ماشي: إذا غيرها تحركت وبعد أربع ثواني هي بعدها واقفة، ننتقل لأعلى وحدة تتحرك ويتحملها النت.
        // القنوات اللي تنزّل قطعها دفعات تتحرك كل جوداتها سوية، فما تنخدع
        async Task Rescue()
        {
            string[] us; lock (ql) us = ladder.Select(v => v["URI"]).ToArray(); var a = await Task.WhenAll(us.Select(Peek)).ConfigureAwait(false); DateTime ran = DateTime.MaxValue; int gap = 2000;
            while (V.Overdue)
            {
                await Task.Delay(gap, Cts.Token).ConfigureAwait(false); if (!V.Overdue) return; gap = Math.Min(6000, gap + 500); var b = await Task.WhenAll(us.Select(Peek)).ConfigureAwait(false);
                lock (ql)
                {
                    if (!V.Overdue || us.Length != ladder.Count) return; var now = DateTime.UtcNow; var go = Enumerable.Range(0, us.Length).Where(i => i != rung && a[i] != null && b[i] != null && a[i] != b[i]).ToList();
                    if (go.Count > 0)
                    {
                        if (ran == DateTime.MaxValue) ran = now; if ((now - ran).TotalSeconds < 4 && !V.Frozen) continue;
                        Shun(Rung(ladder[rung])); noUp = now.AddSeconds(20); int r = go.FindIndex(i => B(ladder[i]) * 1.3 < Net.Bps); Go(r < 0 ? go[go.Count - 1] : go[r], true, -1); return;
                    }
                    if (V.Frozen) { hopeless = true; return; }
                }
            }
        }
        // بيها صورة؟ ننزّل بداية قطعة منها قبل ما نصعد إلها. 1 = نعم، 0 = ما نعرف، -1 = صوت بس
        async Task<int> Look(string u)
        {
            try
            {
                var g = await Net.Get(Http, u, UA, Ref, 0, 0, 8000, 2 << 20, Cts.Token).ConfigureAwait(false); var p = Playlist.Parse(g.Text, g.Url); double sum = 0; int n = p.Segs.Count, c = 0;
                for (int i = Math.Max(0, n - 5); i < n; i++)
                {
                    var s = p.Segs[i]; if (s.Key != null || s.Map >= 0) return 1;
                    foreach (int max in new[] { 300000, 0 }) { var d = (await Net.Get(Http, s.Url, UA, Ref, s.Off, s.Len, 12000, max, Cts.Token).ConfigureAwait(false)).Data; if (d.Length < 100) return 0; if (d[0] != 0x47 || Track.Lit(d)) return 1; if (d.Length < 300000) break; }
                    sum += s.Dur; if (Track.Blind(sum, ++c)) return -1;
                }
            }
            catch (Exception) { }
            return 0;
        }
        // ما نصعد لجودة أعلى إلا بعد ما نشوفها تتحرك وبيها صورة. بعض القنوات أعلى جودة بيها ميتة أو واقفة من أشهر
        async Task Climb(int r)
        {
            string u, k; long sent = V.Sent; lock (ql) { u = ladder[r]["URI"]; k = Rung(ladder[r]); } string a = await Peek(u).ConfigureAwait(false); if (a == null) { await Task.Delay(3000, Cts.Token).ConfigureAwait(false); a = await Peek(u).ConfigureAwait(false); } string b = a;
            for (int i = 0; i < 16 && a != null && (b == null || b == a); i++) { await Task.Delay(3000, Cts.Token).ConfigureAwait(false); b = await Peek(u).ConfigureAwait(false); }
            int see = a == null || b == null || a == b ? 0 : await Look(u).ConfigureAwait(false);
            lock (ql) { if (Cts.IsCancellationRequested) return; if (see > 0) shy.Remove(k); if (see < 0) { Shun(k); noUp = DateTime.UtcNow.AddSeconds(20); } else if (see == 0 && a != null && b != null && a != b) { if (V.Sent > sent && !shy.Add(k)) Shun(k); /* مرتين وما بينت بيها صورة: نجرب اللي جواها */ noUp = DateTime.UtcNow.AddSeconds(20); } else if (a == null || b == null || a == b) { if (V.Sent > sent) Shun(k); /* النت مقطوع = ما نحكم عليها */ noUp = DateTime.UtcNow.AddSeconds(20); } else if (rung > r && r < ladder.Count && V.Speed > 1.5 && DateTime.UtcNow > noUp && Net.Bps > B(ladder[r]) * 1.5) Go(r, false, Net.Bps); }   // النت ممكن ضعف وإحنا ننتظر
        }
        // إذا النت أبطأ من القناة ينزل درجة بالجودة، وإذا يتحمل أكثر يصعد. كل ما ينزل ينتظر أطول قبل ما يجرب يصعد
        async Task Watch()
        {
            moved = DateTime.UtcNow;   // نحسب من أول ما بدا التنزيل، مو من ضغطة المستخدم
            while (!Cts.IsCancellationRequested)
            {
                try { await Task.Delay(1000, Cts.Token).ConfigureAwait(false); } catch (OperationCanceledException) { return; }
                try
                {
                if (ladder.Count > 1 && V.Overdue && (saver == null || saver.IsCompleted && (!hopeless || (DateTime.UtcNow - savedAt).TotalSeconds > 90))) { savedAt = DateTime.UtcNow; hopeless = false; saver = Rescue(); }
                Sample(); lock (ql)
                {
                if (ladder.Count < 2 || V.Overdue) continue; double s = (DateTime.UtcNow - moved).TotalSeconds, f = Flow(), need = V.Rate > 0 ? V.Rate : B(ladder[rung]); bool none = V.Window <= 0, low = f > 1e5 && f < need * .9; double left = none ? V.Left : -1;
                if (none && left > 5 && s > 3 && rung < ladder.Count - 1) Drop(f, V.Pace);   // القطعة اللي ننطرها باقيلها هواي: جودة أخف تفتح أسرع
                else if (rung < ladder.Count - 1 && (none ? low && (left < 0 || V.Helped) || s > 5 && (f < 0 ? rest > 1 : f < 1e5) && (DateTime.UtcNow - fair).TotalSeconds > 4.5 || s > 12 && left < 0 || s > 16 : s > 6 && (V.Speed < 1.15 || low))) Drop(f);
                else if (rung > 0 && !none && (climb == null || climb.IsCompleted) && V.Speed > 1.5 && s > 8 && DateTime.UtcNow > noUp) { int r = rung; for (int i = rung - 1; i >= 0 && Net.Bps > B(ladder[i]) * 1.5; i--) if (!Dull(ladder[i])) r = i; if (r < rung) climb = Climb(r); }
                }
                }
                catch (Exception) { }
            }
        }
        // شكد جاي ينزل فعلاً بآخر ثواني (بت بالثانية)، ويتحسب بس إذا التنزيل ما وقف ولا لحظة. -1 = ما ينعرف
        readonly Queue<KeyValuePair<DateTime, long>> flow = new Queue<KeyValuePair<DateTime, long>>();
        int rest;   // كم ثانية ورا بعض ما جاي تنزل قطعة
        void Sample() { lock (flow) { if (!V.Busy) { flow.Clear(); rest++; return; } rest = 0; flow.Enqueue(new KeyValuePair<DateTime, long>(DateTime.UtcNow, Interlocked.Read(ref Net.Total))); while (flow.Count > 7) flow.Dequeue(); } }
        public double Flow() { lock (flow) { if (flow.Count < 4) return -1; var a = flow.Peek(); return (Interlocked.Read(ref Net.Total) - a.Value) * 8 / Math.Max(1, (DateTime.UtcNow - a.Key).TotalSeconds); } }
        void Drop(double f, double can = 0) { if (V.Window > 0 && ladder.FindIndex(rung + 1, v => !Dull(v)) < 0) return; /* كل اللي جواها خربانة */ drops++; noUp = DateTime.UtcNow.AddSeconds(Math.Min(600, 45 * drops)); if (f > 1e5 && f < Net.Bps) Net.Measure(f); if (can <= 0) can = f > 1e5 ? f : Net.Bps; int r = rung + 1; if (can > 0) while (r < ladder.Count - 1 && B(ladder[r]) * 1.2 > can) r++; int q = ladder.FindIndex(r, v => !Dull(v)); Go(q < 0 ? r : q, true, can); }
        public void Anew() { lock (ql) { fair = DateTime.UtcNow; lock (flow) flow.Clear(); } }   // دخلوا المساعدين: السرعة قبلهم مو حكم على الجودة
        public double Need { get { lock (ql) return V.Rate > 0 ? V.Rate : ladder.Count > 0 ? B(ladder[rung]) : 0; } }   // شكد تحتاج القناة (بت بالثانية)
        void Go(int r, bool now, double can) { rung = r; moved = DateTime.UtcNow; lock (flow) flow.Clear(); V.Speed = can > 0 && B(ladder[r]) > 0 ? Math.Min(20, Math.Max(1.5, can / B(ladder[r]))) : 3; Height = H(ladder[r]); V.Switch(ladder[r]["URI"], now); }
        public void Lower() { double f = Flow(); lock (ql) if (!V.Quiet && (V.Speed < 1.6 || f >= 0 && f < (V.Rate > 0 ? V.Rate : B(ladder[rung])) * 1.1) /* النت هو السبب، مو المصدر */ && rung < ladder.Count - 1 && (DateTime.UtcNow - moved).TotalSeconds > 5) Drop(Flow()); }
        public string Master() { return "#EXTM3U\n" + (A != null ? "#EXT-X-MEDIA:TYPE=AUDIO,GROUP-ID=\"a\",NAME=\"a\",DEFAULT=YES,AUTOSELECT=YES,URI=\"a.m3u8\"\n" : "") + "#EXT-X-STREAM-INF:BANDWIDTH=" + bw + (codecs.Length > 0 && ladder.Count < 2 ? ",CODECS=\"" + codecs + "\"" : "") + (A != null ? ",AUDIO=\"a\"" : "") + "\nv.m3u8\n"; }
        public Task Off() { return Task.Run(() => { try { Cts.Cancel(); } catch { } }); }   // بخيط ثاني: على سيرفر معلّگ تاخذ ثواني
        public void Stop() { Off(); string d = Dir; Task.Run(async () => { await Task.Delay(300); Http.Dispose(); if (d == null) return; for (int i = 0; i < 6; i++) { await Task.Delay(700); try { if (Directory.Exists(d)) Directory.Delete(d, true); return; } catch { } } }); }
    }
}
