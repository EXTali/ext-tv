// EXT TV - Developed by EXT Ali
// المثبّت: كبسة وحدة، بدون صلاحيات مدير. ينصب للمستخدم الحالي بس.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;
using WPath = System.Windows.Shapes.Path;
using Path = System.IO.Path;

namespace ExtTv
{
    // محرك العرض: موجود أصلاً بويندوز 11 وأغلب ويندوز 10. إذا ماكو ينزل من مايكروسوفت مباشرة
    public static class Runtime
    {
        const string Id = @"Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}", Link = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";
        public static bool Ready { get { foreach (var k in new[] { Tuple.Create(RegistryHive.LocalMachine, @"SOFTWARE\WOW6432Node\" + Id), Tuple.Create(RegistryHive.LocalMachine, @"SOFTWARE\" + Id), Tuple.Create(RegistryHive.CurrentUser, @"Software\" + Id) }) try { using (var b = RegistryKey.OpenBaseKey(k.Item1, RegistryView.Registry64)) using (var r = b.OpenSubKey(k.Item2)) { var v = r == null ? null : r.GetValue("pv") as string; if (!string.IsNullOrEmpty(v) && v != "0.0.0.0") return true; } } catch { } return false; } }
        // السجل ممكن يگول موجود وملفاته ممسوحة: داخل الأداة نسأل مكتبة مايكروسوفت نفسها
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)] static string Engine() { return Microsoft.Web.WebView2.Core.CoreWebView2Environment.GetAvailableBrowserVersionString(); }
        public static bool Real { get { try { return !string.IsNullOrEmpty(Engine()); } catch (Exception e) { return e.GetType().Name != "WebView2RuntimeNotFoundException" && Ready; } } }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct FI { public int cb; public string f; public IntPtr h, g; }
        [StructLayout(LayoutKind.Sequential)] struct TD { public int cb; public IntPtr a, b; public int ui, rev, ch; public IntPtr file; public int act; public IntPtr st; public IntPtr url; public int fl, ctx; }
        [DllImport("wintrust.dll")] static extern int WinVerifyTrust(IntPtr h, ref Guid g, ref TD d);
        static bool Signed(string f)
        {
            var fi = new FI { f = f }; fi.cb = Marshal.SizeOf(fi); IntPtr p = Marshal.AllocHGlobal(fi.cb); Marshal.StructureToPtr(fi, p, false); var d = new TD { ui = 2, ch = 1, file = p }; d.cb = Marshal.SizeOf(d); var g = new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
            try { return WinVerifyTrust((IntPtr)(-1), ref g, ref d) == 0 && ByMs(new System.Security.Cryptography.X509Certificates.X509Certificate2(System.Security.Cryptography.X509Certificates.X509Certificate.CreateFromSignedFile(f))); } catch { return false; } finally { Marshal.FreeHGlobal(p); }
        }
        static bool ByMs(System.Security.Cryptography.X509Certificates.X509Certificate2 c) { return c.GetNameInfo(System.Security.Cryptography.X509Certificates.X509NameType.SimpleName, false) == "Microsoft Corporation" && System.Text.RegularExpressions.Regex.IsMatch(c.Subject, "(^|, )O=Microsoft Corporation(,|$)"); }
        public static bool Install(Func<bool> has = null)
        {
            has = has ?? (() => Ready);
            string f = Path.Combine(Path.GetTempPath(), "exttv_engine_" + Guid.NewGuid().ToString("N").Substring(0, 6) + ".exe");
            try
            {
                for (int i = 0; ; i++) try { ServicePointManager.SecurityProtocol = i % 2 == 0 ? (SecurityProtocolType)0 : SecurityProtocolType.Tls12; using (var w = new WebClient()) w.DownloadFile(Link, f); break; } catch (Exception) { if (i >= 3) throw; Thread.Sleep(1500); }
                using (new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.Read)) {   // ما يتبدل بين الفحص والتشغيل
                if (!Signed(f)) return false;
                for (int n = 0; n < 3 && !has(); n++)
                {
                    int code = -1; using (var p = Process.Start(new ProcessStartInfo(f, "/silent /install") { UseShellExecute = false })) if (p.WaitForExit(2400000)) code = p.ExitCode; else try { p.Kill(); } catch { }
                    for (int i = 0, idle = 0; i < (code == 0 ? 120 : 5) && !has() && idle < 12; i++) { Thread.Sleep(1000); idle = Process.GetProcessesByName("MicrosoftEdgeUpdate").Length > 0 ? 0 : idle + 1; }   // مثبّت مايكروسوفت ممكن يسلّم الشغل لبرنامج ثاني ويطلع قبله
                    if (code == 0) break;
                } }
                return has();
            }
            catch (Exception e) { App.Log("webview2 " + e.Message); return false; }
            finally { try { File.Delete(f); } catch { } }
        }
        // المحرك انحذف بعد التثبيت: نجيبه ونوري المستخدم شنو جاي يصير
        public static bool InstallWithWindow()
        {
            bool ok = false, done = false; using (var f = new System.Windows.Forms.Form { Text = App.Name, ClientSize = new System.Drawing.Size(460, 120), FormBorderStyle = System.Windows.Forms.FormBorderStyle.FixedDialog, StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen, ControlBox = false, BackColor = System.Drawing.Color.FromArgb(11, 31, 82), ForeColor = System.Drawing.Color.White, RightToLeft = System.Windows.Forms.RightToLeft.Yes })
            {
                f.Controls.Add(new System.Windows.Forms.Label { Dock = System.Windows.Forms.DockStyle.Fill, TextAlign = System.Drawing.ContentAlignment.MiddleCenter, Font = new System.Drawing.Font("Segoe UI", 12), Text = "ينزل محرك العرض من مايكروسوفت. دقيقة وتنفتح الأداة." });
                f.FormClosing += (s, e) => { if (!done) e.Cancel = true; };   // Alt+F4 بنص التنزيل
                f.Shown += async (s, e) => { ok = await Task.Run(() => Install(() => Real)); done = true; f.Close(); }; f.ShowDialog();
            }
            if (!ok) System.Windows.Forms.MessageBox.Show("محتاج محرك العرض من مايكروسوفت (WebView2) وما گدر ينزل. تأكد من النت وافتح الأداة مرة ثانية.", App.Name); return ok;
        }
    }

    public static class Setup
    {
        static Stream Res(string n) { return typeof(Setup).Assembly.GetManifestResourceStream(n); }
        public static bool HasPayload { get { return typeof(Setup).Assembly.GetManifestResourceNames().Contains("payload.zip"); } }
        public static readonly string Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "EXT TV");
        const string Un = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\EXT TV";
        static string Desk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "EXT TV.lnk"); } }
        static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "EXT TV.lnk"); } }
        static byte[] Bytes(string n) { using (var s = Res(n)) { var m = new MemoryStream(); s.CopyTo(m); return m.ToArray(); } }
        static void CloseRunning(string dir) { for (int k = 0; k < 2; k++) foreach (var n in new[] { "EXT TV", "ExtTv" }) foreach (var p in Process.GetProcessesByName(n)) try { if (p.Id == Process.GetCurrentProcess().Id || !p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) continue; p.CloseMainWindow(); if (!p.WaitForExit(4000)) { p.Kill(); p.WaitForExit(4000); } } catch { } }
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        interface IShellLinkW
        {
            void GetPath(IntPtr f, int n, IntPtr d, int fl); void GetIDList(out IntPtr p); void SetIDList(IntPtr p); void GetDescription(IntPtr s, int n); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetWorkingDirectory(IntPtr s, int n); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string s); void GetArguments(IntPtr s, int n); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string s);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c); void GetIconLocation(IntPtr s, int n, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string s, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string s, int r); void Resolve(IntPtr h, int f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string s);
        }
        // حماية المجلدات بويندوز ممكن تمنع الكتابة على سطح المكتب: ما نوقف التثبيت عليها
        static bool Link(string lnk, string exe)
        {
            try
            {
                var o = new ShellLink(); var l = (IShellLinkW)o; l.SetPath(exe); l.SetWorkingDirectory(Path.GetDirectoryName(exe)); l.SetIconLocation(exe, 0); l.SetDescription("EXT TV - Developed by EXT Ali");
                try { var s = (Native.IPropertyStore)o; Native.Put(s, 5, App.Aumid); s.Commit(); } catch { }
                Directory.CreateDirectory(Path.GetDirectoryName(lnk)); ((System.Runtime.InteropServices.ComTypes.IPersistFile)o).Save(lnk, true); Marshal.FinalReleaseComObject(o); return File.Exists(lnk);
            }
            catch { return false; }
        }
        public static void Mark(string v) { using (var k = Registry.CurrentUser.OpenSubKey(Un, true)) if (k != null) k.SetValue("DisplayVersion", v); }
        public static bool OnDesk;
        public static void Install(string dir, bool shortcuts, Action<double, string> say)
        {
            say(.05, "أجهّز المكان"); string app = Path.Combine(dir, "app-" + App.Version), tmp = Path.Combine(dir, "new-" + App.Version);
            // المحرك أول شي: إذا ما نزل، الجهاز يبقى مثل ما كان بلا ملفات ناقصة
            say(.1, "أتأكد من محرك العرض"); if (!Runtime.Ready) { say(.3, "ينزل محرك العرض من مايكروسوفت، دقيقة"); if (!Runtime.Install()) throw new Exception("محرك العرض من مايكروسوفت ما گدر ينزل. تأكد من النت."); }
            say(.6, "أنقل الملفات"); Directory.CreateDirectory(dir); CloseRunning(dir); for (int i = 0; Directory.Exists(tmp); i++) try { Directory.Delete(tmp, true); } catch (Exception) { if (i >= 10) throw; Thread.Sleep(400); } Updater.Extract(Bytes("payload.zip"), tmp); Updater.Swap(tmp, app);
            foreach (var d in Launcher.Dirs(dir)) if (!string.Equals(d, app, StringComparison.OrdinalIgnoreCase)) for (int i = 0; ; i++) try { Directory.Delete(d, true); break; } catch (Exception) { if (i < 12) { Thread.Sleep(400); continue; } /* محرك العرض ومضاد الفيروسات يمسكون الملفات ثواني */ try { File.Delete(Path.Combine(d, "ExtTv.exe")); } catch { try { File.WriteAllText(Path.Combine(d, "bad"), "1"); } catch { } } break; }   // اللي نصّبه المستخدم بيده هو اللي يشتغل، حتى إذا بالجهاز نسخة أحدث وخربانة
            string main = Path.Combine(dir, "EXT TV.exe"); for (int i = 0; ; i++) try { App.Save(main + ".config", File.ReadAllBytes(Path.Combine(app, "ExtTv.exe.config"))); App.Save(main, File.ReadAllBytes(Path.Combine(app, "ExtTv.exe"))); break; } catch (Exception) { if (i >= 20) throw; Thread.Sleep(400); }
            if (shortcuts)
            {
                say(.9, "أسوي الاختصارات"); OnDesk = Link(Desk, main); Link(Menu, main);
                using (var k = Registry.CurrentUser.CreateSubKey(Un)) { k.SetValue("DisplayName", "EXT TV"); k.SetValue("DisplayVersion", App.Version); k.SetValue("Publisher", "EXT Ali"); k.SetValue("DisplayIcon", main + ",0"); k.SetValue("InstallLocation", dir); k.SetValue("UninstallString", "\"" + main + "\" --uninstall"); k.SetValue("QuietUninstallString", "\"" + main + "\" --uninstall --quiet"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1); k.SetValue("EstimatedSize", (int)(new DirectoryInfo(dir).GetFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) >> 10)); k.SetValue("URLInfoAbout", "https://github.com/EXTali/ext-tv"); }
            }
            say(1, "كملت");
        }
        public static void Uninstall(bool quiet)
        {
            if (!quiet && System.Windows.Forms.MessageBox.Show("تريد تحذف EXT TV من هذا الجهاز؟", App.Name, System.Windows.Forms.MessageBoxButtons.YesNo) != System.Windows.Forms.DialogResult.Yes) return;
            string dir = App.Root; if (!string.Equals(dir, Target, StringComparison.OrdinalIgnoreCase)) return;   // ما نمسح غير مجلدنا
            CloseRunning(dir); foreach (var l in new[] { Desk, Menu }) try { File.Delete(l); } catch { } try { Registry.CurrentUser.DeleteSubKey(Un, false); } catch { }
            foreach (var d in new[] { "engine", "buffer", "logos" }) for (int i = 0; i < 25; i++) try { string x = Path.Combine(App.Data, d); if (Directory.Exists(x)) Directory.Delete(x, true); break; } catch { Thread.Sleep(400); }   // محرك العرض يتأخر شوية بالإغلاق
            foreach (var f in new[] { "channels.json", "found.json", "health.json", "check.json" }) try { File.Delete(Path.Combine(App.Data, f)); } catch { }   // تنصيب جديد = جدول نظيف
            if (!quiet) System.Windows.Forms.MessageBox.Show("انحذفت الأداة. مفضلتك باقية إذا رجعت نصبتها.", App.Name);
            // المجلد ينمسح بعد ما نطلع، لأن هذا الملف نفسه بداخله. المسار بمتغير حتى أي اسم مستخدم يشتغل
            var c = new ProcessStartInfo("cmd.exe", "/d /c for /l %i in (1,1,15) do (ping -n 2 127.0.0.1 >nul & rmdir /s /q \"%EXTTV_DIR%\" 2>nul & if not exist \"%EXTTV_DIR%\" exit)") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() }; c.EnvironmentVariables["EXTTV_DIR"] = dir; Process.Start(c);
        }
        public static void Run(string[] a)
        {
            int i = Array.IndexOf(a, "--dir"); if (a.Contains("--silent")) { try { Install(i >= 0 ? Path.GetFullPath(a[i + 1]) : Target, i < 0, (p, t) => { }); } catch (Exception e) { Console.Error.WriteLine(e); Environment.ExitCode = 1; } return; }
            new Application().Run(new Win());
        }

        static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        static Geometry Star(double r, double q, int n) { var g = new StreamGeometry(); using (var c = g.Open()) for (int i = 0; i < n * 2; i++) { double t = Math.PI * i / n - Math.PI / 2, z = i % 2 == 0 ? r : q; var p = new Point(z * Math.Cos(t), z * Math.Sin(t)); if (i == 0) c.BeginFigure(p, true, true); else c.LineTo(p, true, true); } return g; }
        public static Canvas Mark(double r)
        {
            var k = new Canvas { Width = 0, Height = 0, FlowDirection = FlowDirection.LeftToRight }; var gold = new LinearGradientBrush(C("#FFE3A1"), C("#D9992B"), 60);
            k.Children.Add(new WPath { Data = Star(r, r * .62, 8), Fill = gold, StrokeLineJoin = PenLineJoin.Round, Stroke = gold, StrokeThickness = r * .07 }); k.Children.Add(new WPath { Data = new EllipseGeometry(new Point(), r * .52, r * .52), Fill = new LinearGradientBrush(C("#1D55C9"), C("#0B2A72"), 70) });
            k.Children.Add(new WPath { Data = Geometry.Parse(string.Format(System.Globalization.CultureInfo.InvariantCulture, "M {0},{1} L {2},0 L {0},{3} Z", -r * .15, -r * .25, r * .29, r * .25)), Fill = new SolidColorBrush(C("#FFF6E3")), Stroke = new SolidColorBrush(C("#FFF6E3")), StrokeThickness = r * .06, StrokeLineJoin = PenLineJoin.Round }); return k;
        }
        class Win : Window
        {
            readonly TextBlock line; readonly Border btn, fill; readonly TextBlock bt; readonly Grid bar; bool busy, done;
            static TextBlock T(string s, double z, string c, FontWeight w) { return new TextBlock { Text = s, FontSize = z, Foreground = new SolidColorBrush(C(c)), FontWeight = w, HorizontalAlignment = HorizontalAlignment.Center, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap }; }
            public Win()
            {
                Closing += (s, e) => { if (busy) e.Cancel = true; };   // Alt+F4 بنص التثبيت يترك ملفات ناقصة
                Title = "تثبيت EXT TV"; Width = 720; Height = 500; WindowStyle = WindowStyle.None; AllowsTransparency = true; Background = Brushes.Transparent; WindowStartupLocation = WindowStartupLocation.CenterScreen; FontFamily = new FontFamily("Segoe UI"); ResizeMode = ResizeMode.CanMinimize;
                try { Icon = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(System.Drawing.Icon.ExtractAssociatedIcon(App.Exe).Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions()); } catch { }
                var bg = new RadialGradientBrush { Center = new Point(.5, .3), GradientOrigin = new Point(.5, .3), RadiusX = .9, RadiusY = .95 }; bg.GradientStops.Add(new GradientStop(C("#17409C"), 0)); bg.GradientStops.Add(new GradientStop(C("#0B1F52"), .55)); bg.GradientStops.Add(new GradientStop(C("#060E20"), 1));
                var card = new Border { CornerRadius = new CornerRadius(26), Background = bg, Margin = new Thickness(24), BorderBrush = new SolidColorBrush(C("#33FFFFFF")), BorderThickness = new Thickness(1), Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 4, Opacity = .6 } }; Content = card; card.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
                var g = new Grid { FlowDirection = FlowDirection.RightToLeft }; card.Child = g; var st = new StackPanel { VerticalAlignment = VerticalAlignment.Center }; g.Children.Add(st);
                var mark = Mark(62); var rays = new WPath { Data = Star(150, 40, 16), Fill = new RadialGradientBrush(C("#38FFD27A"), C("#00FFD27A")), RenderTransform = new RotateTransform() }; var hold = new Canvas { Height = 136, Width = 0, HorizontalAlignment = HorizontalAlignment.Center }; Canvas.SetTop(rays, 68); Canvas.SetTop(mark, 68); hold.Children.Add(rays); hold.Children.Add(mark);
                st.Children.Add(hold); ((RotateTransform)rays.RenderTransform).BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(60)) { RepeatBehavior = RepeatBehavior.Forever }); var pop = new ScaleTransform(.4, .4); mark.RenderTransform = pop; foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty }) pop.BeginAnimation(p, new DoubleAnimation(1, TimeSpan.FromSeconds(.9)) { EasingFunction = new BackEase { Amplitude = .5, EasingMode = EasingMode.EaseOut } });
                var n = T("EXT TV", 44, "#FFF6E3", FontWeights.Bold); n.FlowDirection = FlowDirection.LeftToRight; n.Margin = new Thickness(0, 8, 0, 0); st.Children.Add(n); line = T("قنوات العراق والعالم بمكان واحد", 17, "#C6D3F2", FontWeights.Normal); st.Children.Add(line);
                btn = new Border { CornerRadius = new CornerRadius(16), Background = new LinearGradientBrush(C("#FFDB8A"), C("#E2A336"), 90), Width = 220, Height = 54, Margin = new Thickness(0, 24, 0, 0), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Center }; bt = T("ثبّت الآن", 20, "#0B1F52", FontWeights.Bold); bt.VerticalAlignment = VerticalAlignment.Center; btn.Child = bt; st.Children.Add(btn);
                btn.MouseEnter += (s, e) => btn.Opacity = .9; btn.MouseLeave += (s, e) => btn.Opacity = 1; btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; Go(); };
                bar = new Grid { Width = 360, Height = 8, Margin = new Thickness(0, 46, 0, 24), Visibility = Visibility.Collapsed, HorizontalAlignment = HorizontalAlignment.Center }; bar.Children.Add(new Border { Background = new SolidColorBrush(C("#33FFFFFF")), CornerRadius = new CornerRadius(4) }); fill = new Border { Background = new SolidColorBrush(C("#FFC857")), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Width = 0 }; bar.Children.Add(fill); st.Children.Add(bar);
                var dev = T("Developed by EXT Ali", 13.5, "#FFD98C", FontWeights.SemiBold); dev.FlowDirection = FlowDirection.LeftToRight; dev.VerticalAlignment = VerticalAlignment.Bottom; dev.Margin = new Thickness(0, 0, 0, 18); g.Children.Add(dev);
                var x = T("✕", 15, "#9FB2DD", FontWeights.Normal); x.HorizontalAlignment = HorizontalAlignment.Right; x.VerticalAlignment = VerticalAlignment.Top; x.Padding = new Thickness(18, 14, 18, 14); x.Cursor = Cursors.Hand; x.Background = Brushes.Transparent; x.MouseLeftButtonDown += (s, e) => { e.Handled = true; if (!busy) Close(); }; g.Children.Add(x);
            }
            async void Go()
            {
                if (busy) return; if (done) { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + Path.Combine(Target, "EXT TV.exe") + "\"")); Close(); return; }
                busy = true; btn.Visibility = Visibility.Collapsed; bar.Visibility = Visibility.Visible;
                try
                {
                    await Task.Run(() => Install(Target, true, (p, t) => Dispatcher.Invoke(() => { line.Text = t; fill.BeginAnimation(WidthProperty, new DoubleAnimation(360 * p, TimeSpan.FromSeconds(.35))); }))); await Task.Delay(400);
                    done = true; line.Text = OnDesk ? "الأداة جاهزة. تلگاها على سطح المكتب" : "الأداة جاهزة. تلگاها بقائمة ابدأ"; bt.Text = "شغّل EXT TV";
                }
                catch (Exception e) { line.Text = "ما كمل التثبيت: " + e.Message; bt.Text = "جرّب مرة ثانية"; }
                bar.Visibility = Visibility.Collapsed; btn.Visibility = Visibility.Visible; busy = false;
            }
        }
    }
}
