// EXT TV - Developed by EXT Ali
// التحديث: ينزل بالخلفية، لازم يكون موقّع بمفتاحنا (ECDSA P-256)، ينفك بمجلد جديد، ويشتغل بالفتحة الجاية. بلا مدير وبلا أسئلة.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace ExtTv
{
    public static class Updater
    {
        const string Format = "ext-tv/1", Feed = "https://github.com/EXTali/ext-tv/releases/latest/download/update.json";
        // المفتاح العام فقط. الخاص محفوظ عند المالك برّا المشروع
        const string X = "8oOnBRiLnBvvTbpnL0xkwROqNooRom/9YMGzJcIbPJQ=", Y = "sVFyBE+C4qHW79qGsgd89EdQscX04706zGOzJ5W4unI=";
        static int busy; public static bool Busy { get { return busy == 1; } }
        static string Msg(Dictionary<string, object> u) { return Format + "\n" + u["v"] + "\n" + u["url"] + "\n" + u["sha256"] + "\n" + u["size"]; }
        static CngKey Pub(string x, string y) { var b = new byte[72]; BitConverter.GetBytes(0x31534345).CopyTo(b, 0); BitConverter.GetBytes(32).CopyTo(b, 4); Convert.FromBase64String(x).CopyTo(b, 8); Convert.FromBase64String(y).CopyTo(b, 40); return CngKey.Import(b, CngKeyBlobFormat.EccPublicBlob); }
        static bool Verify(Dictionary<string, object> u) { try { return (((string)u["url"]).StartsWith("https://github.com/EXTali/ext-tv/") || FeedOverride != null) && Sane(u); } catch { return false; } }
        static bool Sane(Dictionary<string, object> u)
        {
            try { if (!Regex.IsMatch((string)u["v"], @"^\d{1,4}\.\d{1,4}(\.\d{1,4})?$") || Convert.ToInt64(u["size"]) > 80 << 20) return false;
                using (var k = Pub(X, Y)) using (var e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; return e.VerifyData(Encoding.UTF8.GetBytes(Msg(u)), Convert.FromBase64String((string)u["sig"])); } }
            catch { return false; }
        }
        // للتجربة على هذا الجهاز بس: ملف محلي يحل محل رابط GitHub (التوقيع يبقى إجباري)
        static string FeedOverride { get { try { string s = File.ReadAllText(Path.Combine(App.Data, "feed.txt")).Trim(); return s.StartsWith("http://127.0.0.1:") ? s : null; } catch { return null; } } }
        static string Sha(byte[] b) { using (var s = SHA256.Create()) return BitConverter.ToString(s.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
        // يرجع رقم النسخة الجاهزة للتشغيل بالفتحة الجاية، أو null
        public static async Task<string> Run(bool manual = false)
        {
            if (App.Root == App.Base || Interlocked.Exchange(ref busy, 1) == 1) return null;
            try
            {
                var cur = new Version(App.Version); var newest = Launcher.Dirs(App.Root).Where(d => !File.Exists(Path.Combine(d, "bad"))).Select(Launcher.V).DefaultIfEmpty(cur).Max();
                var g = await Net.Get(Net.Strict, FeedOverride ?? Feed, "EXT-TV", null, 0, 0, 15000, 65536, CancellationToken.None).ConfigureAwait(false);
                var u = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(g.Text); if (!Verify(u)) { App.Log("update: bad signature"); return newest > cur ? newest.ToString() : null; }
                var v = new Version((string)u["v"]); string dir = Path.Combine(App.Root, "app-" + v);
                if (v <= newest || File.Exists(Path.Combine(dir, "bad"))) return newest > cur ? newest.ToString() : null;
                var z = await Net.Get(Net.Strict, (string)u["url"], "EXT-TV", null, 0, 0, 1200000, (int)Convert.ToInt64(u["size"]) + 1, CancellationToken.None).ConfigureAwait(false);
                if (z.Data.Length != Convert.ToInt64(u["size"]) || Sha(z.Data) != (string)u["sha256"]) { App.Log("update: bad file"); return null; }
                string tmp = Path.Combine(App.Root, "new-" + v); if (Directory.Exists(tmp)) Directory.Delete(tmp, true); Extract(z.Data, tmp); if (!File.Exists(Path.Combine(tmp, "ExtTv.exe"))) return null;
                Swap(tmp, dir); App.Log("update ready " + v); return v.ToString();
            }
            finally { busy = 0; }
        }
        // مضاد الفيروسات يمسك الملفات الجديدة ثواني: نعيد المحاولة، والقديم ما ينمسح إلا بعد ما يستقر الجديد
        public static void Swap(string src, string dst)
        {
            string old = dst + ".old"; for (int i = 0; ; i++)
            {
                try { if (Directory.Exists(dst)) { if (Directory.Exists(old)) Directory.Delete(old, true); Directory.Move(dst, old); } Directory.Move(src, dst); break; }
                catch (Exception e) { if (!(e is IOException) && !(e is UnauthorizedAccessException) || i >= 24) { if (!Directory.Exists(dst) && Directory.Exists(old)) try { Directory.Move(old, dst); } catch { } throw; } Thread.Sleep(500); }
            }
            try { if (Directory.Exists(old)) Directory.Delete(old, true); } catch { }
        }
        public static void Extract(byte[] zip, string to)
        {
            string root = Path.GetFullPath(to) + "\\";
            using (var a = new ZipArchive(new MemoryStream(zip), ZipArchiveMode.Read)) foreach (var e in a.Entries)
                { string f = Path.GetFullPath(Path.Combine(root, e.FullName)); if (!f.StartsWith(root)) throw new InvalidDataException(); if (e.FullName.EndsWith("/")) continue; Directory.CreateDirectory(Path.GetDirectoryName(f)); using (var i = e.Open()) using (var o = File.Create(f)) { i.CopyTo(o); if (!e.FullName.StartsWith("ui/logos/")) o.Flush(true); } }   // مثبّتة على القرص قبل ما نبدّل المجلد
        }
        // --make-update keyBlobFile zip version url out.json
        public static void Make(string[] a)
        {
            var z = File.ReadAllBytes(a[2]); var u = new Dictionary<string, object> { { "format", Format }, { "v", a[3] }, { "url", a[4] }, { "sha256", Sha(z) }, { "size", (long)z.Length } };
            using (var k = CngKey.Import(Convert.FromBase64String(File.ReadAllText(a[1]).Trim()), CngKeyBlobFormat.EccPrivateBlob)) using (var e = new ECDsaCng(k)) { e.HashAlgorithm = CngAlgorithm.Sha256; u["sig"] = Convert.ToBase64String(e.SignData(Encoding.UTF8.GetBytes(Msg(u)))); }
            if (!Sane(u)) { try { File.Delete(a[5]); } catch { } Environment.ExitCode = 1; return; }   // رقم أو توقيع ما تقبله النسخ اللي عند الناس
            File.WriteAllText(a[5], new JavaScriptSerializer().Serialize(u));
        }
    }
}
