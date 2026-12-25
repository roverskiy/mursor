using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace Kotik
{
    /// <summary>Настоящий разговор со своей нейронкой: Talk.exe папка файл-модели</summary>
    static class Talk
    {
        static string Sum(byte[] b) { using (var h = System.Security.Cryptography.SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant(); }
        static string Get(Brain b) { string e = "?"; using (var w = new System.Threading.ManualResetEvent(false)) { b.Fetch(delegate(string x) { e = x; w.Set(); }); w.WaitOne(40000); } return e; }

        /// <summary>Скачивание: сервер обрывает связь на середине, потом присылает испорченный файл.</summary>
        static void Fetch(string home)
        {
            byte[] zip, model = new byte[3000000]; new Random(1).NextBytes(model); byte[] sent = model; int cuts = 0, resumed = 0;
            using (var m = new System.IO.MemoryStream()) { using (var z = new System.IO.Compression.ZipArchive(m, System.IO.Compression.ZipArchiveMode.Create, true)) using (var s = z.CreateEntry("llama-server.exe").Open()) s.Write(model, 0, 1000); zip = m.ToArray(); }
            var l = new System.Net.HttpListener(); l.Prefixes.Add("http://localhost:18735/"); l.Start();
            new System.Threading.Thread(delegate()
            {
                while (true)
                {
                    System.Net.HttpListenerContext c; try { c = l.GetContext(); } catch (Exception) { return; }
                    byte[] f = c.Request.Url.AbsolutePath.EndsWith("zip") ? zip : sent; string range = c.Request.Headers["Range"]; int from = range == null ? 0 : int.Parse(range.Substring(6).TrimEnd('-'));
                    if (from > 0) { resumed++; c.Response.StatusCode = 206; } c.Response.ContentLength64 = f.Length - from; bool cut = f == model && cuts++ < 2;
                    try { c.Response.OutputStream.Write(f, from, cut ? (f.Length - from) / 2 : f.Length - from); if (cut) c.Response.Abort(); else c.Response.Close(); } catch (Exception) { }
                }
            }) { IsBackground = true }.Start();
            var b = new Brain(home); b.Motor = new Brain.Part { Url = "http://localhost:18735/e.zip", Hash = Sum(zip), Size = zip.Length }; b.Weights = new Brain.Part { Url = "http://localhost:18735/m.gguf", Hash = Sum(model), Size = model.Length }; b.ModelFile = System.IO.Path.Combine(home, "m.gguf");
            string e = Get(b); Console.WriteLine((e == null && b.Ready && resumed > 0 && b.Progress == 1 ? "ок      " : "ОШИБКА  ") + "обрыв связи: докачал с места обрыва, продолжений " + resumed + " " + e);
            b.Erase(); Console.WriteLine((!System.IO.Directory.Exists(home) ? "ок      " : "ОШИБКА  ") + "нейронка стирается с диска");
            sent = new byte[model.Length]; e = Get(b); Console.WriteLine((e != null && !b.Ready ? "ок      " : "ОШИБКА  ") + "подменённый файл не принят: " + e); b.Erase(); l.Stop();
        }

        static void Main(string[] a)
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8; if (a[0] == "--fetch") { Fetch(a[1]); return; }
            using (var b = new Brain(a[0]) { ModelFile = a[1], Extra = a.Length > 2 ? a[2] : "" })
            {
                var m = new Memory(); m.Owner = "Саша"; m.Facts.Add("хозяин любит рыбалку"); var mind = new Mind(m); var cat = new Cat(1); string err; var w = Stopwatch.StartNew(); var times = new List<double>(); int good = 0, asked = 0;
                Reply r = b.Ask(mind.LocalRequest("привет", cat), out err); Console.WriteLine("пробуждение и первый ответ: " + w.ElapsedMilliseconds + " мс  " + (r == null ? err : r.Say)); if (r == null) return;
                string[] q = { "Привет! Как дела?|none", "сколько будет семь плюс пять?|none", "какая столица Франции?|none", "мне сегодня грустно|none", "почему небо голубое?|none", "расскажи шутку|none", "как думаешь, что подарить маме на день рождения?|none", "что у меня открыто на экране?|none", "что я люблю делать?|none", "сколько дней в неделе?|none", "сколько лап у кошки?|none", "ты настоящий кот?|none", "переведи на английский: кошка спит|none", "спасибо, ты молодец|none" };
                foreach (string line in q)
                {
                    string[] p = line.Split('|'); w.Restart(); r = b.Ask(mind.LocalRequest(p[0], cat), out err); times.Add(w.ElapsedMilliseconds); asked++;
                    if (r == null) { Console.WriteLine("ОШИБКА " + p[0] + ": " + err); continue; }
                    if (r.Action == p[1]) good++; mind.Keep(p[0], r.Say); Console.WriteLine("— " + p[0] + "\n   " + r.Say + "  [" + r.Action + (r.Action == p[1] ? "" : ", ждали " + p[1]) + "] " + w.ElapsedMilliseconds + " мс");
                }
                times.Sort(); Process s = Process.GetProcessById(b.Pid); Console.WriteLine("действия " + good + " из " + asked + ", обычный ответ " + times[times.Count / 2] + " мс, самый долгий " + times[times.Count - 1] + " мс, память " + s.WorkingSet64 / 1048576 + " МБ");
                int id = b.Pid; b.Rest = 1; System.Threading.Thread.Sleep(5500); bool gone = false; w.Restart(); while (!gone && w.ElapsedMilliseconds < 9000) { try { Process.GetProcessById(id).Dispose(); System.Threading.Thread.Sleep(100); } catch (ArgumentException) { gone = true; } } Console.WriteLine(gone ? "после молчания выгрузилась" : "ОШИБКА: осталась в памяти");
            }
        }
    }
}
