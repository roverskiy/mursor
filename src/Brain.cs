using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace Kotik
{
    /// <summary>Своя нейронка кота: llama.cpp и небольшая модель. Работает на этом компьютере, без интернета. Запускается, когда с котом заговорили, и уходит из памяти, когда разговор окончен.</summary>
    public sealed class Brain : IDisposable
    {
        public sealed class Part { public string Url, Hash; public long Size; public string Name { get { return Url.Substring(Url.LastIndexOf('/') + 1); } } }
        // Адреса закреплены за точными версиями, а суммы проверяются: подменённый или битый файл не запустится
        public static readonly Part Engine = new Part { Url = "https://github.com/ggml-org/llama.cpp/releases/download/b13708/llama-b13708-bin-win-vulkan-x64.zip", Hash = "0a3da03bb171c3e587044b727765617c1822f0198318dd86b9f4476a761bb680", Size = 31191924 };
        public static readonly Part Model = new Part { Url = "https://huggingface.co/ggml-org/Qwen3.5-4B-GGUF/resolve/8d43d974efc48399cb58957ad49c8b26bf5a109c/Qwen3.5-4B-Q4_K_M.gguf", Hash = "217002fa8008ef4fc6d548353a3aebef055a96e6ff8e0e2c0953ef8254a89c14", Size = 3032091584 };
        public Part Motor = Engine, Weights = Model; // в проверках подменяются маленькими файлами
        public long Total { get { return Motor.Size + Weights.Size; } }

        public readonly string Home; public string ModelFile; public string Extra = ""; public double Rest = 180; // сколько секунд молчания до выгрузки
        readonly object gate = new object(); Process server; int port; string pass; DateTime used; Timer nap; volatile bool stop, busy; long got; IntPtr job;
        public Brain(string home) { Home = home; ModelFile = Path.Combine(home, Model.Name); }

        string Exe { get { return Path.Combine(Home, @"engine\llama-server.exe"); } }
        public bool Ready { get { return File.Exists(Exe) && File.Exists(ModelFile); } }
        public bool Loading { get { return busy; } }
        public double Progress { get { return Math.Min(1, Interlocked.Read(ref got) / (double)Total); } }
        public bool Awake { get { lock (gate) return server != null && !server.HasExited; } }
        public int Pid { get { lock (gate) return Awake ? server.Id : 0; } }

        // ---------- Скачивание ----------

        public void Cancel() { stop = true; }

        /// <summary>Скачивает в фоне. Прерванное продолжается с того же места. done получает null или причину неудачи.</summary>
        public void Fetch(Action<string> done)
        {
            if (busy) return; busy = true; stop = false; Interlocked.Exchange(ref got, 0);
            var t = new Thread(delegate()
            {
                string error = null;
                try
                {
                    Directory.CreateDirectory(Home); string root = Path.GetPathRoot(Path.GetFullPath(Home));
                    if (new DriveInfo(root).AvailableFreeSpace < Total + 500000000L) throw new IOException(Lang.F("на диске {0} мало места, нужно около {1} ГБ", root, Math.Ceiling((Total + 500000000L) / 1e9)));
                    if (File.Exists(Exe)) Interlocked.Add(ref got, Motor.Size);
                    else
                    {
                        string zip = Take(Motor);
                        string raw = Path.Combine(Home, "engine.new"), engine = Path.Combine(Home, "engine"); if (Directory.Exists(raw)) Directory.Delete(raw, true);
                        ZipFile.ExtractToDirectory(zip, raw); if (Directory.Exists(engine)) Directory.Delete(engine, true); Directory.Move(raw, engine); File.Delete(zip);
                    }
                    Take(Weights);
                }
                catch (OperationCanceledException) { error = ""; }
                catch (WebException) { error = Lang.T("нет связи, попробуй ещё раз: скачивание продолжится с того же места"); }
                catch (Exception e) { error = e.Message; }
                busy = false; done(error);
            }) { IsBackground = true };
            t.Start();
        }

        string Take(Part p)
        {
            string file = Path.Combine(Home, p.Name), part = file + ".part"; long before = Interlocked.Read(ref got);
            if (File.Exists(file) && new FileInfo(file).Length == p.Size) { Interlocked.Exchange(ref got, before + p.Size); return file; }
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            for (int tries = 0; ; tries++)
            {
                try
                {
                    using (var o = new FileStream(part, FileMode.OpenOrCreate, FileAccess.Write))
                    {
                        if (o.Length > p.Size) o.SetLength(0);
                        o.Seek(0, SeekOrigin.End); Interlocked.Exchange(ref got, before + o.Length);
                        if (o.Length < p.Size)
                        {
                            var q = (HttpWebRequest)WebRequest.Create(p.Url); q.Timeout = q.ReadWriteTimeout = 30000; q.UserAgent = "desktop-app"; if (o.Length > 0) q.AddRange(o.Length);
                            using (var a = (HttpWebResponse)q.GetResponse()) using (Stream s = a.GetResponseStream())
                            {
                                if (o.Length > 0 && a.StatusCode != HttpStatusCode.PartialContent) { o.SetLength(0); Interlocked.Exchange(ref got, before); }
                                var b = new byte[1 << 17]; int n;
                                while ((n = s.Read(b, 0, b.Length)) > 0) { if (stop) throw new OperationCanceledException(); o.Write(b, 0, n); Interlocked.Add(ref got, n); }
                            }
                        }
                        if (o.Length < p.Size) throw new WebException("оборвалось");
                    }
                    break;
                }
                catch (WebException) { if (stop) throw new OperationCanceledException(); if (tries >= 5) throw; Thread.Sleep(1000 << tries); }
                catch (IOException) { if (stop) throw new OperationCanceledException(); if (tries >= 5) throw; Thread.Sleep(1000 << tries); }
            }
            string sum; using (var sha = new SHA256CryptoServiceProvider()) using (Stream f = File.OpenRead(part)) sum = BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").ToLowerInvariant();
            if (sum != p.Hash) { File.Delete(part); throw new IOException(Lang.T("файл пришёл повреждённым, попробуй ещё раз")); }
            if (File.Exists(file)) File.Delete(file); File.Move(part, file); return file;
        }

        /// <summary>Стирает нейронку с диска.</summary>
        public void Erase() { Cancel(); Sleep(); for (int i = 0; i < 50 && busy; i++) Thread.Sleep(100); if (Directory.Exists(Home)) Directory.Delete(Home, true); }

        // ---------- Работа ----------

        /// <summary>Будит нейронку заранее, пока хозяин набирает вопрос.</summary>
        public void Wake() { if (Ready) ThreadPool.QueueUserWorkItem(delegate { try { Start(); } catch (Exception) { } }); }

        void Start()
        {
            lock (gate)
            {
                used = DateTime.UtcNow; if (server != null && !server.HasExited) return;
                var free = new TcpListener(IPAddress.Loopback, 0); free.Start(); port = ((IPEndPoint)free.LocalEndpoint).Port; free.Stop();
                pass = Guid.NewGuid().ToString("N"); int threads = Math.Max(2, Math.Min(8, Environment.ProcessorCount / 2));
                var i = new ProcessStartInfo(Exe, "-m \"" + ModelFile + "\" --host 127.0.0.1 --port " + port + " -c 4096 -np 1 -ngl 99 -t " + threads + " --jinja --reasoning-budget 0 --no-webui " + Extra) { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(Exe) };
                i.EnvironmentVariables["LLAMA_API_KEY"] = pass; // чужие программы и страницы к ней не подключатся
                server = Process.Start(i); try { server.PriorityClass = ProcessPriorityClass.BelowNormal; } catch (Exception) { }
                Tie(server);
                for (int n = 0; ; n++)
                {
                    if (server.HasExited) throw new IOException(Lang.T("нейронка не запустилась"));
                    try { var q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/health"); q.Proxy = null; q.Timeout = 1000; using (q.GetResponse()) break; } catch (WebException) { }
                    if (n > 600) { server.Kill(); throw new IOException(Lang.T("нейронка слишком долго просыпается")); }
                    Thread.Sleep(100);
                }
                used = DateTime.UtcNow;
                if (nap == null) nap = new Timer(delegate { bool idle; lock (gate) idle = (DateTime.UtcNow - used).TotalSeconds > Rest; if (idle) Sleep(); }, null, 5000, 5000);
            }
        }

        public void Sleep()
        {
            lock (gate) { if (nap != null) { nap.Dispose(); nap = null; } if (server == null) return; try { if (!server.HasExited) { server.Kill(); server.WaitForExit(3000); } } catch (Exception) { } server.Dispose(); server = null; }
        }
        public void Dispose() { stop = true; Sleep(); }

        /// <summary>Спрашивает нейронку. Вызывать из фонового потока.</summary>
        public Reply Ask(string body, out string error)
        {
            error = null;
            try
            {
                Start(); var q = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/v1/chat/completions");
                q.Proxy = null; q.Method = "POST"; q.ContentType = "application/json"; q.Timeout = q.ReadWriteTimeout = 90000; q.Headers["Authorization"] = "Bearer " + pass;
                byte[] data = Encoding.UTF8.GetBytes(body); using (Stream s = q.GetRequestStream()) s.Write(data, 0, data.Length);
                string text; using (WebResponse a = q.GetResponse()) using (var r = new StreamReader(a.GetResponseStream(), Encoding.UTF8)) text = r.ReadToEnd();
                lock (gate) used = DateTime.UtcNow; return Parse(text);
            }
            catch (Exception e) { error = e is IOException ? e.Message : Lang.T("нейронка не ответила"); return null; }
        }

        public static Reply Parse(string json)
        {
            var js = new JavaScriptSerializer(); var o = (Dictionary<string, object>)js.DeserializeObject(json);
            var one = (Dictionary<string, object>)((object[])o["choices"])[0]; string text = (string)((Dictionary<string, object>)one["message"])["content"];
            var r = (Dictionary<string, object>)js.DeserializeObject(text); var a = new Reply { Say = ((string)r["say"]).Trim(), Action = (string)r["action"] };
            if (Array.IndexOf(Mind.Actions, a.Action) < 0) a.Action = "none"; if (a.Say == "") a.Say = Lang.T("Мяу?"); return a;
        }

        // Если кот внезапно закроется, Windows сама закроет и нейронку
        [StructLayout(LayoutKind.Sequential)] struct Basic { public long A, B; public uint Flags; public UIntPtr C, D; public uint E; public UIntPtr F; public uint G, H; }
        [StructLayout(LayoutKind.Sequential)] struct Extended { public Basic Basic; public ulong I1, I2, I3, I4, I5, I6; public UIntPtr M1, M2, M3, M4; }
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr a, string n);
        [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr j, int c, ref Extended e, int n);
        [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr j, IntPtr p);
        void Tie(Process p)
        {
            if (job == IntPtr.Zero) { job = CreateJobObject(IntPtr.Zero, null); var e = new Extended(); e.Basic.Flags = 0x2000; SetInformationJobObject(job, 9, ref e, Marshal.SizeOf(typeof(Extended))); }
            AssignProcessToJobObject(job, p.Handle);
        }
    }
}
