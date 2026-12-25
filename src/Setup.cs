using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;

namespace Kotik
{
    /// <summary>Установка и удаление. Установщик — это сама программа под именем «Mursor-Setup.exe». Права администратора не нужны.</summary>
    static class Setup
    {
        public const string Title = "Мурсор", Short = "Mursor", Version = "1.0";
        const string Gone = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Mursor";
        public const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
        /// <summary>Убирает папку, только если в ней ничего нет.</summary>
        static void Empty(string dir) { try { if (Directory.Exists(dir) && Directory.GetFileSystemEntries(dir).Length == 0) Directory.Delete(dir); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

        public static string Home { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\Mursor"); } }
        static string Target { get { return Path.Combine(Home, "Mursor.exe"); } }
        static string Menu { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Title + ".lnk"); } }
        static string Desk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Title + ".lnk"); } }

        /// <summary>true — это был запуск установщика, кота показывать не нужно.</summary>
        public static bool Run(string[] args)
        {
            string a = args.Length > 0 ? args[0] : ""; bool quiet = args.Length > 1 && args[1] == "--quiet";
            if (a == "--uninstall") { if (quiet) Remove(false); else Ask(false); return true; }
            if (a == "--install" || args.Length == 0 && Path.GetFileName(Me).IndexOf("setup", StringComparison.OrdinalIgnoreCase) >= 0) { if (quiet) Put(false, false); else Ask(true); return true; }
            return false;
        }

        /// <summary>Просит работающего кота сохраниться и уйти, чтобы заменить файл.</summary>
        static void Quit()
        {
            EventWaitHandle e; if (EventWaitHandle.TryOpenExisting("Mursor.Quit", out e)) using (e) e.Set();
            for (int i = 0; i < 40; i++) { Mutex m; if (!Mutex.TryOpenExisting("Mursor.OneCat", out m)) return; m.Dispose(); Thread.Sleep(150); }
            throw new IOException("Котик ещё работает. Выберите в его меню «Выход» и попробуйте снова.");
        }

        static void Put(bool desk, bool auto)
        {
            Quit(); Directory.CreateDirectory(Home); File.Copy(Me, Target, true);
            File.SetAttributes(Target, FileAttributes.Normal);
            Link(Menu); if (desk) Link(Desk);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(Gone))
            {
                k.SetValue("DisplayName", Title); k.SetValue("DisplayVersion", Version); k.SetValue("DisplayIcon", Target); k.SetValue("InstallLocation", Home);
                k.SetValue("UninstallString", "\"" + Target + "\" --uninstall"); k.SetValue("QuietUninstallString", "\"" + Target + "\" --uninstall --quiet");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Target).Length / 1024), RegistryValueKind.DWord); k.SetValue("NoModify", 1, RegistryValueKind.DWord); k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            if (auto) using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) k.SetValue(Short, "\"" + Target + "\"");
        }

        static void Link(string file)
        {
            Type t = Type.GetTypeFromProgID("WScript.Shell"); object shell = Activator.CreateInstance(t);
            object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { file }); Type lt = l.GetType();
            lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { Target }); lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { Home });
            lt.InvokeMember("Description", BindingFlags.SetProperty, null, l, new object[] { "Котик, который живёт на экране" }); lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }

        static void Remove(bool memory)
        {
            Quit(); File.Delete(Menu); File.Delete(Desk);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey)) if ((k.GetValue(Short) as string ?? "").IndexOf(Target, StringComparison.OrdinalIgnoreCase) >= 0) k.DeleteValue(Short, false);
            Registry.CurrentUser.DeleteSubKeyTree(Gone, false);
            if (Directory.Exists(Memory.SharedBrain)) Directory.Delete(Memory.SharedBrain, true); // нейронка занимает 3 ГБ
            if (memory && File.Exists(Memory.Shared)) File.Delete(Memory.Shared);
            Empty(Path.GetDirectoryName(Memory.Shared)); Empty(Path.GetDirectoryName(Memory.SharedBrain));
            // Работающая программа не может стереть себя сама: это делает системная команда, как только закроется окно. Папка удаляется, только если пуста.
            Process.Start(new ProcessStartInfo("cmd.exe", "/c \"for /l %i in (1,1,900) do (del /q \"" + Target + "\" >nul 2>&1 & (if not exist \"" + Target + "\" (rmdir \"" + Home + "\" & exit)) & ping -n 2 127.0.0.1 >nul)\"") { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }

        static void Ask(bool install) { Window w = Build(install); new Application().Run(w); }

        public static Window Build(bool install)
        {
            var w = new Window { Title = install ? "Установка: " + Title : "Удаление: " + Title, SizeToContent = SizeToContent.WidthAndHeight, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen, Background = Look.Paper, FontFamily = new FontFamily("Segoe UI"), FontSize = 14, Foreground = Look.Ink, Resources = Look.Dress(), Icon = Art.Portrait(0) };
            var p = new StackPanel { Width = 380, Margin = new Thickness(26, 22, 26, 24) };
            var pic = new System.Windows.Shapes.Ellipse { Width = 112, Height = 112, Fill = new ImageBrush(Art.Portrait(0)) }; var disc = new System.Windows.Shapes.Ellipse { Width = 112, Height = 112, Fill = Look.Sky };
            var both = new Grid { HorizontalAlignment = HorizontalAlignment.Center }; both.Children.Add(disc); both.Children.Add(pic); p.Children.Add(both);
            TextBlock head = Look.Text(install ? Title : "Удалить «" + Title + "»?", 25, Look.Ink, true); head.HorizontalAlignment = HorizontalAlignment.Center; head.Margin = new Thickness(0, 8, 0, 2); p.Children.Add(head);
            TextBlock note = Look.Text(install ? "Котик, который живёт на экране: ходит по окнам, играет с курсором, просит поесть и болтает." : "Котик уйдёт с этого компьютера.", 14, Look.Faint, false); note.TextAlignment = TextAlignment.Center; note.Margin = new Thickness(0, 0, 0, 14); p.Children.Add(note);
            var one = new CheckBox { Content = install ? "Ярлык на рабочем столе" : "Стереть и память: кличку, настройки", IsChecked = install }; p.Children.Add(one);
            var two = new CheckBox { Content = "Запускать вместе с Windows", IsChecked = true }; if (install) p.Children.Add(two);
            var go = new Button { Content = install ? "Установить" : "Удалить", FontSize = 16, FontWeight = FontWeights.SemiBold, Background = Look.Of("#F8BF87"), Padding = new Thickness(20, 9, 20, 11), Margin = new Thickness(0, 16, 0, 0), IsDefault = install }; p.Children.Add(go);
            bool done = false;
            go.Click += delegate
            {
                if (done) { w.Close(); return; }
                try
                {
                    if (install) { Put(one.IsChecked == true, two.IsChecked == true); Process.Start("explorer.exe", "\"" + Target + "\""); } else Remove(one.IsChecked == true);
                    done = true; head.Text = install ? "Котик уже на экране" : "Котик ушёл"; note.Text = install ? "Правый клик по нему открывает меню. Там же настройки и кличка." : "Если соскучишься, просто запусти установщик снова.";
                    one.Visibility = two.Visibility = Visibility.Collapsed; go.Content = "Готово";
                }
                catch (Exception x) { note.Text = "Не получилось: " + x.Message; }
            };
            w.Content = p; return w;
        }
    }
}
