// Copyright (c) 2026 Камелина Ольга Сергеевна.
// Per-user GlucoTray installer. No PowerShell or administrator privileges.
using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("GlucoTray Setup")]
[assembly: AssemblyVersion("0.3.3.0")]
[assembly: AssemblyFileVersion("0.3.3.0")]
[assembly: AssemblyCompany("Камелина Ольга Сергеевна")]
[assembly: AssemblyCopyright("© 2026 Камелина Ольга Сергеевна")]

internal static class Setup
{
    private static readonly string Target = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlucoTray", "App");
    private const string UninstallKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\GlucoTray";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static string Exe { get { return Path.Combine(Target, "GlucoTray.exe"); } }
    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        try
        {
            if (Array.IndexOf(args, "--render-preview") >= 0)
            {
                using (Wizard wizard = new Wizard())
                {
                    wizard.Show(); Application.DoEvents();
                    using (Bitmap image = new Bitmap(wizard.Width, wizard.Height))
                    { wizard.DrawToBitmap(image, new Rectangle(Point.Empty, image.Size)); image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Setup-preview.png")); }
                    wizard.Close();
                }
                return 0;
            }
            if (Array.IndexOf(args, "--self-test") >= 0)
            {
                string test = Path.Combine(Path.GetTempPath(), "GlucoTray-Setup-Test-" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(test);
                try
                {
                    Extract("GlucoTray.exe", Path.Combine(test, "GlucoTray.exe"));
                    Extract("README.txt", Path.Combine(test, "README.txt"));
                    Shortcut(Path.Combine(test, "Test.lnk"));
                    if (!File.Exists(Path.Combine(test, "Test.lnk"))) throw new Exception("Shortcut test failed");
                    string startupLink = Path.Combine(test, "Startup.lnk");
                    ConfigureStartupShortcut(startupLink, true);
                    Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                    object shell = Activator.CreateInstance(shellType);
                    object link = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { startupLink });
                    try {
                        Type t = link.GetType();
                        if ((string)t.InvokeMember("TargetPath", BindingFlags.GetProperty, null, link, null) != Exe ||
                            (string)t.InvokeMember("Arguments", BindingFlags.GetProperty, null, link, null) != "--autostart" ||
                            (string)t.InvokeMember("WorkingDirectory", BindingFlags.GetProperty, null, link, null) != Target)
                            throw new Exception("Startup shortcut properties failed");
                    } finally { System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link); System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell); }
                    ConfigureStartupShortcut(startupLink, false);
                    if (File.Exists(startupLink)) throw new Exception("Startup disable failed");
                    ProcessStartInfo start = new ProcessStartInfo(Path.Combine(test, "GlucoTray.exe"), "--self-test");
                    start.UseShellExecute = false; start.CreateNoWindow = true;
                    using (Process p = Process.Start(start)) { if (!p.WaitForExit(20000)) throw new Exception("Test timeout"); if (p.ExitCode != 0) throw new Exception("Payload self-test failed"); }
                    Console.WriteLine("SETUP_PAYLOAD_TEST_OK");
                }
                finally { File.Delete(Path.Combine(test, "Test.lnk")); File.Delete(Path.Combine(test, "GlucoTray.exe")); File.Delete(Path.Combine(test, "README.txt")); Directory.Delete(test, false); }
                return 0;
            }
            if (Array.IndexOf(args, "--uninstall") >= 0)
            {
                if (MessageBox.Show("Удалить приложение GlucoTray? Сохранённый аккаунт и настройки останутся для повторной установки.", "Удаление GlucoTray", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return 0;
                EnsureClosed();
                string temporary = Path.Combine(Path.GetTempPath(), "GlucoTray-Uninstall-" + Guid.NewGuid().ToString("N") + ".exe");
                File.Copy(Application.ExecutablePath, temporary);
                Process.Start(new ProcessStartInfo(temporary, "--remove") { UseShellExecute = false, CreateNoWindow = true });
                return 0;
            }
            if (Array.IndexOf(args, "--remove") >= 0) { Remove(); return 0; }
            Application.Run(new Wizard());
            return 0;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "GlucoTray", MessageBoxButtons.OK, MessageBoxIcon.Error); return 1; }
    }
    private static void Extract(string name, string destination)
    {
        using (Stream source = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
        {
            if (source == null) throw new Exception("В установщике отсутствует файл: " + name);
            using (FileStream output = new FileStream(destination, FileMode.Create, FileAccess.Write)) source.CopyTo(output);
        }
    }
    private static void EnsureClosed()
    {
        Mutex instance;
        if (Mutex.TryOpenExisting(@"Local\GlucoTray.SingleInstance", out instance))
        { instance.Dispose(); throw new Exception("Сначала закройте GlucoTray: правый щелчок по значку возле часов → Выход. Затем повторите действие."); }
    }
    private static void Shortcut(string path, string arguments = "")
    {
        Type type = Type.GetTypeFromProgID("WScript.Shell");
        object shell = Activator.CreateInstance(type);
        object link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { path });
        Type linkType = link.GetType();
        linkType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Exe });
        linkType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Target });
        linkType.InvokeMember("Arguments", BindingFlags.SetProperty, null, link, new object[] { arguments });
        linkType.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(link);
        System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
    }
    private static void ConfigureStartupShortcut(string path, bool enabled)
    {
        if (enabled) Shortcut(path, "--autostart");
        else if (File.Exists(path)) File.Delete(path);
    }
    private static void Install(bool desktop, bool startup)
    {
        EnsureClosed();
        Directory.CreateDirectory(Target);
        // Extract the payload to a staging file before replacing the previous executable.
        string staged = Path.Combine(Target, "GlucoTray.new");
        Extract("GlucoTray.exe", staged);
        if (File.Exists(Exe)) File.Copy(Exe, Path.Combine(Target, "GlucoTray.previous"), true);
        File.Copy(staged, Exe, true); File.Delete(staged);
        Extract("README.txt", Path.Combine(Target, "README.txt"));
        string uninstaller = Path.Combine(Target, "Uninstall.exe");
        if (!string.Equals(Application.ExecutablePath, uninstaller, StringComparison.OrdinalIgnoreCase)) File.Copy(Application.ExecutablePath, uninstaller, true);
        Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "GlucoTray.lnk"));
        if (desktop) Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "GlucoTray.lnk"));
        if (StartupTask("/Query /TN GlucoTray-Autostart") && !StartupTask("/Delete /TN GlucoTray-Autostart /F"))
            throw new Exception("Не удалось убрать прежнюю задачу автозапуска.");
        ConfigureStartupShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GlucoTray.lnk"), startup);
        using (RegistryKey run = Registry.CurrentUser.CreateSubKey(RunKey)) { run.DeleteValue("GlucoTray", false); }
        string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GlucoTray.cmd");
        if (File.Exists(legacy)) File.Delete(legacy);
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(UninstallKey))
        {
            key.SetValue("DisplayName", "GlucoTray 0.3.3 beta"); key.SetValue("DisplayVersion", "0.3.3");
            key.SetValue("Publisher", "Камелина Ольга Сергеевна"); key.SetValue("InstallLocation", Target);
            key.SetValue("DisplayIcon", Exe); key.SetValue("UninstallString", "\"" + uninstaller + "\" --uninstall");
            key.SetValue("NoModify", 1); key.SetValue("NoRepair", 1);
        }
    }
    private static bool StartupTask(string arguments)
    {
        ProcessStartInfo info = new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "schtasks.exe"), arguments);
        info.UseShellExecute = false; info.CreateNoWindow = true;
        using (Process p = Process.Start(info)) { p.WaitForExit(); return p.ExitCode == 0; }
    }
    private static void Remove()
    {
        EnsureClosed();
        if (StartupTask("/Query /TN GlucoTray-Autostart") && !StartupTask("/Delete /TN GlucoTray-Autostart /F")) throw new Exception("Не удалось удалить задачу автозапуска.");
        using (RegistryKey run = Registry.CurrentUser.OpenSubKey(RunKey, true)) { if (run != null) run.DeleteValue("GlucoTray", false); }
        Registry.CurrentUser.DeleteSubKeyTree(UninstallKey, false);
        File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GlucoTray.cmd"));
        File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "GlucoTray.lnk"));
        File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "GlucoTray.lnk"));
        File.Delete(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "GlucoTray.lnk"));
        foreach (string name in new[] { "GlucoTray.exe", "GlucoTray.previous", "README.txt", "GlucoTray.new" }) File.Delete(Path.Combine(Target, name));
        string uninstall = Path.Combine(Target, "Uninstall.exe");
        for (int i = 0; i < 20; i++) { try { File.Delete(uninstall); break; } catch (IOException) { Thread.Sleep(100); } }
        if (Directory.Exists(Target) && Directory.GetFileSystemEntries(Target).Length == 0) Directory.Delete(Target, false);
        MessageBox.Show("GlucoTray удалён. Аккаунт и настройки сохранены в папке GlucoTray текущего пользователя.", "GlucoTray");
    }
    private sealed class Wizard : Form
    {
        private readonly CheckBox startup = new CheckBox();
        private readonly CheckBox desktop = new CheckBox();
        private readonly CheckBox launch = new CheckBox();
        private readonly Button install = new Button();
        public Wizard()
        {
            Text = "Установка GlucoTray 0.3.3 beta"; ClientSize = new Size(540, 350); StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            Font = new Font("Segoe UI", 14, FontStyle.Regular, GraphicsUnit.Pixel); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = false;
            Label title = new Label { Text = "GlucoTray — сахар на компьютере", Font = new Font("Segoe UI", 20, FontStyle.Bold, GraphicsUnit.Pixel), AutoSize = false };
            title.SetBounds(24, 20, 490, 40); Controls.Add(title);
            Label info = new Label { Text = "Неофициальная тестовая версия. Не заменяет основное приложение и его уведомления.\n\nУстановка только для вашей учётной записи Windows. Сохранённый аккаунт при обновлении не удаляется." };
            info.SetBounds(24, 70, 490, 100); Controls.Add(info);
            startup.Text = "Запускать при входе в Windows"; startup.Checked = true; startup.SetBounds(24, 180, 480, 28); Controls.Add(startup);
            desktop.Text = "Создать ярлык на рабочем столе"; desktop.Checked = true; desktop.SetBounds(24, 212, 480, 28); Controls.Add(desktop);
            launch.Text = "Открыть после установки"; launch.Checked = true; launch.SetBounds(24, 244, 480, 28); Controls.Add(launch);
            install.Text = "Установить"; install.SetBounds(380, 297, 135, 35); Controls.Add(install);
            install.Click += delegate {
                install.Enabled = false;
                try { Install(desktop.Checked, startup.Checked); MessageBox.Show("Установка завершена. При первом запуске подтвердите цветовые пороги.", "GlucoTray"); if (launch.Checked) Process.Start(Exe); Close(); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Установка не завершена", MessageBoxButtons.OK, MessageBoxIcon.Error); install.Enabled = true; }
            };
        }
    }
}
