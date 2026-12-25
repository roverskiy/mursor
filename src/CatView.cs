using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Kotik
{
    public sealed class Skin
    {
        public string Name; public Color Fur, Dark, Line, Belly, Eye; public bool Stripes, Face, Socks; // Face — белая мордочка с проточиной, Socks — белые носочки
        public Color? Point, Spot1, Spot2, Feet; // тёмные уши, маска, лапы и хвост; пятна
        public Color Paw { get { return Point ?? Feet ?? Belly; } }
        static Color C(string s) { return (Color)ColorConverter.ConvertFromString(s); }
        public static readonly Skin[] All =
        {
            new Skin { Name = "Рыжий", Fur = C("#F7C380"), Dark = C("#DF9A5B"), Line = C("#6B4132"), Belly = C("#FFF5E5"), Eye = C("#F2B24C"), Stripes = true, Face = true, Socks = true },
            new Skin { Name = "Чёрный", Fur = C("#45434E"), Dark = C("#34323C"), Line = C("#17151B"), Belly = C("#6B6875"), Eye = C("#FFD056") },
            new Skin { Name = "Серый", Fur = C("#AEB6C1"), Dark = C("#828D9B"), Line = C("#474A55"), Belly = C("#F8F7F4"), Eye = C("#8CC7E4"), Stripes = true, Face = true, Socks = true },
            new Skin { Name = "Белый", Fur = C("#FDF9F2"), Dark = C("#E8DCCB"), Line = C("#75594A"), Belly = C("#FFFFFF"), Eye = C("#7FC4E8") },
            new Skin { Name = "Трёхцветный", Fur = C("#FFF8EC"), Dark = C("#EADBC8"), Line = C("#6B4A3B"), Belly = C("#FFFFFF"), Eye = C("#E9B65A"), Spot1 = C("#F0AE66"), Spot2 = C("#5B4D50") },
            new Skin { Name = "Сиамский", Fur = C("#F7EAD6"), Dark = C("#E0C9AA"), Line = C("#553D31"), Belly = C("#FFF9EE"), Eye = C("#6DBBEE"), Point = C("#8A6551"), Socks = true },
            new Skin { Name = "В смокинге", Fur = C("#454250"), Dark = C("#33303C"), Line = C("#17151B"), Belly = C("#FFF9F0"), Eye = C("#F0C050"), Face = true, Socks = true }
        };
    }

    /// <summary>Показывает нарисованного кота. Поза — набор чисел, между позами он плавно перетекает; сами рисунки и сборка в Art.cs.</summary>
    public sealed partial class CatView : FrameworkElement
    {
        public const double Side = 240, AX = 120, AY = 176; // квадрат окна и точка под лапами

        // Номера чисел в позе
        const int BX = 0, BY = 1, BA = 2, RX = 3, RY = 4, HX = 5, HY = 6, HA = 7, N1X = 8, N1Y = 9, N2X = 10, N2Y = 11,
            K1X = 12, K1Y = 13, K2X = 14, K2Y = 15, T0X = 16, T0Y = 17, T1X = 18, T1Y = 19, T2X = 20, T2Y = 21,
            EYE = 22, PUP = 23, MOUTH = 24, EAR = 25, ROT = 26, HIP = 27, BOX = 28, WAVE = 29, FLIP = 30, ARCH = 31, Count = 32; // BOX — спина ровная и длинная, WAVE — по хвосту бежит волна

        sealed class Bit { public double X, Y, Age; public string Kind; public double Sway, Life = 1.8; }

        public Skin Skin = Skin.All[0];
        public bool Doll; // кукла в окне настроек: только сидит
        public double Zoom = 1;
        readonly double[] cur = new double[Count];
        bool started;
        double time, blink = 3, bitWait;
        public double LookX, LookY; // куда смотреть, относительно головы, от -1 до 1
        readonly List<Bit> bits = new List<Bit>();
        readonly Random rnd = new Random();
        Act act, lastAct; double actT; int face = 1; double speed, stride, actLen = 1; bool wall = true, sleepOnBack; double tailWave;
        // Поворот вокруг себя: 0 — мордой вправо, 90 — к зрителю, 180 — влево. Голова поворачивается раньше тела.
        double yaw, yawFrom, yawTo, yawT = 1, yawLen = 1, headYaw, headFrom, c = 1, sn, hc = 1; int side = -1;
        public bool Turning { get { return yawT < yawLen; } }
        readonly double[] vel = new double[Count], prev = new double[Count], gap = new double[Count], gapV = new double[Count], bow = new double[Count];
        Act wasAct; bool bowed; double mixT = 9; // сколько длится переход; wasAct — откуда
        double mix = 1, mixLen = 0.2, eye = 1, pup = 0.5, mouth;
        int hits; bool leftPaw; readonly double[] tap = new double[2], keyX = new double[2], keyGoal = new double[2];
        double sinceTap = 9, active; int pulls;
        public Action Tapped = delegate { }, Scratched = delegate { };

        static double Sin(double v) { return Math.Sin(v); }

        // ---------- Живость: взгляд, моргание, уши, инерция ----------

        public double Idle; // сколько секунд курсор стоит
        public Color? Collar;
        public bool Hat;     // новогодний колпак
        public bool Squint;  // на носу бабочка: глаза в кучку
        bool nap; double cross, kick;
        double gazeX, gazeY, headX, headY, glanceX, glanceY, glanceIn; // взгляд и голова: голова поворачивается за глазами с опозданием
        double lid = 1, blinkLen = 0.16; bool scared; double headGo;
        readonly double[] earIn = { 2, 4 }, earT = { 9, 9 };
        double atX, atY, wasVX, wasVY, tailX, tailVX, tailY, tailVY, lean, leanV, squash, squashV, shadow; int dreams;
        /// <summary>Тело ещё качается: нужны частые кадры.</summary>
        public bool Swinging { get { return Math.Abs(tailVX) + Math.Abs(tailVY) + Math.Abs(leanV) > 6 || Math.Abs(squashV) > 0.05 || mixT < mixLen * 1.45 || meowT < 0.75 || Math.Abs(glanceAt) < 1 || leaving || swapT < 0.3 || flickT < 0.7 || earT[0] < 0.4 || earT[1] < 0.4 || cross > 0 || headGo > 0.04; } }

        /// <summary>Насколько голова следит за взглядом в этом занятии.</summary>
        double Attention()
        {
            switch (act)
            {
                case Act.Sit: case Act.Look: case Act.Watch: case Act.Loaf: case Act.Box: case Act.Beg: case Act.Stalk: case Act.Bat: case Act.Crouch: case Act.Hang: case Act.Held: return 1;
                case Act.Walk: case Act.Run: case Act.Scratch: case Act.Dance: return 0.45;
                default: return 0;
            }
        }

        void Alive(double dt)
        {
            // Хозяин замер — кот поглядывает по сторонам
            double tx = LookX, ty = LookY;
            if (Idle > 4 && (act == Act.Sit || act == Act.Look || act == Act.Loaf || act == Act.Hang))
            {
                if ((glanceIn -= dt) < 0) { glanceIn = 0.9 + rnd.NextDouble() * 3; glanceX = rnd.NextDouble() * 2 - 1; glanceY = rnd.NextDouble() * 1.3 - 0.8; }
                tx = glanceX; ty = glanceY;
            }
            double back = tx * face * at0() < -0.45 ? -1 : tx * face > -0.2 || at0() < 1 ? 1 : glanceTo; glanceTo = back;
            glanceAt = Math.Max(-1, Math.Min(1, glanceAt + Math.Sign(back - glanceAt) * Math.Min(Math.Abs(back - glanceAt), dt / 0.26))); glance = 2 * Ease((glanceAt + 1) / 2) - 1;
            double k = 1 - Math.Exp(-dt * 18), slow = 1 - Math.Exp(-dt * 6), at = Attention();
            gazeX += (tx - gazeX) * k; gazeY += (ty - gazeY) * k;
            headX += (tx * at - headX) * slow; headY += (ty * at - headY) * slow;

            headGo = Math.Abs(tx * at - headX) + Math.Abs(ty * at - headY);

            // Моргает быстро, иногда дважды, а когда спокоен — медленно: так кошки признаются в любви
            blink -= dt; lid = 1;
            if (blink < 0)
            {
                double u = -blink / blinkLen;
                if (u >= 1)
                {
                    blink = rnd.Next(6) == 0 ? 0.13 : 2 + rnd.NextDouble() * 4;
                    blinkLen = rnd.Next(5) == 0 && (act == Act.Sit || act == Act.Loaf || act == Act.Watch) ? 1.1 : 0.17;
                }
                else lid = Math.Max(0, Math.Min(1, Math.Abs(1 - 2 * u) * 1.7 - 0.35));
            }
            for (int i = 0; i < 2; i++) { earT[i] += dt; if ((earIn[i] -= dt) < 0) { earIn[i] = 2.5 + rnd.NextDouble() * 8; earT[i] = 0; } }
        }

        // Хвост: частота и размах зависят от занятия и меняются плавно; tail0 — у основания, tail1 — кончик, tipUp — кончик лежащего хвоста
        double stepA, stepB, tail0, tail1, tipUp, legBack, kickA, kickB, wagAt, wagSpeed = 1.7, wagSize = 5, flickIn = 3, flickT = 9;
        void Wag(double dt, bool now)
        {
            double f = 1.7, a = 5;
            switch (act)
            {
                case Act.Watch: f = 1.1; a = 7; break;
                case Act.Pet: f = 3; a = 8; break;
                case Act.Loaf: f = 1.2; a = 4; break;
                case Act.Sleep: f = 0.7; a = 1.5; break;
                case Act.Eat: f = 2.6; a = 8; break;
                case Act.Stalk: case Act.Crouch: f = 9; a = 7; break;
                case Act.Bat: f = 7; a = 9; break;
                case Act.Beg: f = 4.5; a = 9; break;
                case Act.Type: case Act.Stow: f = 2.6; a = 8; break;
                case Act.Dance: f = 2 * Math.PI; a = 11; break;
                case Act.Held: f = 4; a = 10; break;
                case Act.Roll: f = 3.2; a = 10; break;
                case Act.Hang: f = 1.3; a = 11; break;
                case Act.Scratch: f = 5; a = 6; break;
                case Act.Itch: f = 6; a = 4; break;
                case Act.Stretch: f = 3; a = 6; break;
            }
            if (cross > 0) { f = 14; a = 14; }
            double k = now ? 1 : 1 - Math.Exp(-dt * 5); wagSpeed += (f - wagSpeed) * k; wagSize += (a - wagSize) * k; wagAt = now ? time * f : wagAt + wagSpeed * dt;
            // Изредка дёргает кончиком хвоста
            flickT += dt; if (act != Act.Sleep || flickT > 1) flickIn -= dt; if (flickIn < 0) { flickIn = 2.5 + rnd.NextDouble() * 7; flickT = 0; }
            double u = flickT / 0.7, flick = u < 1 ? Math.Pow(Sin(Math.PI * u), 2) * (0.75 + 0.25 * Sin(u * 14)) : 0;
            tail0 = Lim(wagSize * 0.7 * Sin(wagAt) + tailX * 0.5, 24); tail1 = Lim(wagSize * 1.5 * Sin(wagAt - 1.1) + tailX * 0.6 + flick * 14, 34);
            tipUp = wagSize * (1 + Sin(wagAt - 0.8)) * 0.75 + flick * 15 + Math.Abs(tailX) * 0.3;
            // Лапы в воздухе: на руках перебирает, на спине дрыгает
            double kf = act == Act.Roll ? (kick > 0 ? 24 : 5) : 4.4, ks2 = act == Act.Roll ? (kick > 0 ? 16 : 9) : act == Act.Held ? 13 : act == Act.Sleep && Sin(time * 0.37) > 0.93 ? 6 : 0;
            kickA = Sin(time * kf) * ks2 - (act == Act.Held ? lean * 0.3 : 0); kickB = Sin(time * kf * 0.83 + 1.4) * ks2 * 0.9;
            // На ходу хвост делает один мах за круг шагов, кончик запаздывает
            double beat = (act == Act.Spin ? actT * 2 : stride / 45) * 2 * Math.PI - 1.9;
            stepA = 3 + 11 * Sin(beat) + Lim(tailX * 0.25, 6); stepB = 1 + 9 * Sin(beat - 0.9) + Lim(tailX * 0.35, 8);
            legBack = 0;
            if (act == Act.Stretch) { double v = actT / Math.Max(0.1, Math.Min(actLen, 2.7)); legBack = 46 * Ease((v - 0.56) / 0.14) * (1 - Ease((v - 0.87) / 0.13)) + (v > 0.7 && v < 0.87 ? Sin(time * 38) * 1.2 : 0); }
        }

        double glanceTo = 1, glanceAt = 1;
        /// <summary>Сидя кот оглядывается через плечо, если курсор за спиной.</summary>
        double at0() { return act == Act.Sit || act == Act.Look || act == Act.Watch || act == Act.Loaf ? 1 : 0; }

        double Twitch(int i) { double u = earT[i] / 0.4; return u >= 1 ? 0 : Sin(u * Math.PI * 4) * 11 * (1 - u); }

        /// <summary>Хвост, тело и голова отстают от рывков: считается по изменению скорости кота на экране.</summary>
        void Sway(double dt, Cat cat, Act was)
        {
            if (!started) { atX = cat.X; atY = cat.Y; }
            double vx = Lim((cat.X - atX) / dt / Zoom, 1600), vy = Lim((cat.Y - atY) / dt / Zoom, 1600);
            atX = cat.X; atY = cat.Y;
            double ax = Lim(vx - wasVX, 900), ay = Lim(vy - wasVY, 900); bool held = act == Act.Held;
            if (act != was && act == Act.Land) squashV += 1.2 + Math.Min(1, Math.Abs(wasVY) / 1000) * 2.6;
            if (act != was && act == Act.Jump) squashV -= 2.8;
            wasVX = vx; wasVY = vy;
            tailVX -= ax * 0.4; tailVY -= ay * 0.4; leanV += ax * (held ? 0.3 : -0.04);
            int n = (int)Math.Ceiling(dt / 0.008); double h = dt / n;
            for (int i = 0; i < n; i++)
            {
                Spring(ref tailX, ref tailVX, 13, 0.3, h); Spring(ref tailY, ref tailVY, 13, 0.3, h);
                Spring(ref lean, ref leanV, held ? 7 : 13, held ? 0.16 : 0.45, h); Spring(ref squash, ref squashV, 21, 0.35, h);
            }
            tailX = Lim(tailX, 26); tailY = Lim(tailY, 26); lean = Lim(lean, 48); squash = Lim(squash, 0.16);
            bool ground = !cat.Airborne && !held && act != Act.Climb && act != Act.Mount && act != Act.Hang;
            shadow += ((ground ? 1 : 0) - shadow) * (1 - Math.Exp(-dt * 14));
        }
        static double Lim(double v, double m) { return Math.Max(-m, Math.Min(m, v)); }
        static void Spring(ref double x, ref double v, double w, double damp, double h) { v += (-w * w * x - 2 * damp * w * v) * h; x += v * h; }

        public static bool ForceCurl; // для съёмки
        /// <summary>Лежачие позы.</summary>
        static bool Low(Act a) { return a == Act.Sleep || a == Act.Loaf || a == Act.Roll || a == Act.Hang; }
        /// <summary>Через неё кот ложится и встаёт: присел на все лапы.</summary>
        static double[] Kneel() { double[] p = Make(-4, -21.5, -10, 30, 17, 23, -40, 5, 21, 15, -14, -20, -32, -15, -51, -10, -52, -22); p[HIP] = 0.75; return p; }

        /// <summary>Гасит разницу x0 за время len по кривой пятой степени: без скачка скорости в начале и в конце.</summary>
        static double Fade(double x0, double v0, double t, double len)
        {
            if (t >= len || Math.Abs(x0) < 1e-6) return 0;
            double sign = x0 < 0 ? -1 : 1; x0 *= sign; v0 = Math.Min(0, v0 * sign);
            if (v0 < 0) len = Math.Min(len, -5 * x0 / v0);
            if (t >= len) return 0;
            double l2 = len * len, a0 = Math.Max(0, (-8 * v0 * len - 20 * x0) / l2);
            double a = -(a0 * l2 + 6 * v0 * len + 12 * x0) / (2 * l2 * l2 * len), b = (3 * a0 * l2 + 16 * v0 * len + 30 * x0) / (2 * l2 * l2), c3 = -(3 * a0 * l2 + 12 * v0 * len + 20 * x0) / (2 * l2 * len);
            return sign * ((((a * t + b) * t + c3) * t + a0 / 2) * t * t + v0 * t + x0);
        }

        public void Tick(double dt, Cat cat, int keyHits)
        {
            act = cat.Act; actT = cat.ActT; face = cat.Face; speed = cat.VY; stride = cat.Stride / Zoom; actLen = cat.ActLen; wall = cat.ClawWall; nap = cat.Napping; cot = cat.InCot; cross = cat.Cross; kick = cat.Kick;
            time += dt; swapT += dt; leaveT += dt;
            if (dt > 0) { Sway(dt, cat, lastAct); Alive(dt); Wag(dt, false); }
            if (cat.Scare > 0 != scared) { scared = !scared; if (scared) Add("wow", 0, -108); }
            Paws(dt, keyHits);
            // Новое занятие: плавный переход из той позы, что есть, а дальше точное движение без запаздывания.
            bool fresh = act != lastAct; Act was = lastAct;
            if (fresh)
            {
                wasAct = was; lastAct = act;
                if (act == Act.Sleep) { sleepOnBack = !ForceCurl && !cot && (was == Act.Roll || rnd.Next(3) == 0); bitWait = 1.4; }
                if (act == Act.Hiss) Add("mad", 6 * face, -94);
                if (was == Act.Spin) yawTo = 99; // докрутить до обычного положения
                bool down = Low(act), up = Low(was);
                mixLen = act == Act.Jump || act == Act.Land || act == Act.Bat || was == Act.Bat ? 0.13 : act == Act.Climb ? 0.2 : act == Act.Mount || was == Act.Mount ? 0.16 : act == Act.Stow ? 0.05 : act == Act.Held || was == Act.Fall ? 0.2
                    : down && up ? 0.7 : down ? 0.95 : up ? (act == Act.Walk || act == Act.Run ? 0.4 : 0.6) : act == Act.Run || was == Act.Run ? 0.24 : act == Act.Walk || was == Act.Walk ? 0.38 : 0.34;
                mixT = 0;
            }
            else mixT += dt;
            mix = started ? Math.Min(1, mixT / mixLen) : 1;
            double[] p = Pose();
            if (fresh && started)
            {
                // Переход без рывка: разница поз гаснет сама, начиная с той скорости, с какой тело уже двигалось
                bowed = Low(act) != Low(was) && act != Act.Jump && act != Act.Fall && act != Act.Held && was != Act.Held && mixLen > 0.3;
                double[] mid = Kneel();
                for (int i = 0; i < Count; i++) { gap[i] = prev[i] - p[i]; gapV[i] = vel[i]; bow[i] = bowed ? mid[i] - (prev[i] + p[i]) / 2 : 0; }
            }
            double q01 = mix, hump = 16 * q01 * q01 * (1 - q01) * (1 - q01), k = 1 - Math.Exp(-dt * 20);
            for (int i = 0; i < Count; i++)
            {
                double len = mixLen * (i >= T0X && i <= T2Y ? 1.45 : i == HX || i == HY || i == HA ? 0.92 : 1); // хвост догоняет последним, голова ведёт
                cur[i] = p[i] + (started ? Fade(gap[i], gapV[i], mixT, len) + bow[i] * hump : 0);
                if (dt > 0) vel[i] = started ? (cur[i] - prev[i]) / dt : 0;
                prev[i] = cur[i];
            }
            // На ровном полу лапы не проваливаются
            if (bowed && mix < 1) for (int i = N1Y; i <= K2Y; i += 2) cur[i] = Math.Min(cur[i], Math.Max(0, p[i]));
            if (meowT < 0.75) { meowT += dt; p[MOUTH] = Math.Max(p[MOUTH], 1.05 * Math.Sqrt(Math.Max(0, Sin(Math.PI * Math.Min(1, meowT / 0.75))))); }
            cur[EYE] = eye += (p[EYE] - eye) * k; cur[PUP] = pup += (p[PUP] - pup) * k; cur[MOUTH] = mouth += (p[MOUTH] - mouth) * k;
            if (scared) { cur[EYE] = 1.12; cur[PUP] = 0.15; cur[EAR] = 0.7; }
            if (cross > 0) { cur[EAR] = act == Act.Hiss ? 1.25 : 0.85; cur[EYE] = 0.55; cur[T2X] += Sin(time * 15) * 11; cur[T2Y] -= 6; }
            Turn(dt);
            int pull = act == Act.Scratch && actT > 0.4 && actT < actLen - 0.35 ? (int)(actT * 3) : 0;
            if (pull != pulls) { pulls = pull; if (pull > 0) Scratched(); }
            started = true;

            int round = act == Act.Groom ? (int)(actT / Cat.Wash + 0.48) : 0; // провёл второй раз — сердечко
            if (round != washed) { washed = round; if (round > 0) Add("heart", 34, -76); }
            bitWait -= dt;
            if (bitWait <= 0)
            {
                if (act == Act.Sleep || nap) { if (++dreams % 6 == 4) { Add("dream", 40, -78); bits[bits.Count - 1].Life = 4; bitWait = 3.6; } else { Add("z", 26, -44); bitWait = 1.3; } }
                else if (act == Act.Dance) { Add("note", rnd.Next(2) == 0 ? -44 : 44, -70); bitWait = 0.6; }
                else if (act == Act.Knead) { Add("heart", rnd.Next(-20, 30), -72); bitWait = 1.4; }
                else if (act == Act.Pet) { Add("heart", rnd.Next(-20, 30), -78); bitWait = 0.45; }
            }
            for (int i = bits.Count - 1; i >= 0; i--) { bits[i].Age += dt; if (bits[i].Age > bits[i].Life) bits.RemoveAt(i); }
            Choose(); InvalidateVisual();
        }

        /// <summary>Каждое нажатие хозяина — удар одной из лап.</summary>
        void Paws(double dt, int keyHits)
        {
            int n = keyHits - hits; hits = keyHits;
            sinceTap += dt;
            active += ((sinceTap < 0.5 ? 1 : 0) - active) * (1 - Math.Exp(-dt * 12));
            for (int i = 0; i < 2; i++) { tap[i] = Math.Max(0, tap[i] - dt / 0.17); keyX[i] += (keyGoal[i] - keyX[i]) * (1 - Math.Exp(-dt * 30)); }
            if (n <= 0 || act != Act.Type || actT < Out) return;
            sinceTap = 0;
            for (n = Math.Min(n, 2); n > 0; n--)
            {
                leftPaw = !leftPaw; int i = leftPaw ? 0 : 1;
                if (tap[i] < 0.5) tap[i] = 1 - tap[i]; // лапа ещё поднимается — бьёт с той же высоты, без рывка
                keyGoal[i] = (i == 0 ? -1 : 1) * (7 + rnd.NextDouble() * 14);
            }
            Tapped();
        }

        double YawFor() { bool front = act == Act.Type || act == Act.Stow || act == Act.Dance || act == Act.Box; return (act == Act.Beg ? (face > 0 ? 62 : 118) : front ? (face > 0 ? 80 : 100) : face > 0 ? 0 : 180) * Math.PI / 180; }

        void Turn(double dt)
        {
            if (act == Act.Spin)
            {
                double spun = YawFor() + face * 3 * 2 * Math.PI * Ease(actT / Math.Min(actLen, 2.4)); // три круга за хвостом
                Angle(spun, spun + face * 0.35); return;
            }
            double to = YawFor();
            if (yawTo == 99) { yaw -= 2 * Math.PI * Math.Round((yaw - to) / 2 / Math.PI); headYaw -= 2 * Math.PI * Math.Round((headYaw - to) / 2 / Math.PI); }
            if (Math.Abs(to - yawTo) > 0.01) { yawFrom = yaw; headFrom = headYaw; yawTo = to; yawT = 0; yawLen = 0.18 + 0.26 * Math.Abs(to - yaw) / Math.PI; shuffle = Math.Abs(to - yaw) > 2 && (act == Act.Sit || act == Act.Look || act == Act.Watch || act == Act.Beg); }
            yawT = Math.Min(yawLen, yawT + dt);
            if (shuffle && yawT < yawLen)
            {
                // Разворачивается сидя: голова ныряет, лапы переступают по очереди
                double u = yawT / yawLen; cur[HY] += Sin(Math.PI * u) * 3; cur[BY] += Sin(Math.PI * u) * 1.2;
                cur[N1Y] -= Sin(Math.PI * Math.Min(1, u * 1.8)) * 6; cur[N2Y] -= Sin(Math.PI * Math.Max(0, u * 1.8 - 0.8)) * 6;
            }
            Angle(yawFrom + (yawTo - yawFrom) * Ease(yawT / yawLen), headFrom + (yawTo - headFrom) * Ease(yawT / yawLen * 1.5));
        }

        bool shuffle;
        void Angle(double body, double head)
        {
            yaw = body; headYaw = head; c = Math.Cos(yaw); sn = Math.Sin(yaw); hc = Math.Cos(headYaw);
            side = c >= 0 ? -1 : 1; // с какой стороны ближние лапы, если смотреть коту в лицо
        }
        public double Fall { set { speed = value; } }
        public void Back(bool on) { sleepOnBack = on; }
        public void Spin(double degrees) { Angle(degrees * Math.PI / 180, degrees * Math.PI / 180); body = null; Choose(); }

        double meowT = 9;
        /// <summary>Открывает рот на одно мяу.</summary>
        public void Meow() { meowT = 0; }
        public void Hearts(int n) { for (int i = 0; i < n; i++) Add("heart", rnd.Next(-26, 34), -70 - rnd.Next(16)); }
        void Add(string kind, double x, double y) { bits.Add(new Bit { Kind = kind, X = x * face, Y = y, Sway = rnd.NextDouble() * 6 }); }

        /// <summary>Для листа поз: сразу встать в позу.</summary>
        public void Show(Act a, double t, int f, bool floor)
        {
            act = a; actT = t; actLen = 99; time = t; wall = floor; stride = t * (a == Act.Run ? 235 : a == Act.Climb ? 105 : 52); face = f; blink = 3; lid = 1; started = true; shadow = a == Act.Jump || a == Act.Fall || a == Act.Climb || a == Act.Hang || a == Act.Held ? 0 : 1;
            gazeX = LookX; gazeY = LookY; headX = LookX * Attention(); headY = LookY * Attention();
            double beat = t / 0.3 % 1; tap[0] = beat; tap[1] = (beat + 0.5) % 1; keyX[0] = -14; keyX[1] = 14; active = 1;
            wasAct = a; mix = 1; mixT = 9; Pose().CopyTo(cur, 0); body = null; leaving = soft = false; swapT = 9; Wag(0, true); yaw = headYaw = yawTo = YawFor(); Angle(yaw, yaw); Choose();
        }

        static double[] Make(double bx, double by, double ba, double rx, double ry, double hx, double hy, double ha,
            double n1, double n2, double k1, double k2, double t0x, double t0y, double t1x, double t1y, double t2x, double t2y)
        {
            var p = new double[Count];
            p[BX] = bx; p[BY] = by; p[BA] = ba; p[RX] = rx; p[RY] = ry; p[HX] = hx; p[HY] = hy; p[HA] = ha;
            p[N1X] = n1; p[N2X] = n2; p[K1X] = k1; p[K2X] = k2;
            p[T0X] = t0x; p[T0Y] = t0y; p[T1X] = t1x; p[T1Y] = t1y; p[T2X] = t2x; p[T2Y] = t2y;
            p[EYE] = 1; p[PUP] = 0.5; p[HIP] = 0; p[FLIP] = 1; // FLIP: 1 — спиной вверх, -1 — пузом
            return p;
        }

        static double[] StandPose() { double[] p = Make(-2, -39, 0, 30, 15.5, 26, -63, -6, 18, 13, -21, -25, -31, -43, -49, -46, -45, -77); p[BOX] = 0.5; return p; }
        static double[] SitPose()
        {
            double[] p = Make(-6, -29, -56, 28, 16.5, 11, -65, -5, 13, 6, 2, -4, -24, -15, -70, -9, -37, -7);
            p[HIP] = 1;
            return p;
        }

        double[] Pose()
        {
            double t = time, breath = Sin(t * 2.4);
            double[] p;
            switch (act)
            {
                case Act.Walk:
                case Act.Run:
                case Act.Climb:
                    p = StandPose();
                    if (act == Act.Run) Gallop(p); else Walk(p);
                    if (act == Act.Climb) { p[ROT] = -90; p[HA] = -8; p[T1X] = -48; p[T2X] = -50; }
                    return p;
                case Act.Crouch:
                case Act.Stalk:
                    p = StandPose();
                    p[BY] = -20; p[BA] = 9; p[RX] = 31; p[HX] = 29; p[HY] = -28; p[N1X] = 26; p[N2X] = 21;
                    p[T0Y] = -26; p[T1X] = -50; p[T1Y] = -22; p[T2X] = -60; p[T2Y] = -34 + Sin(t * 13) * 7;
                    p[PUP] = 1; p[EAR] = 0.25;
                    if (act == Act.Stalk) { p[BX] += Sin(t * 19) * 2.2; p[BY] -= 3; }
                    return p;
                case Act.Jump:
                case Act.Fall:
                    // Вверх — вытянулся за передними лапами, наверху поджал все, вниз — выставил передние
                    p = StandPose();
                    double dir = Math.Max(-1, Math.Min(1, speed / 560)), up = Math.Max(0, -dir), dn = Math.Max(0, dir), ap = 1 - Math.Abs(dir);
                    p[BA] = -30 * up + 27 * dn; p[BY] = -30; p[RX] = 30 + 5 * up + 2 * dn; p[RY] = 16 - 1.5 * up; p[ARCH] = 5 * ap + 2 * dn; p[BOX] = 0.5;
                    p[HX] = 27 - 2 * ap; p[HY] = -50 - 13 * up + 12 * dn; p[HA] = -8 * up + 5 * dn;
                    p[N1X] = 45 * up + 26 * ap + 39 * dn; p[N1Y] = -43 * up - 14 * ap + 3 * dn; p[N2X] = p[N1X] - 6; p[N2Y] = p[N1Y] + 4 * up - 3 * dn;
                    p[K1X] = -46 * up - 16 * ap - 40 * dn; p[K1Y] = 7 * up - 11 * ap - 25 * dn; p[K2X] = p[K1X] - 5; p[K2Y] = p[K1Y] - 3;
                    p[T0X] = -32; p[T0Y] = -30 + 12 * up - 12 * dn; p[T1X] = -50; p[T1Y] = -24 + 14 * up - 28 * dn; p[T2X] = -62; p[T2Y] = -40 + 34 * up - 38 * dn;
                    p[PUP] = 0.9; p[EAR] = 0.25 * up;
                    return p;
                case Act.Land:
                    // Принял вес на передние лапы, присел и выпрямился
                    p = StandPose();
                    double sq = Math.Sin(Math.PI * Math.Min(1, actT / 0.2 * 0.7 + 0.15));
                    p[BY] = -36 + 13 * sq; p[RY] = 16 - 1.5 * sq; p[RX] = 30 + 3 * sq; p[BA] = 6 * sq; p[HY] = -56 + 19 * sq; p[EYE] = 0.6; p[T0Y] = -41 + 13 * sq; p[T1Y] = -44 + 9 * sq; p[T2Y] = -74 + 4 * sq; return p;
                case Act.Sleep:
                    double air = Sin(t * 1.5);
                    if (sleepOnBack)
                    {
                        // На спине: лапки поджаты, во сне иногда подрагивают
                        double jerk = Sin(t * 0.37) > 0.93 ? Sin(t * 30) * 1.5 : 0;
                        p = Make(-4, -17 - air * 0.6, 0, 31, 17 + air, 28, -27 - air * 0.5, 62, 13 + jerk, 7, -12, -19 - jerk, -33, -10, -50, 0, -60, -7);
                        p[N1Y] = -34 - air; p[N2Y] = -31 - air; p[K1Y] = -31 - air; p[K2Y] = -29 - air; p[FLIP] = -1; p[HIP] = 1; p[MOUTH] = air > 0.2 ? 0.25 : 0;
                    }
                    else
                    {
                        // Клубком: спина куполом, голова на лапах, хвост обёрнут вокруг
                        p = Make(-6, -20 - air * 0.6, 0, 31, 20 + air, 15, -22 - air * 0.4, 8, 14, 10, -14, -18, -32, -12, -52, 4, -10, -4);
                        p[ARCH] = 5 + air * 0.6; p[HIP] = 0.5; p[EAR] = 0.25;
                    }
                    p[EYE] = 0;
                    return p;
                case Act.Groom: return WashUp();
                case Act.Stretch:
                    // Сначала передние лапы вперёд, грудь к полу; потом перетёк вперёд и вытянул назад заднюю
                    p = StandPose();
                    double sl = Math.Max(0.1, Math.Min(actLen, 2.7)), v1 = actT / sl, one = Ease(v1 / 0.2) * (1 - Ease((v1 - 0.46) / 0.16)), two = Ease((v1 - 0.5) / 0.18) * (1 - Ease((v1 - 0.86) / 0.14)), quiver = Sin(t * 38) * 0.35;
                    p[BA] = 21 * one - 9 * two; p[BY] = -37 + 7 * one - 2 * two + quiver * one; p[RX] = 29 + 5 * one + 4 * two; p[BX] = -4 - 4 * one + 6 * two; p[ARCH] = -4 * one - 2 * two; p[BOX] = 0.35 * Math.Max(one, two);
                    p[HX] = 25 + 5 * one + 8 * two; p[HY] = -60 + 32 * one - 7 * two; p[HA] = -4 * one - 13 * two;
                    p[N1X] = 17 + 26 * one + 5 * two; p[N2X] = 11 + 26 * one + 7 * two; p[K1X] = -21 - 4 * one - 25 * two; p[K1Y] = -5 * two + quiver * 2 * two; p[K2X] = -27 - 2 * one + 8 * two;
                    p[T0Y] = -42 - 5 * one; p[T1X] = -48 + 4 * one; p[T1Y] = -47 - 14 * one + 6 * two; p[T2X] = -44 + 2 * one - 18 * two; p[T2Y] = -73 - 12 * one + 14 * two;
                    p[EYE] = one > 0.3 ? 0 : two > 0.3 ? -1 : 0.8; p[MOUTH] = 1.1 * Ease((one - 0.6) / 0.4); p[EAR] = 0.45 * one + 0.2 * two;
                    return p;
                case Act.Hiss:
                {
                    double mad = Rage(); p = StandPose();
                    p[BY] = -30; p[HX] = 28; p[HY] = -44 + 3 * mad; p[HA] = -7 * mad; p[MOUTH] = 1.45 * mad; p[EAR] = 1; p[EYE] = 0.5; p[PUP] = 0.2;
                    return p;
                }
                case Act.Mount:
                {
                    // Передние лапы держатся за верх окна, задние отталкиваются от стенки и заступают наверх
                    p = StandPose(); p[BOX] = 0.7; p[BX] = -5; p[BY] = -39; p[RX] = 31; p[RY] = 15; p[HX] = 28; p[HY] = -60;
                    double part = Math.Min(1, actT / actLen), e = Ease(part), inside, high; Cat.MountPath(part, out inside, out high);
                    double fi = 90 * (1 - e) * Math.PI / 180, co = Math.Cos(fi), si = Math.Sin(fi);
                    p[ROT] = -90 * (1 - e);
                    for (int i = 0; i < 4; i++)
                    {
                        bool hind = i > 1; double wx = hind ? 0 : 20 - i * 6, wy = hind ? 22 + (i - 2) * 6 : 0, rx = wx - inside, ry = wy - high, late = (i % 2) * 0.1;
                        double go = hind ? Ease((part - 0.42 - late) / 0.42) : Ease((part - 0.34 - late) / 0.36); int n = N1X + i * 2; double home = i == 0 ? 17 : i == 1 ? 11 : i == 2 ? -21 : -27;
                        p[n] = Mix(rx * co - ry * si, home, go); p[n + 1] = Mix(rx * si + ry * co, 0, go) - Sin(Math.PI * go) * (hind ? 12 : 8);
                    }
                    p[HA] = 10 * Sin(Math.PI * part); p[ARCH] = 6 * Sin(Math.PI * part); p[EAR] = 0.3 * (1 - e); p[PUP] = 0.7;
                    p[T1X] = -50; p[T1Y] = -40 + 14 * (1 - e); p[T2X] = -52; p[T2Y] = -64 + 40 * (1 - e);
                    return p;
                }
                case Act.Beg: return Plead(t);
                case Act.Eat:
                {
                    // Набрал корм, приподнял голову и жуёт, снова к миске; изредка оглядывается
                    p = StandPose();
                    double part = actT / 1.55 % 1, down = 1 - Ease((part - 0.42) / 0.14) + Ease((part - 0.86) / 0.14), chew = Sin(t * 21), nibble = Sin(t * 13);
                    bool look = (int)(actT / 1.55) % 3 == 2;
                    p[BA] = 8 + 5 * down; p[BY] = -33 + 2 * down; p[T0Y] = -40; p[HX] = 29 + 2 * down + nibble * 0.5 * down; p[HY] = -43 + 20 * down + nibble * 1.8 * down + chew * 0.5 * (1 - down); p[HA] = 6 + 15 * down + (look ? -8 * (1 - down) : 0) + chew * 1.2 * (1 - down);
                    p[EYE] = down > 0.5 ? 0.15 : look ? 1 : -1; p[MOUTH] = down > 0.5 ? (nibble > 0 ? 0.45 : 0.1) : 0.17 + 0.17 * chew; p[EAR] = 0.12 * down + 0.05 * chew * (1 - down);
                    p[T2X] += Sin(t * 2.6) * 9; p[T2Y] += Sin(t * 2.6 + 1) * 5;
                    return p;
                }
                case Act.Bat:
                    p = SitPose();
                    double hit = Sin(t * 19.6);
                    p[HX] = 14; p[HY] = -59; p[N1X] = 32 + hit * 6; p[N1Y] = -26 - hit * 12; p[N2X] = 27 - hit * 6; p[N2Y] = -20 + hit * 10; p[PUP] = 1; p[EAR] = 0.1;
                    p[T2X] += Sin(t * 9) * 7;
                    return p;
                case Act.Scratch: return Claws(t);
                case Act.Yawn:
                    // Набрал воздуха, зевнул во всю пасть, облизнулся
                    p = SitPose();
                    double ya = Ease((actT - 0.3) / 0.6) * Ease((2.1 - actT) / 0.4);
                    p[HA] = -16 * ya; p[HY] = -65 - 4 * ya; p[MOUTH] = 1.7 * ya; p[EYE] = actT < 0.3 ? 0.6 : actT < 2.2 ? 0 : 0.5; p[EAR] = 0.6 * ya; p[BY] -= 1.5 * ya;
                    return p;
                case Act.Loaf:
                    p = Make(-2, -18 - breath * 0.4, 0, 33, 17 + breath * 0.5, 19, -37 - breath * 0.7, 0, 16, 12, -14, -18, -32, -12, -50, 0, -14, -4);
                    p[BOX] = 0.35; p[HIP] = 0.7; p[EYE] = Sin(t * 0.7) > 0.2 ? 0 : 0.6; p[HA] = Sin(t * 0.35) * 4; p[T2X] += Sin(t * 1.3) * 4;
                    return p;
                case Act.Hang:
                    // Лежит животом на краю окна, лапы и хвост болтаются внизу
                    double sw1 = Sin(t * 1.5) * 2.5;
                    p = Make(-2, -13 - breath * 0.4, 0, 35, 14.5 + breath * 0.6, 27, -22 - breath * 0.5, 9, 17 + sw1, 9 - sw1, -17 + sw1 * 0.7, -25 - sw1 * 0.7, -34, -12, -50, 6, -44 + Sin(t * 1.1) * 9, 42);
                    p[N1Y] = 23; p[N2Y] = 18; p[K1Y] = 20; p[K2Y] = 16; p[BOX] = 0.3; p[EYE] = Sin(t * 0.5) > 0 ? 0 : 0.45; p[EAR] = 0.2;
                    return p;
                case Act.Roll:
                    double wob = Sin(t * 3.2);
                    p = Make(-4, -16.5, wob * 4, 31, 16.5, 27, -27, 100 + wob * 12, 15 + wob * 4, 9 - wob * 4, -17 - wob * 4, -22 + wob * 4, -33, -10, -50, 0, -58, -8 + wob * 6);
                    double kf = kick > 0 ? 24 : 4, ka2 = kick > 0 ? 7 : 3; // чешут пузо — брыкается
                    p[N1Y] = -38 - Sin(t * 5) * 4; p[N2Y] = -36 + Sin(t * 5) * 4; p[K1Y] = -34 + Sin(t * kf) * ka2; p[K2Y] = -33 - Sin(t * kf) * ka2;
                    p[FLIP] = -1; p[HIP] = 1; p[PUP] = 1; p[EYE] = Sin(t * 0.9) > 0.3 ? -1 : 1;
                    return p;
                case Act.Knead:
                    // Месит передними лапками по очереди и жмурится
                    p = SitPose();
                    double kn = Sin(t * 5.5);
                    p[BA] = -38; p[BY] = -25; p[RX] = 28; p[HX] = 17 + kn * 0.8; p[HY] = -56 + Math.Abs(kn) * 1.5; p[HA] = 5 + kn * 3;
                    p[N1X] = 25; p[N2X] = 19; p[N1Y] = -Math.Max(0, kn) * 9; p[N2Y] = -Math.Max(0, -kn) * 9; p[EYE] = -1; p[T2X] += Sin(t * 2) * 7;
                    return p;
                case Act.Itch:
                    p = SitPose();
                    double it = Sin(t * 34);
                    p[BA] = -46; p[HX] = 8; p[HY] = -54 + it * 0.7; p[HA] = -20 + it * 1.5; p[K1X] = -13 + it * 2.5; p[K1Y] = -50 + it * 4; p[EYE] = -1; p[EAR] = 0.3;
                    return p;
                case Act.Spin:
                    p = StandPose(); stride = actT * 130; Walk(p);
                    p[HX] = 25; p[HY] = -59; p[HA] = 6; p[PUP] = 1; p[EAR] = 0.2; p[MOUTH] = 0.4; p[T1X] = -50; p[T1Y] = -36; p[T2X] = -58; p[T2Y] = -52;
                    return p;
                case Act.Dance:
                    // Два притопа в секунду, лапы вверх по очереди
                    p = SitPose();
                    double be = Sin(t * Math.PI * 2), hop = Math.Abs(Math.Cos(t * Math.PI * 2)), din = Ease(actT / 0.35);
                    p[BX] = 0; p[BY] = -35 + hop * 2.5; p[BA] = -80; p[RX] = 30 - hop; p[HX] = 4; p[HY] = -77 + hop * 3.5; p[ROT] = be * 8 * din; p[HA] = be * 9 * face * din;
                    p[EYE] = Sin(t * 0.8) > 0 ? -1 : 1; p[MOUTH] = Sin(t * 0.8) > 0 ? 0.5 : 0; p[T2X] += be * 10;
                    armL = P(Mix(-8, -29 - be * 3, din), Mix(-6, -56 - be * 15, din)); armR = P(Mix(8, 29 - be * 3, din), Mix(-6, -56 + be * 15, din));
                    return p;
                case Act.Box:
                    // Сидит в коробке: выглядывает, прячется по уши, снова выныривает
                    p = SitPose();
                    double q = actT % 9, hide = nap ? 0 : Ease((q - 4) / 0.22) * (1 - Ease((q - 6.6) / 0.16));
                    p[BX] = 0; p[HX] = 0; p[BA] = -70; p[BY] = -24; p[HY] = nap ? -39 - Sin(t * 1.5) * 0.8 : -59 + 31 * hide - breath * 0.7;
                    p[HA] = nap ? 7 : Sin(t * 0.9) * 4 * (1 - hide); p[EYE] = nap ? 0 : 1; p[PUP] = nap ? 0.5 : 0.95; p[EAR] = nap ? 0.25 : 0.1 * hide;
                    p[T0X] = 0; p[T0Y] = -10; p[T1X] = 20; p[T1Y] = -44 + 20 * hide; p[T2X] = 20 + Sin(t * 1.7) * 26; p[T2Y] = nap ? -30 : -70 + 34 * hide;
                    boxHide = hide;
                    return p;
                case Act.Type: return Board(actT / Out, t);
                case Act.Stow: return Board(1 - actT / 0.85, t);
                case Act.Watch:
                    // Смотрит чуть вверх, иногда наклоняет голову или настораживает уши
                    p = SitPose();
                    double nod = Math.Pow(Math.Max(0, Sin(t * 0.43)), 12), wow = Math.Pow(Math.Max(0, Sin(t * 0.29 + 2)), 30);
                    p[BY] -= breath * 0.4; p[HY] = -66 - breath * 0.7 - wow * 4; p[HX] = 11;
                    p[HA] = -9 + nod * 20 + Sin(t * 0.8) * 1.5; p[PUP] = 0.75 + wow * 0.25; p[EAR] = -0.15 * wow;
                    p[T2X] += Sin(t * 1.1) * 9; p[T2Y] += Sin(t * 1.1 + 1) * 4;
                    return p;
                case Act.Pet:
                    p = SitPose();
                    p[HA] = -7 + Sin(t * 3.4) * 5; p[HY] = -67; p[EYE] = -1; p[EAR] = 0.3; p[T2X] += Sin(t * 3) * 8;
                    return p;
                case Act.Held:
                    double sw = Sin(t * 4);
                    p = Make(-2, -38, -76, 27, 16, 4, -68, 0, 13 + sw * 2, 8 - sw * 2, 5 + sw * 3, -5 - sw * 3, -8, -14, -16, 4, -4 + sw * 5, 12);
                    p[N1Y] = -34; p[N2Y] = -30; p[K1Y] = -2; p[K2Y] = 0; p[PUP] = 0.9; p[EAR] = 0.35;
                    return p;
                default:
                    p = SitPose();
                    p[BY] -= breath * 0.4; p[HY] -= breath * 0.7;
                    double tip = Math.Pow(Math.Max(0, Sin(t * 0.61)), 14) * Sin(t * 11), shift = Sin(t * 0.37);
                    p[T2X] += Sin(t * 1.7) * 7 + tip * 9; p[T2Y] += Sin(t * 1.7 + 1) * 3 - Math.Abs(tip) * 5; p[BX] += shift * 1.1; p[HX] += shift * 1.8; p[HA] += shift * 1.6;
                    if (act == Act.Look) p[HA] = Sin(t * 1.3) * 9;
                    return p;
            }
        }

        /// <summary>Одна лапа. Доля duty цикла она стоит на земле и уезжает назад ровно с той скоростью, с какой идёт кот, потом переносится вперёд.</summary>
        static void Leg(double[] p, int i, double phase, double duty, double reach, double lift, double late)
        {
            double u = phase - Math.Floor(phase);
            if (u < duty) { p[i] += reach * (1 - 2 * u / duty); return; }
            double s = (u - duty) / (1 - duty), e = s * s * (3 - 2 * s);
            p[i] += reach * (2 * e - 1);
            p[i + 1] = -lift * Math.Sin(Math.PI * Math.Pow(s, late));
        }

        /// <summary>Шаг: лапы по одной, задняя левая, передняя левая, задняя правая, передняя правая.</summary>
        void Walk(double[] p)
        {
            // Снято с живой кошки: шаг широкий, спина почти не качается, голова плывёт ровно
            const double duty = 0.68, reach = 16;
            double u = stride / (2 * reach / duty), w = u * 2 * Math.PI;
            p[BOX] = 0.9; p[BX] = -4; p[RX] = 31; p[RY] = 15.5;
            p[N1X] = 17; p[N2X] = 15; p[K1X] = -23; p[K2X] = -25;
            Leg(p, K1X, u, duty, reach, 5, 0.85); Leg(p, N1X, u - 0.22, duty, reach, 12, 1.35);
            Leg(p, K2X, u - 0.5, duty, reach, 5, 0.85); Leg(p, N2X, u - 0.72, duty, reach, 12, 1.35);
            p[BY] = -42 - Math.Cos(2 * w) * 0.8; p[BA] = -1 + Sin(2 * w + 0.8) * 0.9;
            p[HX] = 28 + Sin(2 * w) * 0.5; p[HY] = -66 - Math.Cos(2 * w - 0.9) * 0.7; p[HA] = -7 + Sin(w) * 1.6;
            // Хвост отходит от спины назад и загибается вверх, кончик запаздывает
            p[T0X] = -34; p[T0Y] = -47; p[T1X] = -52; p[T1Y] = -49 + Sin(w - 0.5) * 4; p[T2X] = -53 + Sin(w - 1.9) * 5; p[T2Y] = -88 + Sin(w - 1.2) * 5;
            p[WAVE] = 5; tailWave = w;
        }

        /// <summary>Галоп: задние лапы толкают почти вместе, спина сжимается и вытягивается.</summary>
        void Gallop(double[] p)
        {
            // Две фазы: лапы собрались под животом, спина дугой — и вытянулся стрелой
            const double duty = 0.34, reach = 23;
            double u = stride / (2 * reach / duty), w = u * 2 * Math.PI, stretch = Math.Cos(w - 2.75), far = Math.Max(0, stretch), near = Math.Max(0, -stretch);
            p[N1X] = 17; p[N2X] = 13; p[K1X] = -17; p[K2X] = -21;
            Leg(p, K1X, u, duty, reach, 12, 0.9); Leg(p, K2X, u - 0.08, duty, reach, 12, 0.9);
            Leg(p, N1X, u - 0.52, duty, reach, 14, 1.2); Leg(p, N2X, u - 0.61, duty, reach, 14, 1.2);
            p[RX] = 31 + stretch * 4; p[RY] = 15.5 - stretch * 1.1; p[ARCH] = 7 * near - 2.5 * far; p[BOX] = 0.8;
            p[BY] = -39 - far * 5 - near * 2; p[BA] = Sin(w - 1.3) * 8;
            p[HX] = 31 + stretch * 4; p[HY] = -53 - far * 5 + Sin(w - 1.3) * 3; p[HA] = -5 - Sin(w - 1.3) * 3;
            p[T0X] = -33; p[T0Y] = -43 - far * 3; p[T1X] = -52; p[T1Y] = -48 - stretch * 5; p[T2X] = -72; p[T2Y] = -50 + Sin(w - 2.4) * 8; p[EAR] = 0.55; p[PUP] = 0.8; p[WAVE] = 5; tailWave = w;
        }

        // ---------- Клавиатура ----------

        const double Out = 1.15; // за столько кот достаёт её из-за спины и ставит перед собой
        double kx, ky, ka, ks; bool boardFront, armBack;
        Point armL, armR; // лапы за клавиатурой, прямо в координатах экрана

        static double Mix(double a, double b, double k) { return a + (b - a) * k; }
        /// <summary>Высота удара: опустилась и поднялась.</summary>
        static double Hit(double v) { return v <= 0 || v >= 1 ? 0 : Math.Pow(Math.Sin(Math.PI * v), 0.7); }

        /// <summary>Кот сидит лицом к зрителю. Доля u: 0 — просто сидит, 1 — клавиатура стоит перед ним.</summary>
        double[] Board(double u, double t)
        {
            double[] p = SitPose();
            u = Math.Max(0, Math.Min(1, u));
            double reach = Ease(u / 0.25), pull = Ease((u - 0.22) / 0.3), swing = Ease((u - 0.52) / 0.28), drop = Ease((u - 0.8) / 0.2);
            // Правая лапа ныряет за спину, вытаскивает клавиатуру сбоку, проносит вперёд, обе ставят её на пол
            kx = Mix(Mix(6, 47, pull), 0, swing); ky = Mix(Mix(-27, -34, pull), -13, swing) * (1 - drop); ka = Mix(Mix(84, 62, pull), 0, swing);
            ks = u < 0.12 ? 0 : Mix(0.72, 1.12, swing);
            boardFront = swing > 0.02; armBack = reach > 0.35 && !boardFront;

            double a = ka * Math.PI / 180, grip = 22 * ks * swing;
            armR = P(Mix(Mix(8, 20, reach), kx + grip * Math.Cos(a), Math.Max(pull, swing)), Mix(Mix(-5, -30, reach), ky - 7 + grip * Math.Sin(a), Math.Max(pull, swing)));
            armL = P(Mix(-8, kx - 24 * ks, swing), Mix(-5, ky - 7, swing));
            double hl = Hit(tap[0]) * drop, hr = Hit(tap[1]) * drop, up = Mix(-13, -20, active);
            armL = P(Mix(armL.X, keyX[0], drop), Mix(armL.Y, Mix(up, -10, hl), drop));
            armR = P(Mix(armR.X, keyX[1], drop), Mix(armR.Y, Mix(up, -10, hr), drop));

            double busy = Math.Sin(Math.PI * Math.Max(0, Math.Min(1, u)));
            p[HX] = 4; p[BX] = 0; p[HY] = -63 + 2.5 * drop + (hl + hr) * 1.5; p[BY] = -27 + (hl + hr) * 0.6;
            p[HA] = 9 * reach * (1 - swing) + (hr - hl) * 3.2 * face; // оглядывается, потом кивает в сторону бьющей лапы
            p[EAR] = 0.12 * busy + 0.1 * Math.Max(hl, hr); p[PUP] = 0.7;
            p[T2X] += Sin(t * 2.6) * 8; p[T2Y] += Sin(t * 2.6 + 1) * 5;
            return p;
        }

        // ---------- «Дай покушать» ----------

        /// <summary>Сидит столбиком, лапки сложены вместе и машут сверху вниз: плавно вверх, замер, резко вперёд и вниз.</summary>
        double[] Plead(double t)
        {
            double q = t / 0.8 % 1, k = Ease(actT / 0.35);
            double h = q < 0.42 ? Ease(q / 0.42) : q < 0.54 ? 1 : q < 0.8 ? 1 - Ease((q - 0.54) / 0.26) : 0; // 1 — лапы над мордой
            double[] p = SitPose();
            p[BX] = -2 - (1 - h) * 1.5; p[BY] = -35 - h * 1.5; p[BA] = -80; p[RX] = 30 + h; p[RY] = 16.5; p[HIP] = 1;
            p[HX] = 6 - (1 - h) * 5; p[HY] = -77 - h * 2; p[HA] = -13 + (1 - h) * 5 + Sin(t * 1.5) * 5; // запрокинул голову и смотрит на хозяина
            p[K1X] = 5; p[K2X] = 3;
            double a = (38 - 118 * h) * Math.PI / 180, r = 30 + 3 * h;
            // Из положения «лапы на полу» поднимаются к груди, потом машут
            p[N1X] = Mix(12, 10 + r * Math.Cos(a), k); p[N1Y] = Mix(0, -47 + r * Math.Sin(a), k);
            p[N2X] = p[N1X] + 1; p[N2Y] = p[N1Y] - 1;
            p[PUP] = 1; p[EAR] = 0.12 * (1 - h); p[MOUTH] = Sin(t * 2.1) > 0.35 ? 0.9 : 0;
            p[T2X] += Sin(t * 5) * 9; p[T2Y] += Sin(t * 5 + 1) * 6;
            return p;
        }

        // ---------- Умывание ----------

        // Где лапа относительно головы: доля круга, вперёд, вниз. Ухо, глаз, щека — дважды, потом грудь, рот, грудь.
        static readonly double[][] WashPath =
        {
            new[] { 0.0, 17, -20 }, new[] { 0.09, 15, -8 }, new[] { 0.21, 6, 7 }, new[] { 0.31, 17, -20 }, new[] { 0.40, 15, -8 }, new[] { 0.52, 6, 7 },
            new[] { 0.60, 14, 25 }, new[] { 0.68, 12, 21 }, new[] { 0.90, 12, 21 }, new[] { 1.0, 17, -20 }
        };
        double tongue; int washed;

        double[] WashUp()
        {
            double u = actT / Cat.Wash % 1, k = Ease(actT / 0.25) * Ease((actLen - actT) / 0.2);
            int i = 0; while (i < WashPath.Length - 2 && u >= WashPath[i + 1][0]) i++;
            double[] a = WashPath[i], b = WashPath[i + 1]; double m = Ease((u - a[0]) / (b[0] - a[0]));
            double lick = Ease((u - 0.64) / 0.05) * Ease((0.92 - u) / 0.05), rub = 1 - Ease((u - 0.5) / 0.08) + Ease((u - 0.94) / 0.06), lap = Sin((u - 0.68) / 0.22 * Math.PI * 6);
            double[] p = SitPose();
            p[HX] = 9 + 2 * lick; p[HY] = -64 + (3 + lap * 1.3) * lick + (m - 0.5) * 1.5 * rub; p[HA] = 9 * rub * k + (11 + lap * 2) * lick;
            double sx = p[HX] * 0.57 + Mix(a[1], b[1], m), sy = p[HY] + Mix(a[2], b[2], m) + lap * 1.5 * lick;
            p[N2X] = Mix(p[N2X], sx / 0.57, k); p[N2Y] = Mix(0, sy + 5, k);
            p[EYE] = rub > 0.5 ? -1 : 0.75; p[EAR] = 0.35 * rub * k; tongue = lick * (0.6 + 0.4 * lap);
            p[T2X] += Sin(time * 1.6) * 6;
            return p;
        }

        // ---------- Когти ----------

        double[] Claws(double t)
        {
            double w = actT * Math.PI * 3, k = Ease(actT / 0.35);
            // Тянет вниз с нажимом, возвращает лапу быстро
            double one = Math.Sin(w + 0.5 * Math.Sin(w)), two = -one;
            double[] p;
            if (wall)
            {
                p = SitPose();
                p[BX] = -3; p[BY] = -33; p[BA] = -70; p[RX] = 29; p[RY] = 17; p[HX] = 9 + one * 0.8; p[HY] = -72 + one * 1.5; p[HA] = -10 + one * 2; p[HIP] = 0.75;
                p[N1X] = 37; p[N1Y] = -56 + one * 12; p[N2X] = 37; p[N2Y] = -56 + two * 12; p[K1X] = 5; p[K2X] = -2;
            }
            else
            {
                p = StandPose();
                p[BA] = 17; p[BY] = -33 + one * 0.7; p[RX] = 31; p[HX] = 25; p[HY] = -49 + one * 1.3; p[HA] = -2; p[K1X] = -27; p[K2X] = -14;
                p[N1X] = 43 - one * 9; p[N1Y] = -Math.Max(0, -Math.Cos(w)) * 9;
                p[N2X] = 41 - two * 9; p[N2Y] = -Math.Max(0, Math.Cos(w)) * 12;
                p[T1X] = -44; p[T1Y] = -56; p[T2X] = -36 + Sin(t * 5) * 6; p[T2Y] = -80;
            }
            p[EYE] = 0.75; p[PUP] = 0.8; p[EAR] = 0.3 * k;
            return p;
        }

        /// <summary>Следы когтей на краю окна. Когда кот закончил, исчезают: окно не пострадало.</summary>
        void DrawMarks(DrawingContext dc)
        {
            double g = Math.Min(1, actT / 1.2) * Ease((actLen - actT) / 0.5); if (g < 0.03) return;
            dc.PushOpacity(g);
            for (int i = 0; i < (wall ? 3 : 4); i++)
            {
                double x = wall ? 38.5 + i * 3 : 29 + i * 6.5, y = wall ? -72 + i % 2 * 6 : 3 + i % 2 * 2;
                Point a = P(x * c, y), b = wall ? P((x - 0.8) * c, y + 34) : P((x - 5) * c, y + 13);
                dc.DrawLine(Line(Color.FromArgb(0xA0, 0x20, 0x20, 0x28), 3.2), a, b); dc.DrawLine(Line(Color.FromRgb(0xF4, 0xF4, 0xF8), 1.4), a, b);
            }
            dc.Pop();
        }

        static double Ease(double v) { v = Math.Max(0, Math.Min(1, v)); return v * v * (3 - 2 * v); }

        void DrawBoard(DrawingContext dc)
        {
            if (ks < 0.05) return;
            dc.PushTransform(new TranslateTransform(kx, ky)); dc.PushTransform(new RotateTransform(ka)); dc.PushTransform(new ScaleTransform(ks, ks));
            Color ink = Color.FromRgb(0x3A, 0x33, 0x40);
            dc.DrawGeometry(B(Color.FromRgb(0xC9, 0xBE, 0xB2)), Line(ink, 2.4), Poly(P(-27, 0), P(-27, -3.5), P(-21, -15), P(21, -15), P(27, -3.5), P(27, 0)));
            dc.DrawGeometry(B(Color.FromRgb(0xF3, 0xEC, 0xE2)), null, Poly(P(-26, -3.5), P(-20.5, -14), P(20.5, -14), P(26, -3.5)));
            for (int row = 0; row < 3; row++)
            {
                double y0 = -13 + row * 3.1, y1 = y0 + 2.3, w0 = Half(y0), w1 = Half(y1);
                for (int i = 0; i < 9; i++)
                {
                    double l = -1 + i * 2 / 9.0 + 0.03, r = -1 + (i + 1) * 2 / 9.0 - 0.03, mid = (l + r) / 2 * w1 * ks;
                    bool lit = act == Act.Type && row == 1 && (Hit(tap[0]) > 0.6 && Math.Abs(mid - keyX[0]) < 3.6 || Hit(tap[1]) > 0.6 && Math.Abs(mid - keyX[1]) < 3.6);
                    bool accent = i == 0 && row == 0 || i == 8 && row > 0;
                    dc.DrawGeometry(B(lit ? Color.FromRgb(0x6F, 0xD3, 0xFF) : accent ? Color.FromRgb(0xF2, 0x8C, 0x4B) : Color.FromRgb(0x8C, 0x86, 0x9A)), null, Poly(P(l * w0, y0), P(r * w0, y0), P(r * w1, y1), P(l * w1, y1)));
                }
            }
            dc.Pop(); dc.Pop(); dc.Pop();
        }
        static double Half(double y) { return 19.5 + (y + 14) / 10.5 * 5; }
        static Geometry Poly(params Point[] p)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open()) { x.BeginFigure(p[0], true, true); for (int i = 1; i < p.Length; i++) x.LineTo(p[i], true, true); }
            g.Freeze(); return g;
        }

        // ---------- Рисование ----------

        // Кисти и перья повторяются из кадра в кадр, поэтому берутся из запаса
        static readonly Dictionary<uint, SolidColorBrush> brushes = new Dictionary<uint, SolidColorBrush>();
        static readonly Dictionary<ulong, Pen> pens = new Dictionary<ulong, Pen>();
        static uint Key(Color c) { return (uint)(c.A << 24 | c.R << 16 | c.G << 8 | c.B); }
        static SolidColorBrush B(Color c)
        {
            SolidColorBrush b;
            if (brushes.TryGetValue(Key(c), out b)) return b;
            if (brushes.Count > 2000) brushes.Clear();
            b = new SolidColorBrush(c); b.Freeze(); return brushes[Key(c)] = b;
        }
        static Pen Line(Color c, double w)
        {
            uint size = (uint)Math.Round(Math.Max(0, w) * 20); ulong key = (ulong)Key(c) << 32 | size; Pen p;
            if (pens.TryGetValue(key, out p)) return p;
            if (pens.Count > 4000) pens.Clear();
            p = new Pen(B(c), size / 20.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
            p.Freeze(); return pens[key] = p;
        }
        static Geometry Curve(Point a, Point c, Point b)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open()) { x.BeginFigure(a, false, false); x.QuadraticBezierTo(c, b, true, true); }
            g.Freeze(); return g;
        }
        static Geometry Shape(params Point[] p) // p[0] — начало, дальше пары «опорная точка, конец»
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open()) { x.BeginFigure(p[0], true, true); for (int i = 1; i + 1 < p.Length; i += 2) x.QuadraticBezierTo(p[i], p[i + 1], true, true); }
            g.Freeze(); return g;
        }
        static Point P(double x, double y) { return new Point(x, y); }

        static Color Blend(Color a, Color b, double k) { return Color.FromRgb((byte)(a.R + (b.R - a.R) * k), (byte)(a.G + (b.G - a.G) * k), (byte)(a.B + (b.B - a.B) * k)); }

        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(Zoom, Zoom));
            dc.PushTransform(new TranslateTransform(AX, AY));
            if (cot && (act == Act.Type || act == Act.Stow || act == Act.Beg)) DrawCot(dc, true); // клавиатура стоит на бортике
            if (cot) dc.PushTransform(new TranslateTransform(0, -Cot.Lift));
            if (shadow > 0.03 && !cot)
            {
                dc.PushOpacity(shadow);
                dc.DrawEllipse(Ground, null, P(cur[BX] * c, 1), 14 + cur[RX] * (0.45 + 0.55 * Math.Abs(c)) * (1 + squash), 5);
                dc.Pop();
            }
            if (act == Act.Run && mix > 0.5)
                for (int i = 0; i < 2; i++)
                {
                    double len = 2 * 23 / 0.34, ph = (stride / len + i * 0.5) % 1, x = -face * (26 + ph * 46 + i * 4), y = -3 - ph * 5, r = 4 + ph * 5; Color dust = Color.FromArgb((byte)(0x9C * (1 - ph) * Math.Min(1, ph * 6)), 0xB4, 0x9C, 0x8C);
                    dc.DrawGeometry(null, Line(dust, 1.5), Curve(P(x - r * face, y + 2), P(x - r * 0.9 * face, y - r * 1.6), P(x + r * 0.3 * face, y - r * 0.5)));
                    dc.DrawGeometry(null, Line(dust, 1.5), Curve(P(x + r * 0.3 * face, y - r * 0.5), P(x + r * 1.5 * face, y - r * 1.1), P(x + r * 1.5 * face, y + 2))); dc.DrawLine(Line(dust, 1.2), P(x - face * (r + 5), y + 3), P(x - face * (r + 16), y + 1));
                }
            dc.PushTransform(new RotateTransform(lean, 0, act == Act.Held ? -74 : 0));
            dc.PushTransform(new ScaleTransform(1 + squash * 0.8, 1 - squash));
            dc.PushTransform(new RotateTransform(cur[ROT] * (act == Act.Dance ? 1 : c)));
            if (act != Act.Box) Body(dc);
            dc.Pop(); dc.Pop(); dc.Pop();
            if (act == Act.Box)
            {
                DrawCrate(dc, false);
                dc.PushClip(Above); Body(dc); dc.Pop();
                DrawCrate(dc, true);
                if (!nap && boxHide < 0.3 && mix > 0.9)
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Point q = P(i * 17, -33); Pen toe = Line(Blend(Skin.Paw, Skin.Line, 0.55), 1.1);
                        dc.DrawEllipse(B(Skin.Paw), Line(Skin.Line, 1.4), q, 6.6, 4.8); dc.DrawLine(toe, P(q.X - 2, -31.5), P(q.X - 2, -29)); dc.DrawLine(toe, P(q.X + 2, -31.5), P(q.X + 2, -29));
                    }
            }
            if (cot) { dc.Pop(); if (act != Act.Type && act != Act.Stow && act != Act.Beg) DrawCot(dc, true); }
            if (act == Act.Hiss && Rage() > 0.5)
                for (int i = -1; i <= 1; i++)
                {
                    // Струйки воздуха из пасти
                    double go = (time * 5 + i * 0.37 + 2) % 1, near = 60 + go * 12, slant = i * 0.3; Pen air = Line(Color.FromArgb((byte)(230 * (1 - go)), 0xF4, 0xF6, 0xFF), 2), rim = Line(Color.FromArgb((byte)(120 * (1 - go)), 0x50, 0x58, 0x78), 3.6);
                    Point a1 = P(face * near, -33 + i * 5 + near * slant * 0.12), a2 = P(face * (near + 9), a1.Y + 9 * slant); dc.DrawLine(rim, a1, a2); dc.DrawLine(air, a1, a2);
                }
            foreach (Bit b in bits)
            {
                dc.PushOpacity(Math.Min(1, Math.Min((b.Life - b.Age) * 1.4, b.Kind == "dream" ? b.Age * 2 : 1)));
                double x = b.X + Sin(b.Age * 3 + b.Sway) * 5, y = b.Y - b.Age * (b.Kind == "dream" ? 5 : b.Kind == "mad" ? 3 : 26), s = b.Kind == "dream" ? 0.9 + Math.Min(0.15, b.Age * 0.3) : 0.7 + b.Age * 0.35;
                dc.PushTransform(new TranslateTransform(x, y)); dc.PushTransform(new ScaleTransform(s, s));
                if (b.Kind == "note")
                {
                    Brush ink = B(Color.FromRgb(0x5B, 0x6C, 0xC9)); Geometry stem = Curve(P(3, 6), P(3, -2), P(3, -10)), flag = Curve(P(3, -10), P(5, -6), P(10, -5));
                    dc.DrawEllipse(null, Line(Colors.White, 3), P(-1, 6), 4.4, 3.4); dc.DrawGeometry(null, Line(Colors.White, 5), stem); dc.DrawGeometry(null, Line(Colors.White, 5), flag);
                    dc.DrawEllipse(ink, null, P(-1, 6), 4.4, 3.4); dc.DrawGeometry(null, Line(Color.FromRgb(0x5B, 0x6C, 0xC9), 2.2), stem); dc.DrawGeometry(null, Line(Color.FromRgb(0x5B, 0x6C, 0xC9), 2.2), flag);
                }
                else if (b.Kind == "mad")
                {
                    // Сердитый значок: четыре загнутые чёрточки, пульсирует
                    double beat = 1 + 0.12 * Sin(b.Age * 16); dc.PushTransform(new ScaleTransform(beat, beat));
                    foreach (Pen pen in new[] { Line(Colors.White, 6.5), Line(Color.FromRgb(0xE8, 0x3A, 0x3A), 3.2) })
                        for (int i = 0; i < 4; i++) { dc.PushTransform(new RotateTransform(i * 90 + 12)); dc.DrawGeometry(null, pen, Curve(P(3, -11), P(3.5, -3.5), P(11, -3))); dc.Pop(); }
                    dc.Pop();
                }
                else if (b.Kind == "wow")
                {
                    Color red = Color.FromRgb(0xF0, 0x55, 0x45);
                    dc.DrawLine(Line(Colors.White, 9), P(0, -9), P(0, 2)); dc.DrawEllipse(Brushes.White, null, P(0, 10), 4.6, 4.6);
                    dc.DrawLine(Line(red, 5), P(0, -9), P(0, 2)); dc.DrawEllipse(B(red), null, P(0, 10), 2.7, 2.7);
                }
                else if (b.Kind == "dream")
                {
                    // Снится рыба
                    Pen rim = Line(Color.FromRgb(0x9A, 0xA6, 0xD8), 3); var puff = new[] { P(-13, 1), P(0, -6), P(13, 0), P(6, 7), P(-6, 7) };
                    foreach (Point q in puff) dc.DrawEllipse(null, rim, q, 10, 9);
                    dc.DrawEllipse(Brushes.White, rim, P(-15 * face, 20), 3, 2.6); dc.DrawEllipse(Brushes.White, rim, P(-21 * face, 27), 1.6, 1.4);
                    foreach (Point q in puff) dc.DrawEllipse(Brushes.White, null, q, 10, 9);
                    Brush blue = B(Color.FromRgb(0x5F, 0xA8, 0xE6)); double wag = Sin(time * 7) * 2.5;
                    dc.DrawGeometry(blue, null, Shape(P(7, 1), P(11, -3), P(15, -5 + wag), P(13, 1), P(15, 7 + wag), P(11, 4), P(7, 1)));
                    dc.DrawEllipse(blue, null, P(-1, 1), 10, 6); dc.DrawEllipse(Brushes.White, null, P(-6, -0.5), 1.8, 1.8); dc.DrawEllipse(B(Color.FromRgb(0x24, 0x2A, 0x44)), null, P(-6.3, -0.5), 1, 1);
                }
                else if (b.Kind == "heart")
                    dc.DrawGeometry(B(Color.FromRgb(0xFF, 0x5C, 0x7F)), Line(Colors.White, 1.4), Shape(P(0, 8), P(-13, -1), P(-7, -6), P(-2, -9), P(0, -3), P(2, -9), P(7, -6), P(13, -1), P(0, 8)));
                else
                {
                    var z = new StreamGeometry();
                    using (StreamGeometryContext zz = z.Open()) { zz.BeginFigure(P(-4, -5), false, false); zz.PolyLineTo(new[] { P(4, -5), P(-4, 5), P(4, 5) }, true, true); }
                    dc.DrawGeometry(null, Line(Colors.White, 5), z); dc.DrawGeometry(null, Line(Color.FromRgb(0x5B, 0x6C, 0xC9), 2.4), z);
                }
                dc.Pop(); dc.Pop(); dc.Pop();
            }
            dc.Pop(); dc.Pop();
        }

        /// <summary>Лапы подобраны под себя, хвост лежит поверх.</summary>
        bool Tucked(Act a) { return a == Act.Loaf || a == Act.Sleep && !sleepOnBack; }

        bool cot; double boxHide; static readonly Geometry Above = Frozen(new RectangleGeometry(new Rect(-120, -176, 240, 174)));

        /// <summary>Коробка: сначала задняя стенка, потом кот, потом передняя.</summary>
        public static void DrawCrate(DrawingContext dc, bool front)
        {
            Color ink = Color.FromRgb(0x74, 0x4C, 0x2C); Pen edge = Line(ink, 1.9);
            if (!front)
            {
                dc.DrawEllipse(Ground, null, P(0, 1), 62, 5);
                dc.DrawGeometry(B(Color.FromRgb(0xE6, 0xBF, 0x88)), edge, Poly(P(-40, -43), P(-46, -34), P(-63, -27), P(-56, -38)));
                dc.DrawGeometry(B(Color.FromRgb(0xE6, 0xBF, 0x88)), edge, Poly(P(40, -43), P(46, -34), P(63, -27), P(56, -38)));
                dc.DrawGeometry(B(Color.FromRgb(0x8A, 0x5E, 0x38)), edge, Poly(P(-46, -34), P(-40, -43), P(40, -43), P(46, -34)));
                return;
            }
            dc.DrawGeometry(B(Color.FromRgb(0xD9, 0xA9, 0x6C)), edge, Poly(P(-46, -34), P(46, -34), P(46, 0), P(-46, 0)));
            dc.DrawRectangle(B(Color.FromRgb(0xC9, 0x95, 0x58)), null, new Rect(-45, -8, 90, 7)); dc.DrawRectangle(B(Color.FromArgb(0x90, 0xF6, 0xE3, 0xBE)), null, new Rect(-6, -33, 12, 9));
            Brush mark = B(Color.FromRgb(0x9A, 0x68, 0x3C)); // нарисованная рыбка
            dc.DrawEllipse(mark, null, P(25, -17), 8, 4.6); dc.DrawGeometry(mark, null, Poly(P(31, -17), P(38, -21.5), P(38, -12.5))); dc.DrawEllipse(B(Color.FromRgb(0xD9, 0xA9, 0x6C)), null, P(20.5, -18), 1.1, 1.1);
            dc.DrawLine(Line(Color.FromRgb(0xF0, 0xCF, 0x9C), 1.4), P(-44, -32.4), P(44, -32.4));
        }

        /// <summary>Лежанка с ушками: сзади спинка и подушка, спереди мягкий бортик с лапкой.</summary>
        public static void DrawCot(DrawingContext dc, bool front)
        {
            Color ink = Color.FromRgb(0x4E, 0x5C, 0x8E), wool = Color.FromRgb(0xA4, 0xB9, 0xE8), dark = Color.FromRgb(0x86, 0x9D, 0xD4), cream = Color.FromRgb(0xFF, 0xF3, 0xDF); Pen edge = Line(ink, 1.9);
            if (!front)
            {
                dc.DrawEllipse(Ground, null, P(0, 1), 74, 5);
                for (int i = -1; i <= 1; i += 2)
                {
                    dc.DrawGeometry(B(dark), edge, Shape(P(i * 60, -24), P(i * 62, -40), P(i * 60, -52), P(i * 55, -55), P(i * 48, -54), P(i * 34, -44), P(i * 26, -34), P(i * 36, -28), P(i * 50, -24), P(i * 60, -24)));
                    dc.DrawGeometry(B(Color.FromRgb(0xF6, 0xC3, 0xCB)), null, Shape(P(i * 55, -30), P(i * 57, -40), P(i * 55, -46), P(i * 53, -48), P(i * 47, -46), P(i * 40, -40), P(i * 36, -36), P(i * 42, -32), P(i * 50, -30), P(i * 55, -30)));
                }
                dc.DrawGeometry(B(dark), edge, Shape(P(-65, -14), P(-68, -32), P(-54, -38), P(-40, -37), P(-18, -33), P(18, -33), P(40, -37), P(54, -38), P(68, -32), P(65, -14), P(40, -4), P(-40, -4), P(-65, -14)));
                dc.DrawEllipse(B(cream), Line(Color.FromRgb(0xD9, 0xC6, 0xA8), 1.4), P(0, -15), 55, 12.5);
                return;
            }
            dc.DrawGeometry(B(wool), edge, Shape(P(-67, -16), P(-65, -29), P(-52, -26), P(-44, -20), P(-24, -11), P(24, -11), P(44, -20), P(52, -26), P(65, -29), P(67, -16), P(70, -5), P(62, 1), P(50, 1), P(20, 2), P(-20, 2), P(-50, 1), P(-62, 1), P(-70, -5), P(-67, -16)));
            dc.DrawGeometry(null, Line(Color.FromArgb(0xB0, 0xE2, 0xEB, 0xFF), 2.2), Curve(P(-61, -19), P(-54, -24), P(-44, -16)));
            dc.DrawGeometry(null, Line(Color.FromArgb(0x90, 0x6F, 0x86, 0xC4), 1.5), Curve(P(-56, -4), P(0, -1), P(56, -4)));
            Brush pad = B(cream); // вышитая лапка
            dc.DrawEllipse(pad, null, P(51, -9.5), 3.9, 3.1);
            for (int i = 0; i < 4; i++) dc.DrawEllipse(pad, null, P(45.6 + i * 3.6, i == 0 || i == 3 ? -13.6 : -15.8), 1.5, 1.9);
        }

        /// <summary>Колпак сидит между ушами, помпон качается.</summary>
        void DrawHat(DrawingContext dc, Skin s)
        {
            double lag = Lim(tailX * 0.35, 7), drop = Lim(tailY * 0.3, 5); Pen edge = Line(Color.FromRgb(0x7A, 0x1C, 0x28), 1.9);
            dc.PushTransform(new TranslateTransform(-headX * 1.3 * (1 - facing), -headY * 1.2));
            // Когда морда смотрит прямо, колпак стоит ровно, а помпон перелетает через верх
            Point[] tilted = { P(-13, -20), P(-11, -40), P(3, -45), P(16 + lag * 0.6, -46), P(20 + lag, -32 + drop), P(13, -36), P(11, -30), P(12, -25), P(13, -20), P(0, -24), P(-13, -20) };
            if (facing > 0) { Point[] level = { P(-13, -20), P(-9, -35), P(-3, -47), P(0, -52), P(3, -47), P(8, -38), P(10, -32), P(12, -26), P(13, -20), P(0, -24), P(-13, -20) }; for (int i = 0; i < level.Length; i++) tilted[i] = P(Mix(tilted[i].X, level[i].X, facing), Mix(tilted[i].Y, level[i].Y, facing)); }
            dc.DrawGeometry(B(Color.FromRgb(0xE0, 0x3B, 0x46)), edge, Shape(tilted));
            dc.DrawGeometry(null, Line(Color.FromArgb(0x70, 0xFF, 0xB0, 0xA8), 2.4), Curve(P(-7, -28), P(-4, -38), P(5, -40)));
            Pen grey = Line(Color.FromRgb(0x8C, 0x8C, 0x9C), 9.6);
            Geometry brim = Curve(P(-13, -19.5), P(0, -24.5), P(13, -19.5));
            dc.DrawGeometry(null, grey, brim); dc.DrawGeometry(null, Line(Color.FromRgb(0xFC, 0xFC, 0xFF), 6.6), brim);
            dc.DrawEllipse(B(Color.FromRgb(0xFC, 0xFC, 0xFF)), Line(Color.FromRgb(0x8C, 0x8C, 0x9C), 1.5), P(Mix(20 + lag, 0, facing), Mix(-30 + drop, -50, facing)), 4.8, 4.8);
            dc.Pop();
        }

        static readonly Brush Ground = Soft(Color.FromArgb(0x58, 0, 0, 0));
        static Brush Soft(Color c) { var g = new RadialGradientBrush(c, Color.FromArgb(0, c.R, c.G, c.B)); g.Freeze(); return g; }
        static Geometry Frozen(Geometry g) { if (g.CanFreeze) g.Freeze(); return g; }

    }

    public sealed class CotView : FrameworkElement
    {
        public const double W = 156, H = 70, Down = 60; public double Zoom = 1;
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(Zoom, Zoom)); dc.PushTransform(new TranslateTransform(W / 2, Down));
            CatView.DrawCot(dc, false); CatView.DrawCot(dc, true);
            dc.Pop(); dc.Pop();
        }
    }

    public sealed class CrateView : FrameworkElement
    {
        public const double W = 132, H = 54; public double Zoom = 1;
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(Zoom, Zoom)); dc.PushTransform(new TranslateTransform(W / 2, 47));
            CatView.DrawCrate(dc, false); CatView.DrawCrate(dc, true);
            dc.Pop(); dc.Pop();
        }
    }

    public sealed class MothView : FrameworkElement
    {
        public const double Side = 36; public double Zoom = 1, T; public int Kind; public bool Rest; public double Tilt;
        static readonly Color[] Main = { Color.FromRgb(0x8E, 0x7B, 0xF0), Color.FromRgb(0xFF, 0x9F, 0x43), Color.FromRgb(0x4F, 0xC3, 0xE8) }, Spot = { Color.FromRgb(0xD9, 0xCF, 0xFF), Color.FromRgb(0xFF, 0xE2, 0xA8), Color.FromRgb(0xD2, 0xF3, 0xFF) };
        protected override void OnRender(DrawingContext dc)
        {
            double flap = Rest ? 0.62 + 0.3 * Math.Sin(T * 3) : 0.25 + 0.75 * Math.Abs(Math.Sin(T * 21));
            var ink = new Pen(new SolidColorBrush(Color.FromRgb(0x3A, 0x2C, 0x55)), 1.5); var main = new SolidColorBrush(Main[Kind % 3]); var spot = new SolidColorBrush(Spot[Kind % 3]);
            dc.PushTransform(new ScaleTransform(Zoom, Zoom)); dc.PushTransform(new TranslateTransform(18, 18)); dc.PushTransform(new RotateTransform(Tilt));
            for (int k = -1; k <= 1; k += 2)
            {
                dc.PushTransform(new ScaleTransform(k * flap, 1));
                dc.DrawEllipse(main, ink, new Point(6.5, 4.5), 5, 4.6); dc.PushTransform(new RotateTransform(-28, 7, -4)); dc.DrawEllipse(main, ink, new Point(8, -4), 7.4, 5.6); dc.DrawEllipse(spot, null, new Point(9.5, -4), 3, 2.3); dc.Pop();
                dc.DrawEllipse(spot, null, new Point(7, 5), 1.9, 1.7);
                dc.Pop();
                dc.DrawLine(new Pen(ink.Brush, 1), new Point(0, -6), new Point(k * 3.5, -11));
            }
            dc.DrawRoundedRectangle(ink.Brush, null, new Rect(-1.4, -6.5, 2.8, 14), 1.4, 1.4);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
    }

    /// <summary>Клубок: его можно взять мышкой и бросить.</summary>
    public sealed class BallView : FrameworkElement
    {
        public const double Side = 36;
        public double Zoom = 1, Turn;
        static readonly Brush body = Freeze(new RadialGradientBrush(Color.FromRgb(0xFF, 0x9A, 0x8E), Color.FromRgb(0xE4, 0x4F, 0x5A)) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.45, 0.4) });
        static readonly Pen edge = Thread(Color.FromRgb(0x7E, 0x24, 0x35), 1.9), thread = Thread(Color.FromArgb(0xB0, 0x9E, 0x2C, 0x40), 1.2), light = Thread(Color.FromArgb(0xA0, 0xFF, 0xD0, 0xC8), 1.1);
        static Brush Freeze(Brush b) { b.Freeze(); return b; }
        static Pen Thread(Color c, double w) { var p = new Pen(new SolidColorBrush(c), w); p.Freeze(); return p; }
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(Zoom, Zoom));
            var mid = new Point(18, 18); var round = new EllipseGeometry(mid, Ball.R, Ball.R);
            dc.DrawGeometry(body, edge, round);
            dc.PushClip(round); dc.PushTransform(new RotateTransform(Turn * 180 / Math.PI, 18, 18));
            for (int i = -1; i <= 1; i++) dc.DrawEllipse(null, i == 0 ? light : thread, new Point(18 + i * 7, 10), 12, 15);
            for (int i = 0; i < 2; i++) dc.DrawEllipse(null, i == 0 ? thread : light, new Point(9, 24 + i * 5), 16, 9);
            dc.Pop(); dc.Pop();
            dc.DrawEllipse(null, edge, mid, Ball.R, Ball.R);
            dc.Pop();
        }
    }

    public sealed class BowlView : FrameworkElement
    {
        public double Food = 1, Zoom = 1;
        protected override void OnRender(DrawingContext dc)
        {
            dc.PushTransform(new ScaleTransform(Zoom, Zoom));
            var line = new Pen(new SolidColorBrush(Color.FromRgb(0x27, 0x3F, 0x6B)), 2.2) { LineJoin = PenLineJoin.Round };
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0x35, 0x5C, 0x9E)), line, new Point(30, 16), 22, 5);
            if (Food > 0.02) dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(0xA8, 0x62, 0x36)), null, new Point(30, 16 - Food * 4), 18 * (0.5 + Food / 2), 3 + Food * 5);
            var g = new StreamGeometry();
            using (StreamGeometryContext x = g.Open())
            {
                x.BeginFigure(new Point(8, 16), true, true);
                x.QuadraticBezierTo(new Point(30, 25), new Point(52, 16), true, true);
                x.LineTo(new Point(56, 31), true, true); x.LineTo(new Point(4, 31), true, true);
            }
            dc.DrawGeometry(new SolidColorBrush(Color.FromRgb(0x5B, 0x8D, 0xE0)), line, g);
            dc.Pop();
        }
    }
}
