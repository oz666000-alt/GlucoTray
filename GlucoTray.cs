// GlucoTray
// Copyright (c) 2026 Камелина Ольга Сергеевна.
// SPDX-License-Identifier: MIT

using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using System.Web.Script.Serialization;

[assembly: System.Reflection.AssemblyTitle("GlucoTray")]
[assembly: System.Reflection.AssemblyDescription("Windows glucose indicator prototype")]
[assembly: System.Reflection.AssemblyCompany("Камелина Ольга Сергеевна")]
[assembly: System.Reflection.AssemblyProduct("GlucoTray")]
[assembly: System.Reflection.AssemblyCopyright("Copyright © 2026 Камелина Ольга Сергеевна.")]
[assembly: System.Reflection.AssemblyVersion("0.3.3.0")]
[assembly: System.Reflection.AssemblyFileVersion("0.3.3.0")]

namespace GlucoTray
{
    internal static class Program
    {
        private const string AppName = "GlucoTray";
        private const string Version = "0.3.3-beta";
        private static readonly string AppDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlucoTray");
        private static readonly string SettingsPath = Path.Combine(AppDir, "settings.json");
        private static readonly string SecretPath = Path.Combine(AppDir, "secret.bin");
        private static readonly string LogPath = Path.Combine(AppDir, "glucotray.log");
        private static readonly string StartupLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GlucoTray.cmd");
        private static readonly string StartupShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GlucoTray.lnk");
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private static Mutex singleInstance;
        private static AppSettings settings;
        private static TrayApplication app;
        private static bool ephemeral;

        [STAThread]
        private static int Main(string[] args)
        {
            bool diagnostic = !HasArg(args, "--demo") && !HasArg(args, "--render-preview") && !HasArg(args, "--self-test");
            if (diagnostic)
            {
                Log("Startup: version=" + Version + "; pid=" + System.Diagnostics.Process.GetCurrentProcess().Id + "; mode=" + (HasArg(args, "--autostart") ? "autostart" : "manual"));
                Application.SetUnhandledExceptionMode(UnhandledExceptionMode.ThrowException);
                AppDomain.CurrentDomain.UnhandledException += delegate(object sender, UnhandledExceptionEventArgs e)
                { Exception error = e.ExceptionObject as Exception; Log("Unhandled: " + (error == null ? "unknown" : error.GetType().FullName + "\n" + error.StackTrace)); };
            }
            try
            {
                int result = Run(args);
                if (diagnostic) Log("Exit: code=" + result);
                return result;
            }
            catch (Exception ex)
            {
                if (diagnostic) Log("Fatal startup/runtime: " + ex.GetType().FullName + "\n" + ex.StackTrace);
                return 1;
            }
        }

        private static int Run(string[] args)
        {
            bool selfTest = HasArg(args, "--self-test");
            bool demo = HasArg(args, "--demo");
            ephemeral = demo || HasArg(args, "--render-preview");
            if (selfTest) return RunSelfTest();
            if (HasArg(args, "--autostart")) { Log("Autostart delay: 30 seconds"); Thread.Sleep(30000); }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if (HasArg(args, "--render-preview")) return RenderPreview();

            bool created;
            singleInstance = new Mutex(true, "Local\\GlucoTray.SingleInstance", out created);
            if (!created) { if (!ephemeral) Log("Startup skipped: another instance is running"); return 0; }

            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            settings = LoadSettings();
            if (!ephemeral) Log("Settings loaded; thresholdsConfirmed=" + settings.ThresholdsConfirmed + "; savedCredentialPresent=" + File.Exists(SecretPath));
            if (demo) { settings = new AppSettings(); settings.WindowVisible = true; settings.ThresholdsConfirmed = true; }
            if (!settings.ThresholdsConfirmed)
            {
                using (SettingsForm setup = new SettingsForm(settings))
                {
                    if (setup.ShowDialog() != DialogResult.OK) return 0;
                    setup.Apply(settings);
                    SaveSettings(settings);
                }
            }
            app = new TrayApplication(settings, demo);
            if (!ephemeral) Log("Tray initialized; update timer active");
            Application.Run(app);
            app.Dispose();
            singleInstance.ReleaseMutex();
            singleInstance.Dispose();
            return 0;
        }

        private static bool HasArg(string[] args, string name)
        {
            foreach (string arg in args) if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        internal static void Log(string message)
        {
            try
            {
                Directory.CreateDirectory(AppDir);
                File.AppendAllText(LogPath, DateTime.UtcNow.ToString("u") + " " + message + Environment.NewLine, Encoding.UTF8);
                string[] lines = File.ReadAllLines(LogPath);
                if (lines.Length > 500) File.WriteAllLines(LogPath, new ArraySegment<string>(lines, lines.Length - 500, 500), Encoding.UTF8);
            }
            catch { }
        }

        internal static void SaveSettings(AppSettings value)
        {
            if (ephemeral) return;
            Directory.CreateDirectory(AppDir);
            File.WriteAllText(SettingsPath, Json.Serialize(value), new UTF8Encoding(false));
        }

        private static AppSettings LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                {
                    AppSettings loaded = Json.Deserialize<AppSettings>(File.ReadAllText(SettingsPath, Encoding.UTF8)) ?? new AppSettings();
                    if (!ReadingRules.ValidThresholds(loaded.LowThreshold, loaded.LowWarning, loaded.HighWarning, loaded.HighThreshold))
                    { loaded.LowWarning = loaded.LowThreshold + 0.3; loaded.HighWarning = loaded.HighThreshold - 1.0; loaded.ThresholdsConfirmed = false; }
                    return loaded;
                }
            }
            catch (Exception ex) { Log("Settings read failed: " + ex.Message); }
            return new AppSettings();
        }

        internal static void SavePassword(string password)
        {
            Directory.CreateDirectory(AppDir);
            byte[] clear = Encoding.UTF8.GetBytes(password);
            try
            {
                byte[] encrypted = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(SecretPath, encrypted);
                Array.Clear(encrypted, 0, encrypted.Length);
            }
            finally { Array.Clear(clear, 0, clear.Length); }
        }

