// EXT TV - Developed by EXT Ali
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ExtTv
{
    public static class App
    {
        public const string Name = "EXT TV", Dev = "EXT Ali", Aumid = "EXTAli.EXTTV";
        public static readonly string Version = ((AssemblyInformationalVersionAttribute)Attribute.GetCustomAttribute(typeof(App).Assembly, typeof(AssemblyInformationalVersionAttribute))).InformationalVersion;
        public static readonly string Exe = Application.ExecutablePath, Base = Path.GetDirectoryName(Exe);
        public static string Data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "EXT TV");
        public static string DevArgs = "";   // للتجربة فقط، ويه --data
        public static readonly int ShowMsg = Native.RegisterWindowMessage("EXTTV_SHOW");
        public static bool IsVersionDir { get { return Directory.Exists(Path.Combine(Base, "ui")); } }
        public static string Root { get { return IsVersionDir && Path.GetFileName(Base).StartsWith("app-") ? Path.GetDirectoryName(Base) : Base; } }
        public static void Log(string s) { try { string f = Path.Combine(Data, "log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 300000) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("MM-dd HH:mm:ss ") + s + "\r\n", Encoding.UTF8); } catch { } }

        // الكهرباء ممكن تنقطع بأي لحظة: نكتب جانبي، نثبّت على القرص، وبعدها نبدّل. القديم يبقى سليم لحد ما يكتمل الجديد
        public static void Save(string f, byte[] b, bool keep = false)
        {
            string n = f + ".new"; using (var s = new FileStream(n, FileMode.Create, FileAccess.Write)) { s.Write(b, 0, b.Length); s.Flush(true); }
            for (int i = 0; ; i++) try { if (File.Exists(f)) File.Replace(n, f, keep ? f + ".bak" : null); else File.Move(n, f); return; } catch (Exception) { if (i >= 5) throw; Thread.Sleep(80); }
        }
        public static void Save(string f, string s, bool keep = false) { Save(f, new UTF8Encoding(false).GetBytes(s), keep); }

        public static bool Alive;   // الواجهة طلعت
        static void Sorry() { if (!Alive) MessageBox.Show("ما گدرت الأداة تفتح. افتحها مرة ثانية، وإذا تكررت نزّل المثبّت من جديد.", Name); }
        [STAThread]
        static void Main(string[] a)
        {
            Native.SetCurrentProcessExplicitAppUserModelID(Aumid); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            int di = Array.IndexOf(a, "--data"); if (di >= 0) { Data = Path.GetFullPath(a[di + 1]); try { DevArgs = " " + File.ReadAllText(Path.Combine(Data, "dev")).Trim(); } catch { } }
            int wi = Array.IndexOf(a, "--wait"); if (wi >= 0) { try { Process.GetProcessById(int.Parse(a[wi + 1])).WaitForExit(60000); } catch { } a = a.Where((x, i) => i != wi && i != wi + 1).ToArray(); }   // إعادة تشغيل: ننتظر القديمة تنسد
            if (a.Length > 0 && a[0] == "--make-update") { Updater.Make(a); return; }
            if (a.Contains("--uninstall")) { Setup.Uninstall(a.Contains("--quiet")); return; }
            if (Setup.HasPayload) { Setup.Run(a); return; }
            string only = "EXTTV_" + (uint)Data.ToLowerInvariant().GetHashCode(); if (!IsVersionDir) { Launcher.Run(a, only); return; }
            Directory.CreateDirectory(Data); bool mine; var mx = new Mutex(true, only, out mine);
            if (!mine) { Native.PostMessage((IntPtr)0xffff, ShowMsg, IntPtr.Zero, IntPtr.Zero); return; }
            AppDomain.CurrentDomain.UnhandledException += (s, e) => { Log("crash " + e.ExceptionObject); Sorry(); };
            Application.ThreadException += (s, e) => { Log("ui " + e.Exception); if (!Alive) { Sorry(); Environment.Exit(1); } };   // خطأ عابر والأداة شغالة: نسجله ونكمل. قبل ما تطلع الواجهة: نوضح ونطلع، وبعد ثلاث مرات المشغّل يرجع للنسخة اللي قبلها
            TaskScheduler.UnobservedTaskException += (s, e) => e.SetObserved();
            if (!Runtime.Real && !Runtime.InstallWithWindow()) { Launcher.Forgive(); return; }
            Application.Run(new Main()); GC.KeepAlive(mx);
        }
    }

    // الملف الرئيسي يشغّل أحدث نسخة سليمة، وإذا نسخة جديدة طلعت خربانة يرجع للي قبلها لحاله
    public static class Launcher
    {
        public static Version V(string d) { Version v; return Version.TryParse(Path.GetFileName(d).Substring(4), out v) ? v : new Version(0, 0); }
        public static List<string> Dirs(string root) { return Directory.GetDirectories(root, "app-*").Where(d => File.Exists(Path.Combine(d, "ExtTv.exe"))).OrderByDescending(V).ToList(); }
        public static void Run(string[] a, string only)
        {
            var ds = Dirs(App.Base); Native.AllowSetForegroundWindow(-1); Mutex on; bool open = false; try { open = Mutex.TryOpenExisting(only, out on); if (open) on.Dispose(); } catch { }   // مفتوحة أصلاً: نطلّعها بس، بلا حساب
            var good = ds.Where(d => !File.Exists(Path.Combine(d, "bad"))).ToList(); int g = 0;
            foreach (var d in good.Concat(ds))
            {
                int n = 0; try { n = int.Parse(File.ReadAllText(Path.Combine(d, "try"))); } catch { }
                if (n >= 3 && g < good.Count - 1 && d == good[g]) { g++; try { File.WriteAllText(Path.Combine(d, "bad"), "1"); } catch { } continue; }
                string exe = Path.Combine(d, "ExtTv.exe"); if (!open) try { File.WriteAllText(Path.Combine(d, "try"), (n + 1).ToString()); } catch { }
                try { Process.Start(new ProcessStartInfo(exe, string.Join(" ", a.Select(x => "\"" + x + "\""))) { UseShellExecute = false }); return; }
                catch (System.ComponentModel.Win32Exception e) { if (ds.Count > 1 && new[] { 11, 193, 216, 1392 }.Contains(e.NativeErrorCode)) try { File.Delete(exe); } catch { } }   // ملف تنفيذي خربان (كهرباء انقطعت بنص التحديث): نشيله حتى التحديث ينزل من جديد
                catch { }
            }
            MessageBox.Show("ملفات EXT TV ناقصة. نزّل المثبّت مرة ثانية.", App.Name);
        }
        static string Try { get { return Path.Combine(App.Base, "try"); } }
        public static void Forgive() { try { File.Delete(Try); } catch { } }
        // النسخة اشتغلت زين: امسح العدّاد والنسخ القديمة، وحدّث المشغّل الخارجي حتى هو هم ياخذ التصليحات
        static bool well; public static void Healthy()
        {
            if (well) return; well = true; Forgive();
            if (App.Root == App.Base) return;
            var old = Dirs(App.Root).Where(d => V(d) < V(App.Base)).ToList(); var sick = old.Where(d => File.Exists(Path.Combine(d, "bad"))).ToList();   // تبقى نسخة وحدة سليمة للطوارئ
            foreach (var d in sick.Concat(old.Except(sick).Skip(1))) try { Directory.Delete(d, true); } catch { }
            try
            {
                string main = Path.Combine(App.Root, "EXT TV.exe"); Version was; if (!File.Exists(main) || Version.TryParse(FileVersionInfo.GetVersionInfo(main).ProductVersion, out was) && was >= new Version(App.Version)) return;
                App.Save(main + ".config", File.ReadAllBytes(App.Exe + ".config")); App.Save(main, File.ReadAllBytes(App.Exe)); Setup.Mark(App.Version); App.Log("launcher " + App.Version);
            }
            catch (Exception e) { App.Log("launcher " + e.Message); }
        }
    }

    public static class Native
    {
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr h, int i);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr h, int i, int v);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, int f);
        [DllImport("user32.dll")] public static extern int GetSystemMetrics(int i);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
        [DllImport("user32.dll")] static extern int GetSystemMetricsForDpi(int i, uint dpi);
        [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
        public static double Scale(IntPtr h) { try { uint d = GetDpiForWindow(h); return d > 0 ? d / 96.0 : 1; } catch (EntryPointNotFoundException) { return 1; } }
        public static int Metric(IntPtr h, int i) { try { return GetSystemMetricsForDpi(i, GetDpiForWindow(h)); } catch (EntryPointNotFoundException) { return GetSystemMetrics(i); } }
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern bool AllowSetForegroundWindow(int pid);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [StructLayout(LayoutKind.Sequential)] public struct MARGINS { public int l, r, t, b; }
        [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SetCurrentProcessExplicitAppUserModelID(string s);
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l, t, r, b; }
        [StructLayout(LayoutKind.Sequential, Pack = 4)] public struct PKEY { public Guid g; public int id; }
        [StructLayout(LayoutKind.Sequential)] public struct PV { public short vt; short a, b, c; public IntPtr p; IntPtr q; }
        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IPropertyStore { int GetCount(out int c); int GetAt(int i, out PKEY k); int GetValue(ref PKEY k, out PV v); int SetValue(ref PKEY k, ref PV v); int Commit(); }
        [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid g, out IPropertyStore s);
        [StructLayout(LayoutKind.Sequential)] struct ABD { public int cb; public IntPtr h; public int msg, edge; public RECT r; public IntPtr l; }
        [DllImport("shell32.dll")] static extern IntPtr SHAppBarMessage(int m, ref ABD d);
        // حافة شريط المهام المخفي تلقائياً على هاي الشاشة (0 يسار، 1 فوق، 2 يمين، 3 جوّه)، أو -1 إذا مو مخفي
        public static int HideEdge(RECT mon) { try { var d = new ABD(); d.cb = Marshal.SizeOf(d); if (((int)SHAppBarMessage(4, ref d) & 1) == 0) return -1; var s = Screen.PrimaryScreen.Bounds; foreach (var r in new[] { mon, new RECT { l = s.Left, t = s.Top, r = s.Right, b = s.Bottom } }) for (int e = 0; e < 4; e++) { d.edge = e; d.r = r; if (SHAppBarMessage(11, ref d) != IntPtr.Zero) return e; } return 3; } catch { } return -1; }   // الشاشات الثانية ويندوز ما يجاوب عنها: نفس حافة الرئيسية

        public static void Put(IPropertyStore s, int id, string x) { var k = new PKEY { g = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), id = id }; var v = new PV { vt = 31, p = Marshal.StringToCoTaskMemUni(x) }; s.SetValue(ref k, ref v); Marshal.FreeCoTaskMem(v.p); }
        // حتى تثبيت الأداة بشريط المهام يبقى صحيح بعد كل تحديث
        public static void Relaunch(IntPtr h, string exe)
        {
            try
            {
                var g = new Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"); IPropertyStore s; if (SHGetPropertyStoreForWindow(h, ref g, out s) != 0) return;
                foreach (var kv in new[] { Tuple.Create(5, App.Aumid), Tuple.Create(2, "\"" + exe + "\""), Tuple.Create(4, App.Name), Tuple.Create(3, exe + ",0") }) Put(s, kv.Item1, kv.Item2);
            }
            catch { }
        }
    }

    public class Main : Form
    {
        readonly WebView2 web = new WebView2(); Server srv; string mode = "normal"; Rectangle back; bool wasMax, plainDrag; int style; readonly DateTime born = DateTime.UtcNow; double Sc { get { return IsHandleCreated ? Native.Scale(Handle) : 1; } } int Edge { get { return (int)Math.Round(5 * Sc); } } readonly System.Windows.Forms.Timer slow = new System.Windows.Forms.Timer();
        public Main()
        {
            Text = App.Name; BackColor = Color.FromArgb(6, 14, 32); StartPosition = FormStartPosition.Manual; try { Icon = Icon.ExtractAssociatedIcon(App.Exe); } catch { }
            var wa = Screen.PrimaryScreen.WorkingArea; Bounds = new Rectangle(wa.X + wa.Width / 12, wa.Y + wa.Height / 14, wa.Width * 10 / 12, wa.Height * 12 / 14);
            try { var p = File.ReadAllText(Path.Combine(App.Data, "window.txt")).Split(','); var r = new Rectangle(int.Parse(p[0]), int.Parse(p[1]), int.Parse(p[2]), int.Parse(p[3])); if (Screen.AllScreens.Any(s => { var k = Rectangle.Intersect(s.WorkingArea, new Rectangle(r.X, r.Y, r.Width, 60)); return k.Width > 300 && k.Height > 30; })) Bounds = r; if (p[4] == "1") WindowState = FormWindowState.Maximized; } catch { WindowState = FormWindowState.Maximized; }
            web.DefaultBackgroundColor = BackColor; Controls.Add(web); Fit(); Load += async (s, e) => await Boot(); Shown += (s, e) => { Activate(); Native.SetForegroundWindow(Handle); web.Focus(); }; FormClosing += (s, e) => { SaveBounds(); if (srv != null) { if (srv.UiReady) Launcher.Healthy(); srv.Stop(); } };
            slow.Interval = 25000; slow.Tick += (s, e) => { slow.Stop(); if (srv != null && srv.UiReady) Launcher.Healthy(); }; slow.Start();
        }
        // النافذة المكبّرة تنتقل بين الشاشات (Win+Shift+سهم) ومكانها الأصلي يبقى على الشاشة القديمة: ناخذ مكان على شاشتها الحالية
        static Rectangle Here(Rectangle r, Screen s) { if (s.Bounds.Contains(r.X + r.Width / 2, r.Y + r.Height / 2)) return r; var w = s.WorkingArea; return new Rectangle(w.X + w.Width / 12, w.Y + w.Height / 14, Math.Min(r.Width, w.Width * 10 / 12), Math.Min(r.Height, w.Height * 12 / 14)); }
        void SaveBounds() { try { var r = mode != "normal" ? back : WindowState == FormWindowState.Normal ? Bounds : RestoreBounds; bool mx = mode != "normal" ? wasMax : WindowState == FormWindowState.Maximized; if (mx && mode != "mini" && WindowState != FormWindowState.Minimized) r = Here(r, Screen.FromControl(this)); File.WriteAllText(Path.Combine(App.Data, "window.txt"), r.X + "," + r.Y + "," + r.Width + "," + r.Height + "," + (mx ? 1 : 0)); } catch { } }
        async Task Boot()
        {
            Native.Relaunch(Handle, Path.Combine(App.Root, App.Root == App.Base ? "ExtTv.exe" : "EXT TV.exe"));
            try
            {
                srv = new Server(this); srv.Start();
                var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(App.Data, "engine"), new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required --disable-features=CalculateNativeWinOcclusion" + App.DevArgs));
                await web.EnsureCoreWebView2Async(env); var c = web.CoreWebView2; var s = c.Settings;
                s.AreDefaultContextMenusEnabled = true; s.AreDevToolsEnabled = File.Exists(Path.Combine(App.Data, "dev")); s.IsStatusBarEnabled = false; s.IsZoomControlEnabled = false;
                // محرك عرض قديم ما يعرف بعضها: نتخطاها بدل ما توقف الأداة
                foreach (var f in new Action[] { () => s.AreBrowserAcceleratorKeysEnabled = false, () => s.IsPinchZoomEnabled = false, () => s.IsSwipeNavigationEnabled = false, () => s.IsGeneralAutofillEnabled = false, () => s.IsPasswordAutosaveEnabled = false }) try { f(); } catch { }
                try { s.IsNonClientRegionSupportEnabled = true; } catch { plainDrag = true; }
                c.NavigationStarting += (o, e) => { if (!e.Uri.StartsWith(srv.Url)) e.Cancel = true; }; c.NewWindowRequested += (o, e) => e.Handled = true; c.PermissionRequested += (o, e) => { e.State = CoreWebView2PermissionState.Deny; }; try { c.DownloadStarting += (o, e) => e.Cancel = true; } catch { }
                c.ProcessFailed += (o, e) => { App.Log("engine " + e.ProcessFailedKind); if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.RenderProcessExited) try { c.Reload(); } catch { } else if (e.ProcessFailedKind == CoreWebView2ProcessFailedKind.BrowserProcessExited) BeginInvoke((Action)(() => { if ((DateTime.UtcNow - born).TotalSeconds > 40) Msg("restart"); else { MessageBox.Show("توقف محرك العرض. افتح الأداة مرة ثانية.", App.Name); Close(); } })); };
                c.WebMessageReceived += (o, e) => { try { Msg(e.TryGetWebMessageAsString()); } catch (Exception x) { App.Log("msg " + x.Message); } };
                c.Navigate(srv.Url + "ui/index.html");
            }
            catch (Exception e) { bool eng = e.GetType().Name == "WebView2RuntimeNotFoundException"; App.Log("boot " + e); if (eng) Launcher.Forgive(); /* نقص المحرك مو ذنب النسخة. أي عطل ثاني يبقى محسوب عليها */ MessageBox.Show(eng ? "محرك العرض من مايكروسوفت (WebView2) ناقص بهذا الجهاز. ثبّته من موقع مايكروسوفت وافتح الأداة مرة ثانية." : "ما گدر يشتغل: " + e.Message, App.Name); Close(); }
        }
        public void Tell(string json) { try { BeginInvoke((Action)(() => { try { web.CoreWebView2.PostWebMessageAsJson(json); } catch { } })); } catch { } }
        void Msg(string m)
        {
            if (m == "min") WindowState = FormWindowState.Minimized;
            else if (m == "max" && mode == "normal") WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
            else if (m == "close") Close();
            else if (m == "awake" || m == "rest") Native.SetThreadExecutionState(m == "awake" ? 0x80000003u : 0x80000000u);   // الشاشة ما تنطفي والقناة شغالة
            else if (m == "full" || m == "mini" || m == "normal") SetMode(m);
            else if (m == "drag" && (mode == "mini" || mode == "normal" && plainDrag)) { Native.ReleaseCapture(); Native.PostMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); }
            else if (m == "ready") { srv.UiReady = App.Alive = true; if (plainDrag) Tell("{\"t\":\"drag\"}"); }
            else if (m == "restart") { SaveBounds(); try { bool one = App.Root == App.Base; Process.Start(new ProcessStartInfo(Path.Combine(App.Root, one ? "ExtTv.exe" : "EXT TV.exe"), "--wait " + Process.GetCurrentProcess().Id + (App.DevArgs.Length > 0 ? " --data \"" + App.Data + "\"" : "")) { UseShellExecute = false }); } catch (Exception e) { App.Log("restart " + e.Message); } Close(); }
        }
        void Limits() { var wa = Screen.FromControl(this).WorkingArea; double k = Sc; MinimumSize = mode == "mini" ? new Size((int)(300 * k), (int)(170 * k)) : new Size((int)Math.Min(900 * k, wa.Width * .8), (int)Math.Min(560 * k, wa.Height * .8)); }
        void SetMode(string m)
        {
            if (m == mode) return; bool full = mode == "full"; if (mode == "normal") { wasMax = WindowState == FormWindowState.Maximized; back = WindowState == FormWindowState.Normal ? Bounds : wasMax ? Here(RestoreBounds, Screen.FromControl(this)) : RestoreBounds; style = Native.GetWindowLong(Handle, -16); }
            var scr = Screen.FromControl(this); mode = m; TopMost = m == "mini"; int cr = m == "full" ? 1 : 2; Native.DwmSetWindowAttribute(Handle, 33, ref cr, 4); if (WindowState != FormWindowState.Normal) WindowState = FormWindowState.Normal;
            if (m == "full") { Native.SetWindowLong(Handle, -16, style & ~(0x00C00000 | 0x00040000 | 0x00010000 | 0x01000000)); var b = scr.Bounds; Native.SetWindowPos(Handle, IntPtr.Zero, b.X, b.Y, b.Width, b.Height, 0x0020); }
            else
            {
                if (m == "normal" && full && wasMax) back = Here(back, scr);
                Native.SetWindowLong(Handle, -16, style & ~(m == "mini" ? 0x01010000 : 0x01000000)); MinimumSize = Size.Empty; double k = Sc;   // المصغّرة ما تتكبر بالغلط لما تنسحب لحافة الشاشة
                var wa = scr.WorkingArea; int mw = (int)(480 * k), mh = (int)(270 * k), gap = (int)(20 * k);
                var b = m == "mini" ? new Rectangle(wa.Right - mw - gap, wa.Bottom - mh - gap, mw, mh) : back; Native.SetWindowPos(Handle, m == "mini" ? (IntPtr)(-1) : (IntPtr)(-2), b.X, b.Y, b.Width, b.Height, 0x0020); Limits();
                if (m == "normal" && wasMax) WindowState = FormWindowState.Maximized;
            }
            Fit(); Tell("{\"t\":\"mode\",\"v\":\"" + m + "\"}");
        }
        void Fit() { int e = mode == "full" || WindowState == FormWindowState.Maximized ? 0 : Edge; web.Bounds = new Rectangle(e, e == 0 ? 0 : 1, Math.Max(10, ClientSize.Width - 2 * e), Math.Max(10, ClientSize.Height - e - (e == 0 ? 0 : 1))); }
        FormWindowState lastWs; protected override void OnResize(EventArgs e) { base.OnResize(e); Fit(); if (WindowState != lastWs) { lastWs = WindowState; if (srv != null) Tell("{\"t\":\"max\",\"v\":" + (WindowState == FormWindowState.Maximized ? "true" : "false") + "}"); } }
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e); int on = 1, round = 2, col = 0x00402010; Native.DwmSetWindowAttribute(Handle, 20, ref on, 4); Native.DwmSetWindowAttribute(Handle, 33, ref round, 4); Native.DwmSetWindowAttribute(Handle, 34, ref col, 4);
            Limits(); var m = new Native.MARGINS { b = 1 }; Native.DwmExtendFrameIntoClientArea(Handle, ref m); Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x27);
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == App.ShowMsg) { if (WindowState == FormWindowState.Minimized) Native.ShowWindow(Handle, 9); Activate(); Native.SetForegroundWindow(Handle); return; }
            if (m.Msg == 0x83 && m.WParam != IntPtr.Zero && mode != "full")   // نافذة بلا إطار ويندوز، بس تبقى تتحرك وتلزگ بالحواف
            {
                if (WindowState == FormWindowState.Maximized || (Native.GetWindowLong(Handle, -16) & 0x01000000) != 0) { var r = (Native.RECT)Marshal.PtrToStructure(m.LParam, typeof(Native.RECT)); int f = Native.Metric(Handle, 32) + Native.Metric(Handle, 92), g = Native.Metric(Handle, 33) + Native.Metric(Handle, 92); r.l += f; r.r -= f; r.t += g; r.b -= g; var sb = Screen.FromRectangle(Rectangle.FromLTRB(r.l, r.t, r.r, r.b)).Bounds; int he = Native.HideEdge(new Native.RECT { l = sb.Left, t = sb.Top, r = sb.Right, b = sb.Bottom }); if (he == 0) r.l += 2; else if (he == 1) r.t += 2; else if (he == 2) r.r -= 2; else if (he == 3) r.b -= 2; Marshal.StructureToPtr(r, m.LParam, false); }
                m.Result = IntPtr.Zero; return;
            }
            if (m.Msg == 0x84 && mode != "full" && WindowState == FormWindowState.Normal)
            {
                int v = unchecked((int)m.LParam.ToInt64()); /* شاشة فوق الرئيسية ترجع رقم أكبر من int */ var p = PointToClient(new Point((short)(v & 0xffff), (short)(v >> 16))); int e = Edge + 3; bool l = p.X < e, r = p.X >= ClientSize.Width - e, t = p.Y < e, b = p.Y >= ClientSize.Height - e;
                m.Result = (IntPtr)(t ? l ? 13 : r ? 14 : 12 : b ? l ? 16 : r ? 17 : 15 : l ? 10 : r ? 11 : 1); return;
            }
            base.WndProc(ref m); if (m.Msg == 0x02E0) { Limits(); Fit(); }   // انتقلت لشاشة تكبيرها مختلف
        }
    }

    // سيرفر داخلي على نفس الجهاز بس (127.0.0.1) وبمفتاح عشوائي كل مرة
    public class Server
    {
        readonly Main win; HttpListener http; public string Url; public bool UiReady; readonly string ui = Path.GetFullPath(Path.Combine(App.Base, "ui")), buf = Path.Combine(App.Data, "buffer"); Catalog cat; Live live; readonly JavaScriptSerializer js = new JavaScriptSerializer { MaxJsonLength = int.MaxValue }; readonly SemaphoreSlim one = new SemaphoreSlim(1); public string Update = ""; Live opening; int playT, stopT = -1; bool closed; readonly object stl = new object(), tl = new object(); static string SpeedFile { get { return Path.Combine(App.Data, "speed.txt"); } }
        public Server(Main w) { win = w; }
        public void Start()
        {
            try { if (Directory.Exists(buf)) Directory.Delete(buf, true); } catch { } Directory.CreateDirectory(buf); cat = new Catalog(ui, App.Data); cat.Busy = () => { var o = opening; return live != null || o != null && !o.Cts.IsCancellationRequested; }; try { Net.Bps = double.Parse(File.ReadAllText(SpeedFile), System.Globalization.CultureInfo.InvariantCulture); } catch { } var rnd = new Random();
            for (int i = 0; ; i++) { try { int port = rnd.Next(20000, 60000); Url = (i < 6 ? "http://127.0.0.1:" : "http://localhost:") + port + "/" + Guid.NewGuid().ToString("N") + "/"; http = new HttpListener(); http.Prefixes.Add(Url); http.IgnoreWriteExceptions = true; http.Start(); break; } catch (HttpListenerException) { if (i > 8) throw; } }
            Task.Run(() => Loop()); Task.Run(() => Care()); Task.Run(() => Fresh());
        }
        public void Stop() { closed = true; try { http.Stop(); } catch { } Task.WaitAll(new[] { opening, live }.Where(l => l != null).Select(l => l.Off()).ToArray(), 400); try { if (Net.Bps > 0) File.WriteAllText(SpeedFile, Net.Bps.ToString("0", System.Globalization.CultureInfo.InvariantCulture)); } catch { } try { Directory.Delete(buf, true); } catch { } }
        async Task Loop()
        {
            while (!closed && http.IsListening)
            {
                HttpListenerContext c = null; try { c = await http.GetContextAsync().ConfigureAwait(false); } catch { }
                if (c == null) { await Task.Delay(40).ConfigureAwait(false); continue; }   // طلب واحد خرب ما يوقف السيرفر كله
                var x = c; var t = Task.Run(() => Serve(x));
            }
        }
        // نسخة أحدث من الأداة: لحالها وما تنتظر شي، حتى التصليح يوصل للكل حتى لو صار خلل بغير مكان
        async Task Fresh()
        {
            await Task.Delay(2500);
            while (http.IsListening)
            {
                try { string v = await Updater.Run(); if (v != null && v != Update) { Update = v; win.Tell("{\"t\":\"update\",\"v\":\"" + v + "\"}"); } } catch (Exception e) { App.Log("update " + e.Message); }
                await Task.Delay(TimeSpan.FromHours(2));
            }
        }
        // صيانة ذاتية: جدول أحدث، وفحص القنوات كل يوم
        async Task Care()
        {
            await Task.Delay(4000);
            while (http.IsListening)
            {
                try { if (await cat.Refresh()) win.Tell("{\"t\":\"catalog\"}"); if ((DateTime.UtcNow - cat.CheckedAt).TotalHours > 20) { await cat.Check(40, false); win.Tell("{\"t\":\"catalog\"}"); } } catch (Exception e) { App.Log("care " + e.Message); }
                await Task.Delay(TimeSpan.FromHours(4));
            }
        }
        static readonly Dictionary<string, string> Mime = new Dictionary<string, string> { { ".html", "text/html; charset=utf-8" }, { ".css", "text/css; charset=utf-8" }, { ".js", "text/javascript; charset=utf-8" }, { ".json", "application/json; charset=utf-8" }, { ".webp", "image/webp" }, { ".png", "image/png" }, { ".svg", "image/svg+xml" }, { ".ttf", "font/ttf" }, { ".m3u8", "application/vnd.apple.mpegurl" }, { ".ts", "video/mp2t" }, { ".m4s", "video/mp4" }, { ".mp4", "video/mp4" } };
        async Task Send(HttpListenerContext c, byte[] b, string ext, int code) { var r = c.Response; r.StatusCode = code; string m; r.ContentType = Mime.TryGetValue(ext, out m) ? m : "application/octet-stream"; r.ContentLength64 = b.Length; await r.OutputStream.WriteAsync(b, 0, b.Length).ConfigureAwait(false); r.Close(); }
        Task Json(HttpListenerContext c, object o) { c.Response.Headers["Cache-Control"] = "no-store"; return Send(c, Encoding.UTF8.GetBytes(o as string ?? js.Serialize(o)), ".json", 200); }
        async Task SendFile(HttpListenerContext c, string f, string cache)
        {
            if (f == null || !File.Exists(f)) { await Send(c, new byte[0], "", 404); return; }
            c.Response.Headers["Cache-Control"] = cache; string m; c.Response.ContentType = Mime.TryGetValue(Path.GetExtension(c.Request.Url.AbsolutePath), out m) ? m : "application/octet-stream";
            using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 65536, true)) { c.Response.ContentLength64 = s.Length; await s.CopyToAsync(c.Response.OutputStream).ConfigureAwait(false); }
            c.Response.Close();
        }
        async Task Serve(HttpListenerContext c)
        {
            string p = c.Request.Url.AbsolutePath; p = p.Length > 34 ? p.Substring(34) : "";
            try
            {
                string body = ""; if (c.Request.HasEntityBody) using (var r = new StreamReader(c.Request.InputStream, Encoding.UTF8)) body = await r.ReadToEndAsync();
                if (p.StartsWith("ui/"))
                {
                    string f = Path.GetFullPath(Path.Combine(ui, Uri.UnescapeDataString(p.Substring(3)))); if (!f.StartsWith(ui + "\\", StringComparison.OrdinalIgnoreCase)) { await Send(c, new byte[0], "", 403); return; }
                    if (p.StartsWith("ui/logos/") && !File.Exists(f)) f = await Logo(Path.GetFileName(f)); await SendFile(c, f, p.StartsWith("ui/logos/") ? "max-age=86400" : "no-store"); return;
                }
                if (p.StartsWith("live/")) { await LiveReq(c, p.Substring(5)); return; }
                Dictionary<string, object> q = body.StartsWith("{") ? js.Deserialize<Dictionary<string, object>>(body) : new Dictionary<string, object>(); Func<string, string> S = k => { object o; return q.TryGetValue(k, out o) && o != null ? o.ToString() : null; };
                string st = Path.Combine(App.Data, "state.json");
                switch (p)
                {
                    case "api/boot": int boot; { Live was; lock (tl) { boot = stopT = Math.Max(stopT, playT); was = opening; opening = null; } if (was != null) was.Off(); await one.WaitAsync(); try { bool last; lock (tl) last = playT <= boot; if (last) { if (live != null) live.Stop(); live = null; } } finally { one.Release(); } } string s = "null"; foreach (var f in new[] { st, st + ".bak" }) try { string t = File.ReadAllText(f, Encoding.UTF8); if (js.DeserializeObject(t) is Dictionary<string, object>) { s = t; break; } } catch { } await Json(c, "{\"version\":\"" + App.Version + "\",\"tok\":" + boot + ",\"update\":\"" + Update + "\",\"state\":" + s + "}"); return;
                    case "api/catalog": await Json(c, cat.Text); return;
                    case "api/health": await Json(c, cat.HealthJson()); return;
                    case "api/state": if (body.Length < 12000000) { if (js.DeserializeObject(body) is Dictionary<string, object>) lock (stl) App.Save(st, body, true); } await Json(c, "{}"); return;
                    case "api/check": if (!cat.Checking) { cat.Begin(); var t = Task.Run(async () => { try { await cat.Refresh(); } catch (Exception) { } await cat.Check(60, true); win.Tell("{\"t\":\"catalog\"}"); }); } await Json(c, "{}"); return;
                    case "api/repair": { var f = await cat.Repair(S("id") ?? "", S("deep") != null); await Json(c, new { u = f, all = cat.UrlsOf(S("id")) }); return; }
                    case "api/quick": await Json(c, new { changed = await cat.Quick((S("ids") ?? "").Split('\n')) }); return;
                    case "api/good": cat.Good(S("id") ?? "", S("u") ?? ""); await Json(c, "{}"); return;   // القناة اشتغلت فعلاً: هذا أصدق من أي فحص
                    case "api/frozen": { var t = Catalog.Freeze(S("u"), S("ua"), S("ref")); await Json(c, "{}"); return; }   // المصدر واقف وإحنا نشوفها
                    case "api/net": await Json(c, new { ok = await Catalog.Online() }); return;
                    case "api/test": await Json(c, new { ok = Net.Web(S("u")) && await Catalog.See(S("u"), null, null, true) != null }); return;
                    case "api/import": { if (!Net.Web(S("u"))) break; var g = await Net.Get(Net.Media, S("u"), null, null, 0, 0, 30000, 5 << 20, CancellationToken.None); await Json(c, new { text = g.Text }); return; }
                    case "api/open": { string u = S("u"); bool ok = Net.Web(u) && u.StartsWith("https://") && cat.Sites.Contains(new Uri(u).Host); if (ok) Process.Start(new ProcessStartInfo(u) { UseShellExecute = true }); await Json(c, new { ok = ok }); return; }   // بس المواقع الرسمية اللي جت ويه الأداة
                    case "api/update": { string v = await Updater.Run(true); if (v != null) Update = v; await Json(c, new { v = v, now = App.Version, busy = v == null && Updater.Busy }); return; }
                    case "api/play":   // ضغطة جديدة تلغي اللي قبلها فوراً، حتى التنقل بين القنوات ما ينتظر قناة بطيئة
                        {
                            int max, n; if (!int.TryParse(S("max"), out max)) max = 1080; bool num = int.TryParse(S("t"), out n), late; var l = new Live { Own = S("mine") != null }; Live was = null;
                            lock (tl) { late = num && (n < playT || n <= stopT); if (!late) { if (num) playT = n; was = opening; opening = l; } } if (late) { l.Stop(); await Json(c, new { ok = false, old = true }); return; }   // طلب قديم وصل متأخر
                            if (was != null) was.Off(); string u = S("u"); bool ok = false;
                            await one.WaitAsync(); try { bool last; lock (tl) last = opening == l; if (last && live != null) { live.Stop(); live = null; } ok = last && Net.Web(u) && (l.Own || !Net.Local(u)); if (ok) { var mv = Catalog.Moving(u, S("ua"), S("ref")); await Task.WhenAny(mv, Task.Delay(8000, l.Cts.Token)); if (mv.IsCompleted && !mv.Result) { ok = false; l.Err = "frozen"; } } ok = ok && await l.Open(u, S("ua"), S("ref"), max, buf) && opening == l && !closed; if (ok) live = l; else l.Stop(); } finally { one.Release(); }
                            await Json(c, new { ok = ok, sid = l.Id, err = l.Err }); return;
                        }
                    case "api/stop":
                        {
                            int n; bool num = int.TryParse(S("t"), out n), old; Live was = null; lock (tl) { old = num && n < playT; if (!old) { if (num) stopT = Math.Max(stopT, n); was = opening; opening = null; } } if (old) { await Json(c, "{}"); return; }   // طلب إطفاء قديم وصل بعد قناة جديدة
                            if (was != null) was.Off(); await one.WaitAsync(); try { bool last; lock (tl) last = !num || playT <= n; if (last) { if (live != null) live.Stop(); live = null; } } finally { one.Release(); } await Json(c, "{}"); return;
                        }
                    case "api/lower": { var l = live; if (l != null) l.Lower(); await Json(c, "{}"); return; }
                    case "api/info": { var l = live; double fl = l == null ? -1 : l.Flow(); bool some = fl > 2e4; /* بيانات جاي تنزل فعلاً. سيرفر ميت ما ينزل منه شي مو نت ضعيف */ await Json(c, l == null ? (object)"{}" : new { h = l.Height, win = l.V.Window, speed = Math.Round(l.V.Speed, 2), weak = some && l.V.Speed < 1, far = Net.Known && Net.Bps > 2.5 * l.Need && l.Need > 0, net = Math.Round(Math.Max(1e5, !some ? Net.Bps : Net.Bps > 0 ? Math.Min(fl, Net.Bps) : fl) / 1e6, 1), mb = l.V.Bytes >> 20, quiet = l.V.Dry || l.A != null && l.A.Dry, near = l.V.Near || l.A != null && l.A.Near, turn = l.V.Turn, frozen = l.Frozen, err = l.V.Error ?? (l.A == null ? null : l.A.Error) }); return; }
                }
                await Send(c, new byte[0], "", 404);
            }
            catch (Exception e) { if (!(e is HttpListenerException) && !(e is ObjectDisposedException)) App.Log("serve " + p + " " + e.GetType().Name + " " + e.Message); try { c.Response.StatusCode = 500; } catch { } try { c.Response.Close(); } catch { try { c.Response.Abort(); } catch { } } }
        }
        async Task LiveReq(HttpListenerContext c, string p)
        {
            var x = p.Split('/'); var l = live; if (l == null || x.Length != 2 || x[0] != l.Id) { await Send(c, new byte[0], "", 410); return; }
            if (x[1] == "m.m3u8") { c.Response.Headers["Cache-Control"] = "no-store"; await Send(c, Encoding.UTF8.GetBytes(l.Master()), ".m3u8", 200); return; }
            if (x[1] == "v.m3u8" || x[1] == "a.m3u8") { var t = x[1][0] == 'v' ? l.V : l.A; string s = t == null ? null : await t.M3u8(); c.Response.Headers["Cache-Control"] = "no-store"; if (s == null) await Send(c, new byte[0], "", 404); else await Send(c, Encoding.UTF8.GetBytes(s), ".m3u8", 200); return; }
            var m = Regex.Match(x[1], @"^([va])-(seg|init|key)-(\d+)"); var k = m.Groups[1].Value == "v" ? l.V : l.A; if (!m.Success || k == null) { await Send(c, new byte[0], "", 404); return; }
            if (m.Groups[2].Value == "key") { await Send(c, await k.KeyOf(int.Parse(m.Groups[3].Value)) ?? new byte[0], "", 200); return; }
            await SendFile(c, k.FileOf(m.Groups[2].Value, long.Parse(m.Groups[3].Value)), "no-store");
        }
        async Task<string> Logo(string n)
        {
            if (!Regex.IsMatch(n, @"^[0-9a-f]{10}l?\.webp$")) return null; string d = Path.Combine(App.Data, "logos"), f = Path.Combine(d, n); if (File.Exists(f)) return f; Directory.CreateDirectory(d);
            foreach (var m in Catalog.Mirrors) try { var g = await Net.Get(Net.Strict, m + "logos/" + n, "EXT-TV", null, 0, 0, 8000, 1 << 20, CancellationToken.None); File.WriteAllBytes(f, g.Data); return f; } catch { }
            return null;
        }
    }
}
