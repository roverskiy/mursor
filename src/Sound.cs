using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;

namespace Kotik
{
    /// <summary>Маленький микшер: несколько звуков сразу, плавное мурчание по кругу. Когда тихо, звуковое устройство закрыто.</summary>
    public sealed class Sound
    {
        const int Rate = 44100, Block = 882, Blocks = 3; // по 20 мс

        [StructLayout(LayoutKind.Sequential, Pack = 1)] struct Format { public short Tag, Channels; public int Rate, Bytes; public short Align, Bits, Extra; }
        [StructLayout(LayoutKind.Sequential)] struct Header { public IntPtr Data; public int Length, Recorded; public IntPtr User; public int Flags, Loops; public IntPtr Next, Reserved; }
        [DllImport("winmm.dll")] static extern int waveOutOpen(out IntPtr h, int dev, ref Format f, IntPtr cb, IntPtr inst, int flags);
        [DllImport("winmm.dll")] static extern int waveOutPrepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutUnprepareHeader(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutWrite(IntPtr h, IntPtr hdr, int size);
        [DllImport("winmm.dll")] static extern int waveOutReset(IntPtr h);
        [DllImport("winmm.dll")] static extern int waveOutClose(IntPtr h);

        sealed class Clip { public float[] Data; public int Rate; }
        sealed class Voice { public Clip Clip; public double Pos, Step; public float Vol; }

        readonly Dictionary<string, List<Clip>> clips = new Dictionary<string, List<Clip>>();
        readonly List<Voice> voices = new List<Voice>();
        readonly AutoResetEvent wake = new AutoResetEvent(false);
        readonly Random rnd = new Random();
        Voice purr; float purrNow; volatile bool purrOn;
        volatile float volume = 0.5f;

        public double Volume { get { return volume; } set { volume = (float)value; } }

        public Sound()
        {
            // Свои звуки: файлы wav в папке sounds рядом с программой заменяют встроенные, например purr.wav, meow1.wav.
            string dir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "sounds");
            foreach (string name in new[] { "purr", "meow", "chirp", "tap", "crunch", "land", "scratch", "bell", "hello", "hiss", "fly" })
            {
                var own = new List<Clip>();
                if (Directory.Exists(dir))
                    foreach (string f in Directory.GetFiles(dir, name + "*.wav"))
                        try { own.Add(Read(File.ReadAllBytes(f))); } catch (Exception) { }
                if (own.Count == 0)
                    foreach (string r in Assembly.GetExecutingAssembly().GetManifestResourceNames())
                        if (r.StartsWith("sound." + name))
                            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream(r)) { var b = new byte[s.Length]; s.Read(b, 0, b.Length); own.Add(Read(b)); }
                clips[name] = own;
            }
            new Thread(Run) { IsBackground = true, Name = "Sound" }.Start();
        }

        static Clip Read(byte[] b)
        {
            int at = 12, rate = 0, ch = 1, bits = 0;
            while (at + 8 <= b.Length)
            {
                string id = System.Text.Encoding.ASCII.GetString(b, at, 4); int n = BitConverter.ToInt32(b, at + 4); at += 8;
                if (id == "fmt ") { ch = BitConverter.ToInt16(b, at + 2); rate = BitConverter.ToInt32(b, at + 4); bits = BitConverter.ToInt16(b, at + 14); }
                if (id == "data")
                {
                    if (bits != 16) throw new InvalidDataException("нужен wav 16 бит");
                    n = Math.Min(n, b.Length - at);
                    var d = new float[n / 2 / ch];
                    for (int i = 0; i < d.Length; i++) { float v = 0; for (int c = 0; c < ch; c++) v += BitConverter.ToInt16(b, at + (i * ch + c) * 2); d[i] = v / ch / 32768f; }
                    if (d.Length < 2) throw new InvalidDataException();
                    return new Clip { Data = d, Rate = rate };
                }
                at += n + (n & 1);
            }
            throw new InvalidDataException();
        }

        public bool Play(string name, double vol, double wobble)
        {
            if (volume <= 0) return false;
            List<Clip> c;
            if (!clips.TryGetValue(name, out c) || c.Count == 0) return false;
            Clip k = c[rnd.Next(c.Count)];
            lock (voices)
            {
                if (name == "hiss" || name == "fly") // два крика сразу не звучат: новый обрывает старый
                    voices.RemoveAll(delegate(Voice v) { return clips["hiss"].Contains(v.Clip) || clips["fly"].Contains(v.Clip); });
                if (voices.Count > 12) return false;
                voices.Add(new Voice { Clip = k, Step = k.Rate / (double)Rate * (1 + (rnd.NextDouble() * 2 - 1) * wobble), Vol = (float)vol });
            }
            wake.Set(); return true;
        }