        internal static string LoadPassword()
        {
            try
            {
                if (!File.Exists(SecretPath)) return null;
                byte[] encrypted = File.ReadAllBytes(SecretPath);
                byte[] clear = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                try { return Encoding.UTF8.GetString(clear); }
                finally { Array.Clear(clear, 0, clear.Length); Array.Clear(encrypted, 0, encrypted.Length); }
            }
            catch (Exception ex) { Log("Saved password unavailable: " + ex.Message); return null; }
        }

        internal static void ForgetPassword()
        {
            try { if (File.Exists(SecretPath)) File.Delete(SecretPath); } catch { }
        }

        internal static void SetAutostart(bool enabled)
        {
            if (ephemeral) return;
            string taskXml;
            if (StartupTask("/Query /TN GlucoTray-Autostart /XML", out taskXml))
            {
                string ignored;
                if (!StartupTask("/Change /TN GlucoTray-Autostart " + (enabled ? "/ENABLE" : "/DISABLE"), out ignored))
                    throw new Exception("Не удалось изменить автозапуск. Проверьте задачу GlucoTray-Autostart в планировщике Windows.");
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                { if (key != null) key.DeleteValue("GlucoTray", false); }
                Log("Autostart task enabled=" + enabled);
                return;
            }
            using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                key.DeleteValue("GlucoTray", false);
            }
            if (enabled)
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object link = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { StartupShortcut });
                Type linkType = link.GetType();
                linkType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, link, new object[] { Application.ExecutablePath });
                linkType.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, link, new object[] { "--autostart" });
                linkType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, link, new object[] { AppDomain.CurrentDomain.BaseDirectory });
                linkType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, link, null);
                Marshal.FinalReleaseComObject(link); Marshal.FinalReleaseComObject(shell);
            }
            else if (File.Exists(StartupShortcut)) File.Delete(StartupShortcut);
            if (File.Exists(StartupLink)) File.Delete(StartupLink);
        }

        private static bool StartupTask(string arguments, out string output)
        {
            output = "";
            try
            {
                System.Diagnostics.ProcessStartInfo info = new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"), arguments);
                info.UseShellExecute = false; info.CreateNoWindow = true; info.RedirectStandardOutput = true;
                using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(info))
                { output = process.StandardOutput.ReadToEnd(); process.WaitForExit(); return process.ExitCode == 0; }
            }
            catch { return false; }
        }

        internal static bool IsAutostartEnabled
        {
            get
            {
                string xml;
                if (StartupTask("/Query /TN GlucoTray-Autostart /XML", out xml))
                { System.Xml.XmlDocument document = new System.Xml.XmlDocument(); document.LoadXml(xml); System.Xml.XmlNode enabled = document.SelectSingleNode("//*[local-name()='Settings']/*[local-name()='Enabled']"); return enabled == null || enabled.InnerText != "false"; }
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    return File.Exists(StartupShortcut) || File.Exists(StartupLink) || (key != null && key.GetValue("GlucoTray") != null);
            }
        }

        private static int RunSelfTest()
        {
            try
            {
                AppSettings probe = new AppSettings();
                string json = Json.Serialize(probe);
                if (Json.Deserialize<AppSettings>(json).LowThreshold != 3.9) throw new Exception("settings");
                double[] values = { 3.8, 3.9, 4.0, 4.2, 4.3, 8.9, 9.0, 9.9, 10.0, 10.1 };
                Color[] colors = { Color.Red, Color.Red, Color.Gold, Color.Gold, Color.Green, Color.Green, Color.Gold, Color.Gold, Color.Red, Color.Red };
                for (int i = 0; i < values.Length; i++) if (ReadingRules.ColorFor(values[i], probe) != colors[i]) throw new Exception("boundary " + values[i]);
                if (ReadingRules.ValidThresholds(4.2, 3.9, 9, 10) || ReadingRules.ValidThresholds(3.9, 4.2, 4.2, 10)) throw new Exception("validation");
                DateTime now = DateTime.Now;
                if (!ReadingRules.IsStale(now.AddMinutes(-15), now, 15) || ReadingRules.IsStale(now.AddMinutes(-14), now, 15) || !ReadingRules.IsStale(now.AddMinutes(3), now, 15)) throw new Exception("freshness");
                byte[] clear = Encoding.UTF8.GetBytes("test");
                byte[] encrypted = ProtectedData.Protect(clear, null, DataProtectionScope.CurrentUser);
                byte[] restored = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser);
                if (Encoding.UTF8.GetString(restored) != "test") throw new Exception("dpapi");
                GlucoseReading old = new GlucoseReading { Value = 6.4, Trend = 3, Time = now.AddMinutes(-20) };
                if (!ReadingRules.LastTip(old).Contains("6,4") || !ReadingRules.LastTip(old).Contains(old.Time.ToString("HH:mm"))) throw new Exception("last tooltip");
                Console.WriteLine("SELF_TEST_OK");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("SELF_TEST_FAILED: " + ex.Message);
                return 1;
            }
        }

        private static int RenderPreview()
        {
            try
            {
                AppSettings previewSettings = new AppSettings();
                using (IndicatorForm form = new IndicatorForm(previewSettings))
                {
                    form.ShowReading("6,4", "→", DateTime.Today.AddHours(10).AddMinutes(24), Color.FromArgb(30, 135, 85), false);
                    form.Show();
                    Application.DoEvents();
                    using (Bitmap bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height))
                    {
                        form.DrawToBitmap(bitmap, new Rectangle(Point.Empty, bitmap.Size));
                        using (Graphics surface = Graphics.FromImage(bitmap))
                        {
                            surface.CompositingMode = CompositingMode.SourceCopy;
                            surface.SetClip(form.Region, CombineMode.Exclude);
                            surface.FillRectangle(Brushes.Transparent, 0, 0, bitmap.Width, bitmap.Height);
                        }
                        bitmap.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GlucoTray-preview.png"), System.Drawing.Imaging.ImageFormat.Png);
                    }
                    form.AllowClose = true;
                    form.Close();
                }
                using (Bitmap sheet = new Bitmap(620, 500))
                using (Graphics canvas = Graphics.FromImage(sheet))
                {
                    canvas.Clear(Color.White);
                    using (SettingsForm settingsForm = new SettingsForm(previewSettings))
                    {
                        settingsForm.Show(); Application.DoEvents();
                        using (Bitmap panel = new Bitmap(settingsForm.Width, settingsForm.Height))
                        { settingsForm.DrawToBitmap(panel, new Rectangle(Point.Empty, panel.Size)); canvas.DrawImageUnscaled(panel, 0, 0); }
                        settingsForm.Close();
                    }
                    double[] examples = { 3.9, 4.1, 6.4, 9.5, 10.0 };
                    for (int i = 0; i < examples.Length; i++)
                    {
                        using (Icon icon = IconFactory.Create(ReadingRules.ColorFor(examples[i], previewSettings), examples[i].ToString("0.0", CultureInfo.GetCultureInfo("ru-RU"))))
                        { canvas.DrawIcon(icon, new Rectangle(500, 20 + i * 65, 48, 48)); }
                    }
                    using (Icon icon = IconFactory.Create(Color.Gray, "!")) canvas.DrawIcon(icon, new Rectangle(500, 345, 48, 48));
                    sheet.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "GlucoTray-colors.png"), System.Drawing.Imaging.ImageFormat.Png);
                }
                return 0;
            }
            catch (Exception ex) { Log("Preview failed: " + ex.Message); return 1; }
        }

        internal static string Sha256(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(text));
                StringBuilder value = new StringBuilder();
                foreach (byte b in hash) value.Append(b.ToString("x2"));
                return value.ToString();
            }
        }

        internal static string ProductVersion { get { return Version; } }
    }

    public sealed class AppSettings
    {
        public string Email { get; set; }
        public string ApiBase { get; set; }
        public string PatientId { get; set; }
        public string PatientName { get; set; }
        public double LowThreshold { get; set; }
        public double HighThreshold { get; set; }
        public double LowWarning { get; set; }
        public double HighWarning { get; set; }
        public bool ThresholdsConfirmed { get; set; }
        public int StaleMinutes { get; set; }
        public int RefreshSeconds { get; set; }
        public bool SoundEnabled { get; set; }
        public bool NotificationsEnabled { get; set; }
        public bool WindowVisible { get; set; }
        public int WindowX { get; set; }
        public int WindowY { get; set; }

        public AppSettings()
        {
            Email = "";
            ApiBase = "https://api.libreview.ru";
            PatientId = "";
            PatientName = "";
            LowThreshold = 3.9;
            HighThreshold = 10.0;
            LowWarning = 4.2;
            HighWarning = 9.0;
            StaleMinutes = 15;
            RefreshSeconds = 60;
            SoundEnabled = true;
            NotificationsEnabled = true;
            WindowVisible = false;
            WindowX = -1;
            WindowY = -1;
        }
    }

    internal static class ReadingRules
    {
        internal static bool ValidThresholds(double low, double lowWarning, double highWarning, double high)
        { return low >= 0.1 && low < lowWarning && lowWarning < highWarning && highWarning < high && high <= 40; }
        internal static Color ColorFor(double value, AppSettings settings)
        {
            value = Math.Round(value, 1, MidpointRounding.AwayFromZero);
            if (value <= settings.LowThreshold || value >= settings.HighThreshold) return Color.Red;
            if (value <= settings.LowWarning || value >= settings.HighWarning) return Color.Gold;
            return Color.Green;
        }
        internal static bool IsStale(DateTime time, DateTime now, int minutes)
        { return time == DateTime.MinValue || time > now.AddMinutes(2) || (now - time).TotalMinutes >= minutes; }
        internal static string LastTip(GlucoseReading reading)
        { return reading == null ? "Нет свежих данных" : "Нет связи/свежих данных. Было " + reading.Value.ToString("0.0", CultureInfo.GetCultureInfo("ru-RU")) + " " + reading.TrendText + " · " + reading.Time.ToString("dd.MM HH:mm"); }
    }

    internal sealed class GlucoseReading
    {
        public double Value;
        public int Trend;
        public DateTime Time;
        public bool IsLow;
        public bool IsHigh;
        public bool IsStale;
        public string TrendText
        {
            get
            {
                switch (Trend) { case 1: return "↓"; case 2: return "↘"; case 3: return "→"; case 4: return "↗"; case 5: return "↑"; default: return "·"; }
            }
        }
    }

    internal interface IGlucoseProvider
    {
        GlucoseReading Read();
        string DisplayName { get; }
        void Reset();
    }

    internal sealed class DemoProvider : IGlucoseProvider
    {
        private readonly double[] values = { 6.2, 6.4, 6.6, 6.8, 6.6, 6.3, 5.9, 5.6 };
        private int index;
        public string DisplayName { get { return "Демонстрация"; } }
        public GlucoseReading Read()
        {
            double value = values[index++ % values.Length];
            int trend = value > 6.6 ? 4 : value < 5.9 ? 2 : 3;
            return new GlucoseReading { Value = value, Trend = trend, Time = DateTime.Now };
        }
        public void Reset() { index = 0; }
    }

    internal sealed class LibreLinkUpProvider : IGlucoseProvider
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer();
        private readonly AppSettings settings;
        private string token;
        private string accountId;
        private const string ApiVersion = "4.16.0";

        public LibreLinkUpProvider(AppSettings value) { settings = value; }
        public string DisplayName { get { return string.IsNullOrWhiteSpace(settings.PatientName) ? "LibreLinkUp" : settings.PatientName; } }
        public void Reset() { token = null; accountId = null; }

        public void Connect(string email, string password)
        {
            settings.ApiBase = "https://api.libreview.ru";
            Dictionary<string, object> payload = new Dictionary<string, object>();
            payload["email"] = email;
            payload["password"] = password;
            Dictionary<string, object> reply = Request("POST", "llu/auth/login", payload, false);
            int status = ToInt(Get(reply, "status"));
            if (status == 2) throw new Exception("LibreLinkUp отклонил e-mail или пароль. Нужен пароль аккаунта LibreLinkUp, а не почты.");
            if (status == 4) throw new Exception("В официальном приложении LibreLinkUp нужно подтвердить аккаунт или принять новые условия.");
            Dictionary<string, object> data = AsDict(Get(reply, "data"));
            if (data == null) throw new Exception("LibreLinkUp вернул ошибку входа.");

            if (ToBool(Get(data, "redirect")))
            {
                string region = Convert.ToString(Get(data, "region"), CultureInfo.InvariantCulture);
                Dictionary<string, object> nodes = Request("GET", "llu/config/country?country=DE", null, false);
                Dictionary<string, object> nodesData = AsDict(Get(nodes, "data"));
                Dictionary<string, object> map = AsDict(Get(nodesData, "regionalMap"));
                Dictionary<string, object> node = AsDict(Get(map, region));
                string target = Convert.ToString(Get(node, "lslApi"), CultureInfo.InvariantCulture);
                if (!IsAllowedApi(target)) throw new Exception("LibreLinkUp вернул неизвестный региональный адрес.");
                settings.ApiBase = target.TrimEnd('/');
                reply = Request("POST", "llu/auth/login", payload, false);
                status = ToInt(Get(reply, "status"));
                if (status != 0) throw new Exception("Региональный сервер LibreLinkUp отклонил вход.");
                data = AsDict(Get(reply, "data"));
            }

            Dictionary<string, object> ticket = AsDict(Get(data, "authTicket"));
            Dictionary<string, object> user = AsDict(Get(data, "user"));
            token = Convert.ToString(Get(ticket, "token"), CultureInfo.InvariantCulture);
            accountId = Convert.ToString(Get(user, "id"), CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(accountId)) throw new Exception("LibreLinkUp не выдал токен доступа.");
            settings.Email = email;
            Program.SaveSettings(settings);
        }

        public List<Patient> GetPatients()
        {
            EnsureConnected();
            Dictionary<string, object> reply = Request("GET", "llu/connections", null, true);
            object raw = Get(reply, "data");
            IEnumerable list = raw as IEnumerable;
            List<Patient> patients = new List<Patient>();
            if (list != null)
            {
                foreach (object item in list)
                {
                    Dictionary<string, object> p = AsDict(item);
                    if (p == null) continue;
                    Patient patient = new Patient();
                    patient.Id = Convert.ToString(Get(p, "patientId"), CultureInfo.InvariantCulture);
                    patient.Name = (Convert.ToString(Get(p, "firstName")) + " " + Convert.ToString(Get(p, "lastName"))).Trim();
                    if (!string.IsNullOrWhiteSpace(patient.Id)) patients.Add(patient);
                }
            }
            return patients;
        }

        public GlucoseReading Read()
        {
            EnsureConnected();
            if (string.IsNullOrWhiteSpace(settings.PatientId)) throw new Exception("Сначала выберите пользователя LibreLinkUp.");
            try { return ReadCore(); }
            catch
            {
                Reset();
                EnsureConnected();
                return ReadCore();
            }
        }

        private GlucoseReading ReadCore()
        {
            Dictionary<string, object> reply = Request("GET", "llu/connections/" + Uri.EscapeDataString(settings.PatientId) + "/graph", null, true);
            Dictionary<string, object> data = AsDict(Get(reply, "data"));
            Dictionary<string, object> connection = AsDict(Get(data, "connection"));
            Dictionary<string, object> measurement = AsDict(Get(connection, "glucoseMeasurement"));
            if (measurement == null) throw new Exception("LibreLinkUp не вернул текущее измерение.");
            GlucoseReading result = new GlucoseReading();
            result.Value = ToDouble(Get(measurement, "Value"));
            result.Trend = ToInt(Get(measurement, "TrendArrow"));
            result.IsHigh = ToBool(Get(measurement, "isHigh"));
            result.IsLow = ToBool(Get(measurement, "isLow"));
            string timestamp = Convert.ToString(Get(measurement, "FactoryTimestamp"), CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(timestamp)) timestamp = Convert.ToString(Get(measurement, "Timestamp"), CultureInfo.InvariantCulture);
            DateTime parsed;
            if (!DateTime.TryParse(timestamp, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out parsed)) throw new Exception("Неизвестное время измерения.");
            result.Time = parsed.ToLocalTime();
            return result;
        }

        private void EnsureConnected()
        {
            if (!string.IsNullOrWhiteSpace(token)) return;
            string password = Program.LoadPassword();
            if (string.IsNullOrWhiteSpace(settings.Email) || string.IsNullOrWhiteSpace(password)) throw new LoginRequiredException();
            Connect(settings.Email, password);
        }

        private Dictionary<string, object> Request(string method, string path, object body, bool authenticated)
        {
            return NetworkRequest.Execute(delegate { return RequestCore(method, path, body, authenticated); }, delegate { Thread.Sleep(1000); });
        }

        private Dictionary<string, object> RequestCore(string method, string path, object body, bool authenticated)
        {
            string baseUrl = (settings.ApiBase ?? "https://api.libreview.ru").TrimEnd('/');
            if (!IsAllowedApi(baseUrl)) throw new Exception("Недопустимый адрес сервера.");
            HttpWebRequest request = (HttpWebRequest)WebRequest.Create(baseUrl + "/" + path.TrimStart('/'));
            request.Method = method;
            request.Accept = "application/json";
            request.ContentType = "application/json";
            request.Timeout = 20000;
            request.ReadWriteTimeout = 20000;
            request.AllowAutoRedirect = false;
            request.UserAgent = "GlucoTray/" + Program.ProductVersion;
            request.Headers["product"] = "llu.android";
            request.Headers["version"] = ApiVersion;
            request.Headers["cache-control"] = "no-cache";
            if (authenticated)
            {
                if (string.IsNullOrWhiteSpace(token) || string.IsNullOrWhiteSpace(accountId)) throw new LoginRequiredException();
                request.Headers["authorization"] = "Bearer " + token;
                request.Headers["account-id"] = Program.Sha256(accountId);
            }
            if (body != null)
            {
                byte[] bytes = Encoding.UTF8.GetBytes(Json.Serialize(body));
                request.ContentLength = bytes.Length;
                try { using (Stream stream = request.GetRequestStream()) stream.Write(bytes, 0, bytes.Length); }
                finally { Array.Clear(bytes, 0, bytes.Length); }
            }
            try
            {
                using (HttpWebResponse response = (HttpWebResponse)request.GetResponse())
                using (StreamReader reader = new StreamReader(response.GetResponseStream(), Encoding.UTF8))
                    return Json.Deserialize<Dictionary<string, object>>(reader.ReadToEnd());
            }
            catch (WebException) { throw; }
        }

        private static bool IsAllowedApi(string value)
        {
            Uri uri;
            if (!Uri.TryCreate(value, UriKind.Absolute, out uri) || uri.Scheme != Uri.UriSchemeHttps) return false;
            string host = uri.Host.ToLowerInvariant();
            return host == "api.libreview.ru" || host == "api.libreview.io" || (host.StartsWith("api-") && host.EndsWith(".libreview.io")) || (host.StartsWith("api.") && host.EndsWith(".libreview.io"));
        }

        private static Dictionary<string, object> AsDict(object value) { return value as Dictionary<string, object>; }
        private static object Get(Dictionary<string, object> value, string key)
        {
            if (value == null || !value.ContainsKey(key)) return null;
            return value[key];
        }
        private static int ToInt(object value) { int result; return int.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result) ? result : 0; }
        private static double ToDouble(object value) { double result; return double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out result) ? result : 0; }
        private static bool ToBool(object value) { bool result; return bool.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), out result) && result; }
    }

    internal sealed class Patient
    {
        public string Id;
        public string Name;
        public override string ToString() { return Name; }
    }

    internal sealed class LoginRequiredException : Exception { }

    internal sealed class TrayApplication : ApplicationContext
    {
        private readonly AppSettings settings;
        private readonly bool demo;
        private readonly IGlucoseProvider provider;
        private readonly NotifyIcon tray;
        private readonly System.Windows.Forms.Timer timer;
        private readonly IndicatorForm indicator;
        private bool busy;
        private GlucoseReading lastReading;
        private DateTime snoozedUntil = DateTime.MinValue;
        private string lastAlertKey = "";
        private DateTime lastAlertAt = DateTime.MinValue;

        public TrayApplication(AppSettings value, bool demoMode)
        {
            settings = value;
            demo = demoMode;
            provider = demo ? (IGlucoseProvider)new DemoProvider() : new LibreLinkUpProvider(settings);
            indicator = new IndicatorForm(settings);
            indicator.VisibleChanged += delegate { settings.WindowVisible = indicator.Visible; Program.SaveSettings(settings); };
            indicator.LocationChanged += delegate { if (indicator.Visible) { settings.WindowX = indicator.Left; settings.WindowY = indicator.Top; } };

            tray = new NotifyIcon();
            tray.Visible = true;
            tray.Text = "GlucoTray: запуск";
            tray.Icon = IconFactory.Create(Color.Gray, "…");
            tray.ContextMenuStrip = BuildMenu();
            tray.DoubleClick += delegate { ToggleIndicator(); };

            timer = new System.Windows.Forms.Timer();
            timer.Interval = Math.Max(30, Math.Min(600, settings.RefreshSeconds)) * 1000;
            timer.Tick += delegate { RefreshReading(); };
            timer.Start();

            if (settings.WindowVisible) indicator.Show();
            RefreshReading();
        }

        private ContextMenuStrip BuildMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem show = new ToolStripMenuItem("Показать большой индикатор");
            show.Click += delegate { ToggleIndicator(); };
            menu.Items.Add(show);
            ToolStripMenuItem refresh = new ToolStripMenuItem("Обновить сейчас");
            refresh.Click += delegate { RefreshReading(); };
            menu.Items.Add(refresh);
            ToolStripMenuItem snooze = new ToolStripMenuItem("Отключить сигналы на 15 минут");
            snooze.Click += delegate { snoozedUntil = DateTime.Now.AddMinutes(15); tray.ShowBalloonTip(3000, "GlucoTray", "Сигналы отключены до " + snoozedUntil.ToString("HH:mm"), ToolTipIcon.Info); };
            menu.Items.Add(snooze);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Настройки сигналов");
            settingsItem.Click += delegate { ShowSettings(); };
            menu.Items.Add(settingsItem);
            ToolStripMenuItem auto = new ToolStripMenuItem("Запускать вместе с Windows");
            auto.CheckOnClick = true;
            auto.Checked = Program.IsAutostartEnabled;
            auto.CheckedChanged += delegate(object sender, EventArgs e) { try { Program.SetAutostart(((ToolStripMenuItem)sender).Checked); } catch (Exception ex) { MessageBox.Show(ex.Message, "Автозапуск", MessageBoxButtons.OK, MessageBoxIcon.Error); } };
            menu.Items.Add(auto);
            if (!demo)
            {
                ToolStripMenuItem account = new ToolStripMenuItem("Подключить или сменить аккаунт");
                account.Click += delegate { ShowLogin(true); };
                menu.Items.Add(account);
            }
            ToolStripMenuItem about = new ToolStripMenuItem("О программе");
            about.Click += delegate { MessageBox.Show("GlucoTray " + Program.ProductVersion + "\r\n\r\n© 2026 Камелина Ольга Сергеевна. Все права защищены.\r\n\r\nЭкспериментальный индикатор для Windows. Он не заменяет официальное приложение, медицинский прибор или план лечения. Проверяйте критические значения в официальном приложении и действуйте по рекомендациям врача.\r\n\r\nLibre, LibreLinkUp, FreeStyle Libre и Abbott являются товарными знаками соответствующих правообладателей. GlucoTray — независимый прототип, не аффилированный с Abbott и не одобренный компанией Abbott.", "О программе", MessageBoxButtons.OK, MessageBoxIcon.Information); };
            menu.Items.Add(about);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem exit = new ToolStripMenuItem("Выход");
            exit.Click += delegate { ExitThread(); };
            menu.Items.Add(exit);
            return menu;
        }

        private void ToggleIndicator()
        {
            if (indicator.Visible) indicator.Hide(); else { indicator.Show(); indicator.Activate(); }
        }

        private void RefreshReading()
        {
            if (busy) return;
            busy = true;
            try
            {
                GlucoseReading reading = provider.Read();
                reading.IsStale = ReadingRules.IsStale(reading.Time, DateTime.Now, settings.StaleMinutes);
                lastReading = reading;
                Render(reading);
                CheckAlerts(reading);
            }
            catch (LoginRequiredException)
            {
                if (!ShowLogin(false)) RenderError("нужно подключение");
            }
            catch (Exception ex)
            {
                Program.Log("Refresh failed: " + ex.Message);
                RenderError("нет свежих данных");
                CheckConnectionAlert(ex.Message);
            }
            finally { busy = false; }
        }

        private bool ShowLogin(bool force)
        {
            LibreLinkUpProvider libre = provider as LibreLinkUpProvider;
            if (libre == null) return false;
            using (LoginForm form = new LoginForm(settings.Email))
            {
                if (form.ShowDialog() != DialogResult.OK) return false;
                try
                {
                    libre.Reset();
                    libre.Connect(form.EmailValue, form.PasswordValue);
                    List<Patient> patients = libre.GetPatients();
                    if (patients.Count == 0) throw new Exception("В LibreLinkUp нет подключённых пользователей.");
                    Patient selected = patients.Count == 1 ? patients[0] : PatientForm.SelectPatient(patients);
                    if (selected == null) return false;
                    settings.PatientId = selected.Id;
                    settings.PatientName = selected.Name;
                    lastReading = null;
                    Program.SaveSettings(settings);
                    if (form.RememberPassword) Program.SavePassword(form.PasswordValue); else Program.ForgetPassword();
                    form.ClearPassword();
                    RenderError("получение данных");
                    RefreshReading();
                    return true;
                }
                catch (Exception ex)
                {
                    Program.Log("Login failed: " + ex.Message);
                    MessageBox.Show(ex.Message, "Не удалось подключиться", MessageBoxButtons.OK, MessageBoxIcon.Error);
                    return false;
                }
            }
        }

        private void Render(GlucoseReading reading)
        {
            if (reading.IsStale) { RenderError("данные устарели"); return; }
            Color color = ReadingRules.ColorFor(reading.Value, settings);
            string value = reading.Value.ToString(reading.Value == Math.Truncate(reading.Value) ? "0" : "0.0", CultureInfo.GetCultureInfo("ru-RU"));
            string tip = "Сахар: " + value + " " + reading.TrendText + " ммоль/л, " + reading.Time.ToString("HH:mm");
            if (tip.Length > 63) tip = tip.Substring(0, 63);
            tray.Text = tip;
            Icon old = tray.Icon;
            tray.Icon = IconFactory.Create(color, value);
            if (old != null) old.Dispose();
            indicator.ShowReading(value, reading.TrendText, reading.Time, color, reading.IsStale);
        }

        private void RenderError(string message)
        {
            string tip = ReadingRules.LastTip(lastReading);
            tray.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            Icon old = tray.Icon;
            tray.Icon = IconFactory.Create(Color.Gray, "!");
            if (old != null) old.Dispose();
            indicator.ShowError(lastReading == null ? message : message + " · " + lastReading.Time.ToString("HH:mm"));
        }

        private void CheckAlerts(GlucoseReading reading)
        {
            double displayedValue = Math.Round(reading.Value, 1, MidpointRounding.AwayFromZero);
            string key = null;
            string title = null;
            string body = null;
            ToolTipIcon icon = ToolTipIcon.Warning;
            if (reading.IsStale)
            {
                key = "stale"; title = "Нет свежих данных"; body = "Последнее измерение было в " + reading.Time.ToString("HH:mm") + ". Проверьте связь с телефоном и сенсором.";
            }
            else if (displayedValue <= settings.LowThreshold)
            {
                key = "low"; title = "Низкий сахар " + reading.Value.ToString("0.0", CultureInfo.GetCultureInfo("ru-RU")); body = "Проверьте значение в официальном приложении и действуйте по плану врача."; icon = ToolTipIcon.Error;
            }
            else if (displayedValue >= settings.HighThreshold)
            {
                key = "high"; title = "Высокий сахар " + reading.Value.ToString("0.0", CultureInfo.GetCultureInfo("ru-RU")); body = "Проверьте значение в официальном приложении и действуйте по плану врача.";
            }
            else if (reading.Trend == 1 || reading.Trend == 5)
            {
                key = "rapid-" + reading.Trend; title = "Сахар быстро меняется"; body = reading.Value.ToString("0.0", CultureInfo.GetCultureInfo("ru-RU")) + " " + reading.TrendText + " ммоль/л";
            }
            else { lastAlertKey = ""; return; }
            Notify(key, title, body, icon);
        }

        private void CheckConnectionAlert(string detail)
        {
            Notify("connection", "GlucoTray не получил данные", "Проверьте интернет, телефон и официальное приложение LibreLinkUp.", ToolTipIcon.Warning);
        }

        private void Notify(string key, string title, string body, ToolTipIcon icon)
        {
            if (!settings.NotificationsEnabled || DateTime.Now < snoozedUntil) return;
            if (key == lastAlertKey && DateTime.Now.Subtract(lastAlertAt).TotalMinutes < 15) return;
            lastAlertKey = key;
            lastAlertAt = DateTime.Now;
            if (settings.SoundEnabled) System.Media.SystemSounds.Exclamation.Play();
            tray.BalloonTipTitle = title;
            tray.BalloonTipText = body;
            tray.BalloonTipIcon = icon;
            tray.ShowBalloonTip(8000);
        }

        private void ShowSettings()
        {
            using (SettingsForm form = new SettingsForm(settings))
            {
                if (form.ShowDialog() == DialogResult.OK)
                {
                    form.Apply(settings);
                    Program.SaveSettings(settings);
                    timer.Interval = Math.Max(30, Math.Min(600, settings.RefreshSeconds)) * 1000;
                    RefreshReading();
                }
            }
        }

        protected override void ExitThreadCore()
        {
            timer.Stop();
            timer.Dispose();
            tray.Visible = false;
            tray.Dispose();
            indicator.AllowClose = true;
            indicator.Close();
            indicator.Dispose();
            Program.SaveSettings(settings);
            base.ExitThreadCore();
        }
    }

    internal sealed class IndicatorForm : Form
    {
        private readonly Label valueLabel;
        private readonly Label arrowLabel;
        private readonly Label statusLabel;
        private readonly AppSettings settings;
        private string displayValue = "—";
        private string displayTrend = "";
        private string displayStatus = "запуск";
        public bool AllowClose;

        public IndicatorForm(AppSettings value)
        {
            settings = value;
            Text = "GlucoTray";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(150, 150);
            MinimumSize = MaximumSize = new Size(150, 150);
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            BackColor = Color.Gray;
            StartPosition = FormStartPosition.Manual;
            Rectangle area = Screen.PrimaryScreen.WorkingArea;
            Location = settings.WindowX >= 0 && settings.WindowY >= 0 ? new Point(settings.WindowX, settings.WindowY) : new Point(area.Right - Width - 12, area.Bottom - Height - 12);
            GraphicsPath path = new GraphicsPath();
            path.AddEllipse(0, 0, ClientSize.Width, ClientSize.Height);
            Region = new Region(path);
            path.Dispose();

            valueLabel = new Label();
            valueLabel.ForeColor = Color.White;
            valueLabel.Font = new Font("Segoe UI", 24, FontStyle.Bold);
            valueLabel.TextAlign = ContentAlignment.MiddleCenter;
            valueLabel.SetBounds(8, 22, 96, 82);
            valueLabel.Text = "—";
            arrowLabel = new Label();
            arrowLabel.ForeColor = Color.White;
            arrowLabel.Font = new Font("Segoe UI Symbol", 23, FontStyle.Regular);
            arrowLabel.TextAlign = ContentAlignment.MiddleCenter;
            arrowLabel.SetBounds(102, 22, 40, 82);
            arrowLabel.Text = "";
            statusLabel = new Label();
            statusLabel.ForeColor = Color.WhiteSmoke;
            statusLabel.Font = new Font("Segoe UI", 7.5f);
            statusLabel.TextAlign = ContentAlignment.MiddleCenter;
            statusLabel.SetBounds(10, 103, 130, 28);
            statusLabel.Text = "запуск";
            valueLabel.Visible = false;
            arrowLabel.Visible = false;
            statusLabel.Visible = false;
            Controls.Add(valueLabel);
            Controls.Add(arrowLabel);
            Controls.Add(statusLabel);
            MouseDown += Drag;
            valueLabel.MouseDown += Drag;
            arrowLabel.MouseDown += Drag;
            statusLabel.MouseDown += Drag;
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (!AllowClose) { e.Cancel = true; Hide(); } };
        }

        private void Drag(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Native.ReleaseCapture();
            Native.SendMessage(Handle, 0x00A1, new IntPtr(2), IntPtr.Zero);
        }

        public void ShowReading(string value, string trend, DateTime time, Color color, bool stale)
        {
            BackColor = color;
            displayValue = value;
            displayTrend = trend;
            displayStatus = stale ? "данные устарели · " + time.ToString("HH:mm") : "обновлено " + time.ToString("HH:mm");
            Invalidate();
        }

        public void ShowError(string message)
        {
            BackColor = Color.FromArgb(90, 90, 95);
            displayValue = "!";
            displayTrend = "";
            displayStatus = message;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
            using (StringFormat center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (Brush white = new SolidBrush(BackColor == Color.Gold ? Color.Black : Color.White))
            using (Font valueFont = new Font("Segoe UI", 40, FontStyle.Bold, GraphicsUnit.Pixel))
            using (Font arrowFont = new Font("Segoe UI Symbol", 32, FontStyle.Regular, GraphicsUnit.Pixel))
            {
                if (string.IsNullOrEmpty(displayTrend))
                    e.Graphics.DrawString(displayValue, valueFont, white, new RectangleF(8, 35, 134, 80), center);
                else
                {
                    e.Graphics.DrawString(displayValue, valueFont, white, new RectangleF(8, 35, 98, 80), center);
                    e.Graphics.DrawString(displayTrend, arrowFont, white, new RectangleF(105, 35, 37, 80), center);
                }
            }
        }
    }

    internal sealed class LoginForm : Form
    {
        private readonly TextBox email;
        private readonly TextBox password;
        private readonly CheckBox remember;
        public string EmailValue { get { return email.Text.Trim(); } }
        public string PasswordValue { get { return password.Text; } }
        public bool RememberPassword { get { return remember.Checked; } }

        public LoginForm(string currentEmail)
        {
            Text = "Подключение LibreLinkUp";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(460, 330);
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            TopMost = true;
            Label title = MakeLabel("Подключение аккаунта родителя", 20, 18, 410, 30, 12, true);
            Label info = MakeLabel("Используйте аккаунт LibreLinkUp, который уже видит показатели. Пароль шифруется Windows и остаётся на этом компьютере.", 20, 54, 420, 48, 9, false);
            Controls.Add(title); Controls.Add(info);
            Controls.Add(MakeLabel("E-mail LibreLinkUp", 20, 112, 200, 22, 9, false));
            email = new TextBox(); email.Text = currentEmail ?? ""; email.SetBounds(20, 136, 420, 28); Controls.Add(email);
            Controls.Add(MakeLabel("Пароль LibreLinkUp", 20, 172, 200, 22, 9, false));
            password = new TextBox(); password.UseSystemPasswordChar = true; password.SetBounds(20, 196, 420, 28); Controls.Add(password);
            remember = new CheckBox(); remember.Text = "Запомнить на этом компьютере"; remember.Checked = true; remember.SetBounds(20, 238, 270, 24); Controls.Add(remember);
            Button ok = new Button(); ok.Text = "Подключить"; ok.DialogResult = DialogResult.OK; ok.SetBounds(320, 282, 120, 34); Controls.Add(ok); AcceptButton = ok;
            Button cancel = new Button(); cancel.Text = "Отмена"; cancel.DialogResult = DialogResult.Cancel; cancel.SetBounds(190, 282, 120, 34); Controls.Add(cancel); CancelButton = cancel;
            FormClosing += delegate(object sender, FormClosingEventArgs e) { if (DialogResult == DialogResult.OK && (string.IsNullOrWhiteSpace(email.Text) || string.IsNullOrWhiteSpace(password.Text))) { MessageBox.Show("Введите e-mail и пароль LibreLinkUp.", "GlucoTray", MessageBoxButtons.OK, MessageBoxIcon.Warning); e.Cancel = true; } };
        }

        public void ClearPassword() { password.Clear(); }
        private static Label MakeLabel(string text, int x, int y, int w, int h, float size, bool bold)
        {
            Label label = new Label(); label.Text = text; label.SetBounds(x, y, w, h); label.Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular); return label;
        }
    }

    internal sealed class PatientForm : Form
    {
        private readonly ComboBox combo;
        private PatientForm(List<Patient> patients)
        {
            Text = "Выбор пользователя"; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(380, 145); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; TopMost = true;
            Label label = new Label(); label.Text = "Кого показывать в GlucoTray"; label.SetBounds(18, 18, 340, 24); Controls.Add(label);
            combo = new ComboBox(); combo.DropDownStyle = ComboBoxStyle.DropDownList; combo.SetBounds(18, 48, 344, 28); foreach (Patient p in patients) combo.Items.Add(p); combo.SelectedIndex = 0; Controls.Add(combo);
            Button ok = new Button(); ok.Text = "Выбрать"; ok.DialogResult = DialogResult.OK; ok.SetBounds(262, 94, 100, 32); Controls.Add(ok); AcceptButton = ok;
        }
        public static Patient SelectPatient(List<Patient> patients) { using (PatientForm form = new PatientForm(patients)) return form.ShowDialog() == DialogResult.OK ? form.combo.SelectedItem as Patient : null; }
    }

    internal sealed class SettingsForm : Form
    {
        private readonly NumericUpDown low;
        private readonly NumericUpDown high;
        private readonly NumericUpDown lowWarning;
        private readonly NumericUpDown highWarning;
        private readonly NumericUpDown stale;
        private readonly CheckBox notifications;
        private readonly CheckBox sound;
        public SettingsForm(AppSettings settings)
        {
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 13, FontStyle.Regular, GraphicsUnit.Pixel);
            Text = "Цвета и сигналы · ммоль/л"; StartPosition = FormStartPosition.CenterScreen; ClientSize = new Size(460, 420); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; TopMost = true;
            Label title = new Label(); title.Text = "Подтвердите свои пороги"; title.Font = new Font("Segoe UI", 18, FontStyle.Bold, GraphicsUnit.Pixel); title.SetBounds(20, 15, 420, 30); Controls.Add(title);
            Label note = new Label(); note.Text = "Значения ниже — пример, не медицинская рекомендация.\nВыберите пороги, согласованные с врачом."; note.SetBounds(20, 48, 420, 40); Controls.Add(note);
            Controls.Add(LabelAt("Красный: значение ≤", 20, 100)); low = NumberAt(310, 96, 0.1m, 40m, (decimal)settings.LowThreshold); Controls.Add(low);
            Controls.Add(LabelAt("Жёлтый снизу: до (включительно)", 20, 142)); lowWarning = NumberAt(310, 138, 0.1m, 40m, (decimal)settings.LowWarning); Controls.Add(lowWarning);
            Controls.Add(LabelAt("Жёлтый сверху: от (включительно)", 20, 184)); highWarning = NumberAt(310, 180, 0.1m, 40m, (decimal)settings.HighWarning); Controls.Add(highWarning);
            Controls.Add(LabelAt("Красный: значение ≥", 20, 226)); high = NumberAt(310, 222, 0.1m, 40m, (decimal)settings.HighThreshold); Controls.Add(high);
            Controls.Add(LabelAt("Данные устарели через, минут", 20, 268)); stale = NumberAt(310, 264, 5, 60, settings.StaleMinutes); stale.DecimalPlaces = 0; stale.Increment = 1; Controls.Add(stale);
            notifications = new CheckBox(); notifications.Text = "Показывать уведомления Windows"; notifications.Checked = settings.NotificationsEnabled; notifications.SetBounds(20, 307, 400, 24); Controls.Add(notifications);
            sound = new CheckBox(); sound.Text = "Подавать звуковой сигнал"; sound.Checked = settings.SoundEnabled; sound.SetBounds(20, 336, 400, 24); Controls.Add(sound);
            Button ok = new Button(); ok.Text = "Сохранить"; ok.DialogResult = DialogResult.OK; ok.SetBounds(320, 378, 110, 32); Controls.Add(ok); AcceptButton = ok;
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (DialogResult == DialogResult.OK && !ReadingRules.ValidThresholds((double)low.Value, (double)lowWarning.Value, (double)highWarning.Value, (double)high.Value))
                { e.Cancel = true; MessageBox.Show("Пороги должны идти строго по возрастанию сверху вниз.", "Проверьте пороги", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
        }
        public void Apply(AppSettings settings) { settings.LowThreshold = (double)low.Value; settings.LowWarning = (double)lowWarning.Value; settings.HighWarning = (double)highWarning.Value; settings.HighThreshold = (double)high.Value; settings.ThresholdsConfirmed = true; settings.StaleMinutes = (int)stale.Value; settings.NotificationsEnabled = notifications.Checked; settings.SoundEnabled = sound.Checked; }
        private static Label LabelAt(string text, int x, int y) { Label label = new Label(); label.Text = text; label.SetBounds(x, y, 250, 26); return label; }
        private static NumericUpDown NumberAt(int x, int y, decimal min, decimal max, decimal value) { NumericUpDown n = new NumericUpDown(); n.Minimum = min; n.Maximum = max; n.DecimalPlaces = 1; n.Increment = 0.1m; n.Value = Math.Max(min, Math.Min(max, value)); n.SetBounds(x, y, 120, 28); return n; }
    }

    internal static class IconFactory
    {
        public static Icon Create(Color color, string text)
        {
            Bitmap bitmap = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(bitmap))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                g.Clear(Color.Transparent);
                using (Brush brush = new SolidBrush(color)) g.FillEllipse(brush, 1, 1, 30, 30);
                using (Pen pen = new Pen(Color.White, 2)) g.DrawEllipse(pen, 2, 2, 28, 28);
                using (Font font = new Font("Segoe UI", text.Length <= 3 ? 14f : 11f, FontStyle.Bold, GraphicsUnit.Pixel))
                using (Brush brush = new SolidBrush(color == Color.Gold ? Color.Black : Color.White))
                using (StringFormat format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString(text, font, brush, new RectangleF(1, 1, 30, 30), format);
            }
            IntPtr handle = bitmap.GetHicon();
            try { return (Icon)Icon.FromHandle(handle).Clone(); }
            finally { Native.DestroyIcon(handle); bitmap.Dispose(); }
        }
    }

    internal static class Native
    {
        [DllImport("user32.dll")] internal static extern bool DestroyIcon(IntPtr handle);
        [DllImport("user32.dll")] internal static extern bool ReleaseCapture();
        [DllImport("user32.dll")] internal static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
    }
}
