using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Controls;

namespace Kotik
{
    /// <summary>Проверка новой версии. Спрашивает GitHub только по кнопке и сама ничего не скачивает и не ставит.</summary>
    public static class Update
    {
        const string Ask = "https://api.github.com/repos/roverskiy/mursor/releases/latest", Page = "https://github.com/roverskiy/mursor/releases/latest";

        /// <summary>Номер из ответа GitHub, если он новее нашего, иначе null. Непонятный ответ — исключение.</summary>
        public static string Newer(string json, string mine)
        {
            Match m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?(\\d+(\\.\\d+){1,3})\""); if (!m.Success) throw new FormatException();
            return new Version(m.Groups[1].Value) > new Version(mine) ? m.Groups[1].Value : null;
        }

        static string Load()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var q = (HttpWebRequest)WebRequest.Create(Ask); q.UserAgent = "desktop-app"; q.Accept = "application/vnd.github+json"; q.Timeout = q.ReadWriteTimeout = 12000;
            using (WebResponse a = q.GetResponse()) using (var r = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) return r.ReadToEnd();
        }

        public static Button Make()
        {
            string found = null; var b = new Button { Content = Lang.T("Проверить обновления"), ToolTip = Lang.F("Сейчас стоит версия {0}", Setup.Version) };
            b.Click += delegate
            {
                if (found != null) { try { Process.Start(Page); } catch (Exception) { b.Content = Lang.T("Браузер не открылся"); } return; }
                b.IsEnabled = false; b.Content = Lang.T("Проверяю…");
                ThreadPool.QueueUserWorkItem(delegate
                {
                    string news = null, text;
                    try { news = Newer(Load(), Setup.Version); text = news == null ? Lang.F("Версия {0} — последняя", Setup.Version) : Lang.F("Открыть версию {0}", news); }
                    catch (Exception) { text = Lang.T("Нет связи, ещё раз?"); }
                    b.Dispatcher.BeginInvoke(new Action(delegate { found = news; b.Content = text; b.IsEnabled = true; if (news != null) b.ToolTip = Lang.T("Откроется страница загрузки на GitHub"); }));
                });
            };
            return b;
        }
    }
}