        public void Purr(bool on)
        {
            if (on == purrOn) return;
            purrOn = on;
            if (on) wake.Set();
        }

        /// <summary>Замолчать сразу: кота спрятали.</summary>
        public void Hush() { purrOn = false; lock (voices) voices.Clear(); }

        bool Quiet() { lock (voices) return voices.Count == 0 && !purrOn && purrNow <= 0; }

        void Mix(float[] o)
        {
            Array.Clear(o, 0, o.Length);
            float master = volume;
            lock (voices)
            {
                for (int v = voices.Count - 1; v >= 0; v--)
                {
                    Voice a = voices[v];
                    for (int i = 0; i < o.Length; i++)
                    {
                        int p = (int)a.Pos;
                        if (p + 1 >= a.Clip.Data.Length) { voices.RemoveAt(v); break; }
                        float f = (float)(a.Pos - p);
                        o[i] += (a.Clip.Data[p] * (1 - f) + a.Clip.Data[p + 1] * f) * a.Vol * master;
                        a.Pos += a.Step;
                    }
                }
            }
            if (!purrOn && purrNow <= 0 || clips["purr"].Count == 0) { purrNow = 0; return; }
            if (purr == null) { Clip k = clips["purr"][0]; purr = new Voice { Clip = k, Step = k.Rate / (double)Rate }; }
            float[] d = purr.Clip.Data;
            for (int i = 0; i < o.Length; i++)
            {
                // Разгорается за полсекунды, затихает за полторы
                purrNow = purrOn ? Math.Min(1, purrNow + 2f / Rate) : Math.Max(0, purrNow - 0.7f / Rate);
                int p = (int)purr.Pos, q = p + 1 == d.Length ? 0 : p + 1; float f = (float)(purr.Pos - p);
                o[i] += (d[p] * (1 - f) + d[q] * f) * purrNow * purrNow * master;
                purr.Pos += purr.Step; if (purr.Pos >= d.Length) purr.Pos -= d.Length;
            }
        }

        void Run()
        {
            var mix = new float[Block]; var pcm = new short[Block];
            int size = Marshal.SizeOf(typeof(Header));
            while (true)
            {
                wake.WaitOne();
                if (Quiet()) continue;
                var f = new Format { Tag = 1, Channels = 1, Rate = Rate, Bytes = Rate * 2, Align = 2, Bits = 16 };
                IntPtr h;
                if (waveOutOpen(out h, -1, ref f, IntPtr.Zero, IntPtr.Zero, 0) != 0) { Hush(); purrNow = 0; continue; } // нет наушников и колонок
                var hdr = new IntPtr[Blocks];
                for (int i = 0; i < Blocks; i++)
                {
                    hdr[i] = Marshal.AllocHGlobal(size);
                    Marshal.StructureToPtr(new Header { Data = Marshal.AllocHGlobal(Block * 2), Length = Block * 2 }, hdr[i], false);
                    waveOutPrepareHeader(h, hdr[i], size);
                }
                int flags = (int)Marshal.OffsetOf(typeof(Header), "Flags"), silent = 0, next = 0, stuck = 0; bool first = true;
                var used = new bool[Blocks];
                while (silent < 100 && stuck < 400) // две секунды тишины — и устройство свободно
                {
                    if (used[next] && (Marshal.ReadInt32(hdr[next], flags) & 1) == 0) { Thread.Sleep(4); stuck++; continue; }
                    stuck = 0;
                    silent = Quiet() ? silent + 1 : 0;
                    Mix(mix);
                    for (int i = 0; i < Block; i++) pcm[i] = (short)(Math.Tanh(mix[i]) * 32000);
                    Marshal.Copy(pcm, 0, Marshal.ReadIntPtr(hdr[next], 0), Block);
                    if (waveOutWrite(h, hdr[next], size) != 0) break;
                    used[next] = true; next = (next + 1) % Blocks; first = false;
                }
                if (first || stuck > 0) Hush();
                waveOutReset(h);
                foreach (IntPtr p in hdr) { waveOutUnprepareHeader(h, p, size); Marshal.FreeHGlobal(Marshal.ReadIntPtr(p, 0)); Marshal.FreeHGlobal(p); }
                waveOutClose(h);
                if (!Quiet()) wake.Set();
            }
        }
    }
}
