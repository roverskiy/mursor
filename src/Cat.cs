using System;
using System.Collections.Generic;

namespace Kotik
{
    /// <summary>Поверхность, по которой можно ходить: верхний край окна или низ экрана. Всё в единицах WPF.</summary>
    public sealed class Plat
    {
        public IntPtr Id;            // окно; ноль — «пол», низ рабочей области
        public double L, R, Y;       // видимый кусок верхнего края
        public double WL, WR, WB;    // само окно целиком: по бокам кот карабкается
        public bool Floor { get { return Id == IntPtr.Zero; } }
        public bool Low;             // самый низ экрана, ниже панели задач
    }

    /// <summary>Что кот знает о мире. Заполняет WinWorld, а в тестах — выдуманные данные.</summary>
    public class WorldState
    {
        public List<Plat> Plats = new List<Plat>();
        public List<Plat> Lows = new List<Plat>(); // куда можно спуститься с пола; остальные занятия про них не знают
        public List<Spot> Icons = new List<Spot>(); // значки на панели задач
        public double CursorX, CursorY;
        public double CursorStill = 99;   // сколько секунд курсор не двигается
        public bool ButtonDown;
        public bool Music;                // в колонках давно что-то звучит
        public bool Typing;               // пользователь печатает; какие клавиши — неизвестно
        public double Away;               // сколько секунд хозяин не трогает мышь и клавиатуру
        public bool Dinner;               // в этот час хозяин обычно кормит
        public int Hour = 12;
        public bool Video;                // рядом идёт видео, и вот где
        public double VL, VT, VR, VB;
        public virtual void Nudge(double dx, double dy) { }
    }

    public struct Spot { public double X, Y; }

    /// <summary>Лежанка в углу. Стоит на самом низу экрана, а если там мешают кнопки — на полу.</summary>
    public sealed class Cot
    {
        public const double Lift = 9; // толщина подушки
        public double X, Y = double.NaN, Zoom = 1; public bool High, Low; public IntPtr Id;
        public void Tick(WorldState w)
        {
            Plat at = null;
            if (!High) foreach (Plat p in w.Lows) if (X >= p.L && X <= p.R) { at = p; break; }
            if (at == null) foreach (Plat p in w.Plats) if (p.Floor && X >= p.L && X <= p.R) { at = p; break; }
            if (at != null) { Y = at.Y; Low = at.Low; Id = at.Id; }
        }
    }

    /// <summary>По числу нажатий решает, печатает ли хозяин: начало — несколько нажатий подряд, конец — 2,5 секунды тишины.</summary>
    public sealed class TypeSense
    {
        double heat, quiet = 99; bool on;
        public bool Feed(int presses, double dt)
        {
            quiet = presses > 0 ? 0 : quiet + dt;
            heat = Math.Min(6, Math.Max(0, heat - dt * 0.8) + presses);
            if (!on) on = heat >= 2.6;
            else if (quiet >= 2.5) { on = false; heat = 0; } // без сброса кот тут же доставал клавиатуру ещё раз
            return on;
        }
    }

    /// <summary>Здоровается, когда закрыли полноэкранное окно, из-за которого его не было видно: одно или два мяу.</summary>
    public sealed class Hello
    {
        readonly Random rnd; double away, wait; int left;
        public Hello(int seed) { rnd = new Random(seed); }
        /// <summary>true — пора мяукнуть. full — открыто окно на весь экран, off — хозяин сам спрятал кота.</summary>
        public bool Step(double dt, bool full, bool off)
        {
            if (off) { away = 0; left = 0; return false; }
            if (full) { away += dt; left = 0; return false; }
            if (away > 0) { if (away >= 2) { left = 1 + rnd.Next(2); wait = 0.7; } away = 0; } // мелькнувшее окно не считается
            if (left == 0 || (wait -= dt) > 0) return false;
            left--; wait = 1.3 + rnd.NextDouble() * 0.4; return true;
        }
    }

    public enum Act { Sit, Look, Walk, Run, Crouch, Jump, Fall, Land, Climb, Mount, Sleep, Groom, Stretch, Beg, Eat, Stalk, Bat, Type, Stow, Watch, Scratch, Yawn, Loaf, Hang, Roll, Knead, Itch, Spin, Dance, Box, Pet, Hiss, Held }
    public enum Goal { None, Wander, Cursor, Food, Owner, Video, Claw, Ball, Crate, Moth, Nap, Inside, Low, Cot, Icon }

    public sealed class Bowl { public double X, Y, Food = 1; }

    /// <summary>Клубок: падает, отскакивает от окон и пола, катится. Y — нижняя точка.</summary>
    public sealed class Ball
    {
        public const double R = 13;
        public double X, Y, VX, VY, Turn, Zoom = 1; public bool Held, Resting; public IntPtr On;
        public Action<double> Bounced = delegate { };
        double groundWL;
        public bool Moving { get { return Held || !Resting || Math.Abs(VX) > 1; } }

        public void Tick(double dt, WorldState w)
        {
            if (Held) { Resting = false; return; }
            if (Resting)
            {
                Plat on = null;
                foreach (Plat p in w.Plats)
                {
                    double x = p.Floor ? X : X + p.WL - groundWL;
                    if (p.Id != On || x < p.L || x > p.R || p.Floor && Math.Abs(p.Y - Y) > 200) continue;
                    on = p; X = x; groundWL = p.WL; Y = p.Y; break;
                }
                if (on == null) Resting = false;
                else VX = Math.Sign(VX) * Math.Max(0, Math.Abs(VX) - 210 * dt);
            }
            double y0 = Y;
            if (!Resting) { VY += 1900 * dt; Y += VY * dt; }
            X += VX * dt; Turn += VX * dt / (R * Zoom);
            double l = double.MaxValue, r = double.MinValue, low = double.MinValue, pad = R * Zoom;
            foreach (Plat p in w.Plats) if (p.Floor) { l = Math.Min(l, p.L); r = Math.Max(r, p.R); low = Math.Max(low, p.Y); }
            if (r < l) return;
            if (X < l + pad) { X = l + pad; VX = Math.Abs(VX) * 0.6; }
            if (X > r - pad) { X = r - pad; VX = -Math.Abs(VX) * 0.6; }
            if (Resting || VY <= 0) return;
            Plat hit = null;
            foreach (Plat p in w.Plats) if (X >= p.L && X <= p.R && y0 <= p.Y + 3 && Y >= p.Y && (hit == null || p.Y < hit.Y)) hit = p;
            if (hit == null && Y > low + 60) foreach (Plat p in w.Plats) if (p.Floor && X >= p.L && X <= p.R) hit = p;
            if (hit == null) { if (Y > low + 400) { Y = low - 100; VY = 0; X = Math.Max(l + pad, Math.Min(r - pad, X)); foreach (Plat p in w.Plats) if (p.Floor && p.Y == low) X = (p.L + p.R) / 2; } return; }
            Y = hit.Y;
            if (VY > 150) { Bounced(VY); VY *= -0.55; VX *= 0.85; }
            else { VY = 0; Resting = true; On = hit.Id; groundWL = hit.WL; }
        }
    }

    /// <summary>Картонная коробка. Стоит на полу, X — середина, Y — низ.</summary>
    public sealed class Crate
    {
        public double X, Y, VY, Zoom = 1; public bool Held;
        public bool Moving { get { return Held || VY != 0; } }
        public void Tick(double dt, WorldState w)
        {
            if (Held) { VY = 0; return; }
            Plat f = null; double far = 1e9;
            foreach (Plat p in w.Plats)
            {
                if (!p.Floor) continue;
                double d = Math.Abs(X - Math.Max(p.L, Math.Min(p.R, X))) + (p.Y < Y - 5 ? 500 : 0);
                if (d < far) { far = d; f = p; }
            }
            if (f == null) return;
            X = Math.Max(f.L + 64 * Zoom, Math.Min(f.R - 64 * Zoom, X));
            if (Y >= f.Y) { Y = f.Y; VY = 0; return; }
            VY += 1900 * dt; Y += VY * dt;
            if (Y >= f.Y) { Y = f.Y; VY = 0; }
        }
    }

    /// <summary>Бабочка: порхает вокруг кота, уворачивается от прыжков, садится на нос, если он спокоен, и улетает.</summary>
    public sealed class Moth
    {
        public double X, Y, VX, VY, T; public bool OnCat, Gone; public int Color;
        const double Life = 38;
        readonly Random rnd; readonly double seed; double perch;
        public Moth(int s) { rnd = new Random(s); seed = rnd.NextDouble() * 6; Color = rnd.Next(3); }

        public void Tick(double dt, WorldState w, Cat c)
        {
            T += dt; double z = c.Zoom, tx, ty;
            bool calm = (c.Act == Act.Sit || c.Act == Act.Look || c.Act == Act.Loaf) && c.Goal == Goal.None;
            if (T > Life) { OnCat = false; perch = 0; tx = X + (seed > 3 ? 260 : -260); ty = Y - 420; if (T > Life + 6) Gone = true; }
            else if (perch > 0)
            {
                tx = c.X + c.Face * 15 * z; ty = c.Y - (c.Act == Act.Loaf ? 31 : 58) * z;
                if (!calm) { perch = 0; OnCat = false; VY = -260; }
                else if (OnCat || Math.Abs(tx - X) + Math.Abs(ty - Y) < 9)
                {
                    OnCat = true; X = tx; Y = ty; VX = VY = 0;
                    if ((perch -= dt) > 0) return;
                    OnCat = false; VY = -300; VX = c.Face * 160; c.Sneeze();
                }
            }
            else
            {
                tx = c.X + (150 * Math.Sin(T * 0.7 + seed) + 55 * Math.Sin(T * 1.9)) * z; ty = c.Y - (125 + 50 * Math.Sin(T * 1.1 + seed)) * z;
                if (calm && T > 9 && rnd.NextDouble() < dt * 0.25) perch = 4 + rnd.NextDouble() * 3;
                double dx = X - c.X, dy = Y - (c.Y - 50 * z);
                if (c.Airborne && dx * dx + dy * dy < 85 * 85 * z * z) { VY -= 2600 * dt; VX += Math.Sign(dx) * 1500 * dt; } // увернулась
            }
            VX += ((tx - X) * 7 - VX * 3.4) * dt; VY += ((ty - Y) * 7 - VY * 3.4 + Math.Sin(T * 15) * 420) * dt;
            X += VX * dt; Y += VY * dt;
        }
    }

    /// <summary>Тело и характер кота: движение, потребности и выбор занятия. Про окна и рисование не знает.</summary>
    public sealed class Cat
    {
        const double G = 1900, JumpUp = 250, Reach = 420, Edge = 26;

        public double X, Y, VX, VY;
        public int Face = 1;
        public Act Act = Act.Fall;
        public double ActT, ActLen = 1;
        public Goal Goal;
        public Bowl Bowl;
        public Ball Ball;
        public Crate Crate;
        public Moth Moth;
        public Cot Cot;
        /// <summary>Лежит в лежанке.</summary>
        public bool InCot { get { return inCot; } }
        /// <summary>Значок, к которому кот идёт играть.</summary>
        public double IconX { get { return iconX; } }
        /// <summary>Стукнул лапой по значку: где, в какую сторону, сильно ли.</summary>
        public Action<double, int, bool> Tapped = delegate { };
        public const double TailCaught = 4.5, TailTime = 7.1; // ловля хвоста: заметил, погнался по кругу, поймал и покусывает
        const int Patience = 3; // с какого тычка в хвост подряд начинает шипеть
        int pokes; double pokeT; bool thrown = true;
        bool inCot, toCot, cotNap; double cotWait = 20, cotT, iconX, iconWait = 60, newsWait, faceWait; int rounds, need;
        /// <summary>Любимое место на полу: туда хозяин последний раз бережно посадил кота. Меньше нуля — ещё нет.</summary>
        public double FavX = -1;
        /// <summary>Дремлет в коробке.</summary>
        public bool Napping { get { return Act == Act.Box && nap; } }
        /// <summary>Сердится, что тронули хвост; дрыгает лапами, когда чешут пузо. Секунды.</summary>
        public double Cross, Kick;
        bool inBox, toBox, nap, dropped, gentle; double crateWait, mothWait, spinWait = 600, nextLen; Act? next;
        /// <summary>Сколько ещё секунд кот напуган: окно исчезло из-под лап.</summary>
        public double Scare;

        // Потребности от 0 до 1. Hunger растёт, остальные убывают.
        public double Hunger = 0.35, Energy = 0.8, Fun = 0.5, Love = 0.5;
        public bool NudgeCursor = true;
        public double Zoom = 1;
        /// <summary>Окно, на котором кот стоит или по которому лезет.</summary>
        public IntPtr Ground { get { return ground; } }
        /// <summary>Повод что-то сказать: hungry, caught, purr, thanks, wake, bored, typing, full.</summary>
        public Action<string> Say = delegate { };

        /// <summary>Повод для звука: meow, land.</summary>
        public Action<string> Noise = delegate { };
        /// <summary>Сколько пройдено лапами. По нему анимация ставит шаги, чтобы лапы не скользили.</summary>
        public double Stride;
        public bool Purring { get { return purrT > 0; } } // только от ласки: когда точит когти и мнёт лапками, молчит

        /// <summary>Точит когти стоя: о край экрана или о бок окна. Иначе — о верхний край окна под собой.</summary>
        public bool ClawWall;

        public const double Wash = 3; // один круг умывания: дважды провёл лапой по морде и вылизал её

        readonly Random rnd;
        IntPtr clawId; int clawSide = 1; double clawX; // о какое окно (ноль — край экрана), с какой стороны от кота, где край
        double pace, purrT;
        int kicks; bool kicked, gone; // удары по клубку; хозяин надолго отходил
        string lastTrick = "";
        Act seat; double seatLen; // чем займётся, когда отойдёт от края экрана
        bool sleepy; // после зевка уснёт
        bool ownSeat; // хозяин сам посадил кота, отсюда и смотрит
        IntPtr ground; double groundWL; bool hasGround;
        IntPtr dest; double destX; bool run;
        IntPtr leapTo; bool leaping, toWall; int wallSide; double wallY;
        bool below, leapLow, riseNow; double lowWait = 45, lowT; // внизу под панелью; прыгает туда; пора наверх
        bool pounce; int pounces;
        double begWait, sayWait, playWait, clawWait = 60, ballWait, goalT, stroke, napLeft;

        public Cat(int seed) { rnd = new Random(seed); }

        double R(double a, double b) { return a + (b - a) * rnd.NextDouble(); }
        static double Clamp(double v, double a, double b) { return a > b ? (a + b) / 2 : v < a ? a : v > b ? b : v; }

        public bool Airborne { get { return Act == Act.Jump || Act == Act.Fall; } }
        public bool Grounded { get { return hasGround; } }
        /// <summary>Спустился ниже панели задач.</summary>
        public bool Lowered { get { return below || leaping && leapLow; } }
        public bool OnFloor { get { return hasGround && ground == IntPtr.Zero; } }

        void Set(Act a, double len) { Act = a; ActT = 0; ActLen = len; }
        void Chat(string what, double pause)
        {
            if (sayWait > 0) return;
            sayWait = pause;
            Say(what);
        }

        // ---------- Потребности ----------

        /// <summary>Пока программа была выключена, время шло медленнее, и кот не мог проголодаться до конца.</summary>
        public void Away(double hours)
        {
            hours = Math.Max(0, Math.Min(hours, 72));
            Hunger = Math.Max(Hunger, Math.Min(0.8, Hunger + hours * 0.1));
            Energy = Math.Min(1, Energy + hours * 0.3);
            Fun = Math.Max(0.2, Fun - hours * 0.1);
            Love = Math.Max(0.25, Love - hours * 0.03);
        }

        void Needs(double dt)
        {
            bool asleep = Act == Act.Sleep || Napping;
            Hunger = Clamp(Hunger + dt / 8400 * (asleep ? 0.5 : 1), 0, 1);
            Energy = Clamp(Energy + (asleep ? dt / 600 : -dt / (Act == Act.Run || Act == Act.Climb ? 1200 : 4500)), 0, 1);
            Fun = Clamp(Fun - dt / 1800, 0, 1);
            Love = Clamp(Love - dt / 7200, 0, 1);
            lowWait -= dt; lowT -= dt; cotWait -= dt; cotT -= dt; iconWait -= dt; newsWait -= dt; pokeT -= dt; faceWait -= dt; clawWait -= dt; ballWait -= dt; crateWait -= dt; mothWait -= dt; spinWait -= dt; Cross -= dt; Kick -= dt; Scare -= dt; begWait -= dt; sayWait -= dt; playWait -= dt;
            stroke = Math.Max(0, stroke - 60 * dt); purrT -= dt;
        }

        // ---------- Что делает с ним хозяин ----------

        public void Grab() { Leave(); Stop(); inBox = toBox = nap = false; next = null; Set(Act.Held, 1e9); }

        public void Release(double vx, double vy)
        {
            if (Act != Act.Held) return;
            VX = Clamp(vx, -1100, 1100); VY = Clamp(vy, -1100, 900);
            leaping = leapLow = riseNow = thrown = false; ownSeat = true; dropped = true; gentle = Math.Abs(vx) + Math.Abs(vy) < 250;
            Set(Act.Fall, 1e9);
        }

        /// <summary>Курсор провёл по шерсти.</summary>
        public void Stroke(double distance) { Stroke(distance, "back"); }

        /// <summary>zone: head — любит больше всего, tail — терпеть не может, back — всё остальное.</summary>
        public void Stroke(double distance, string zone)
        {
            if (Act == Act.Held || !hasGround || Act == Act.Eat || Act == Act.Climb || Act == Act.Mount) return;
            if (Act == Act.Hiss) return; // шипит — не до ласки
            stroke += distance;
            if (stroke < 160) return;
            stroke = 60;
            if (zone == "tail" && (Act == Act.Sit || Act == Act.Look || Act == Act.Pet || Act == Act.Loaf || Act == Act.Walk || Act == Act.Watch || Act == Act.Groom || Act == Act.Yawn || Act == Act.Sleep || Act == Act.Knead || Act == Act.Itch || Act == Act.Stretch))
            {
                if (Cross > 1.4) return; // одно движение мышкой — один тычок
                pokes = pokeT > 0 ? pokes + 1 : 1; pokeT = 14; sleepy = false;
                Cross = pokes < Patience ? 1.8 : 2.8; purrT = 0; stroke = 0; Love = Clamp(Love - 0.01, 0, 1);
                Stop();
                if (pokes < Patience) { Set(Act.Look, 1.8); Chat("tail", 20); return; } // пока терпит: прижал уши и бьёт хвостом
                Face = -Face; Set(Act.Hiss, 1.5); Noise("hiss"); Chat("tail", 20); // резко оборачивается к обидчику
                return;
            }
            Love = Clamp(Love + (zone == "head" ? 0.06 : 0.04), 0, 1);
            if (Act == Act.Roll) Kick = 1.3;
            purrT = 2.4;
            if (Act == Act.Type || Act == Act.Stow || Act == Act.Box) return; // печатает и мурчит
            if (Act == Act.Sleep) { Chat("purr", 20); return; }
            if (Act == Act.Roll || Act == Act.Knead) { ActLen = Math.Max(ActLen, ActT + 2); Chat("purr", 14); return; } // чешут пузо
            if (Act == Act.Pet) { ActLen = ActT + 1.8; }
            else { Stop(); Set(Act.Pet, 2.2); }
            Chat("purr", 14);
        }

        public void Feed(Bowl b) { Bowl = b; if (hasGround && Act != Act.Climb && Act != Act.Mount) StartFood(); }

        void StartFood() { Goal = Goal.Food; goalT = 0; dest = IntPtr.Zero; destX = Bowl.X; run = true; if (Act == Act.Sleep) Set(Act.Stretch, 1.2); }

        /// <summary>Команда из разговора. Выполняется, когда кот стоит на лапах.</summary>
        public void Command(string what, WorldState w)
        {
            if (!hasGround || Act == Act.Climb || Act == Act.Mount || Act == Act.Held) return;
            switch (what)
            {
                case "come": Stop(); GoOwner(w); break;
                case "box": if (Crate != null) { Stop(); StartCrate(w, false); } break;
                case "moth": if (Moth != null) StartMoth(w); break;
                case "ball": if (Ball != null) StartBall(w); break;
                case "play": Stop(); GoPlay(w); break;
                case "sleep": Stop(); if (!ToCot(w, true)) Doze(240); break;
                case "cot": Stop(); if (!ToCot(w, false)) Set(Act.Look, 2); break;
                case "icon": Stop(); if (!StartIcon(w)) Set(Act.Look, 2); break;
                case "eat": Stop(); if (Bowl != null) StartFood(); else Set(Act.Beg, 5); break;
                case "jump": Stop(); if (!GoOther(w)) { Set(Act.Crouch, 0.42); hopSoon = true; } break;
                case "walk": Stop(); GoWander(w); break;
                case "sit": Stop(); Set(Act.Sit, 25); break;
                case "groom": Stop(); Set(Act.Groom, Wash * 2); break;
                case "scratch": Stop(); GoClaws(w, Here(w)); break;
                case "yawn": case "loaf": case "roll": case "knead": case "itch": case "spin": case "dance": Stop(); Trick(what); break;
                case "low": Stop(); { Plat at = Here(w); if (at.Low) riseNow = true; else if (at.Floor && LowAt(w, at, X) != null) Go(Goal.Low, at, X, false); else Set(Act.Look, 2); } break;
                case "hang": Stop(); if (Here(w).Floor || below) { if (!GoOther(w)) Set(Act.Look, 2); } else Trick(what); break;
                case "stretch": Stop(); Set(Act.Stretch, 2.7); break;
            }
        }

        /// <summary>Сначала зевнёт, потом уснёт.</summary>
        void Doze(double nap) { Set(Act.Yawn, 2.6); sleepy = true; napLeft = nap; }

        void Trick(string what)
        {
            switch (what)
            {
                case "yawn": Set(Act.Yawn, 2.6); sleepy = false; break;
                case "loaf": Set(Act.Loaf, R(12, 40)); break;
                case "hang": Set(Act.Hang, R(12, 35)); break;
                case "roll": Set(Act.Roll, R(4, 8)); break;
                case "knead": Set(Act.Knead, R(5, 10)); break;
                case "itch": Set(Act.Itch, R(1.8, 3)); break;
                case "spin": spinWait = R(1800, 4000); Set(Act.Spin, TailTime); Fun = Clamp(Fun + 0.15, 0, 1); break;
                case "dance": Set(Act.Dance, R(6, 12)); Fun = Clamp(Fun + 0.1, 0, 1); break;
            }
        }

        bool hopSoon; // присел, сейчас подпрыгнет
        void Stop() { hopSoon = false; Goal = Goal.None; pounce = false; pounces = 0; }
        void Leave() { hasGround = below = inCot = toCot = false; }

        // ---------- Шаг времени ----------

        public void Tick(double dt, WorldState w)
        {
            ActT += dt;
            Needs(dt);
            if (Ball != null) Ball.Tick(dt, w);
            if (Crate != null) Crate.Tick(dt, w);
            if (Moth != null) { Moth.Tick(dt, w, this); if (Moth.Gone) Moth = null; }
            if (Cot != null) Cot.Tick(w);
            Meet(w);
            if (!w.Video && Act != Act.Held && !Airborne) ownSeat = false;
            if (Act == Act.Held) { X = w.CursorX; Y = w.CursorY + 74 * Zoom; return; }
            if (Airborne) { Fly(dt, w); return; }
            if (Act == Act.Climb) { ClimbUp(dt, w); return; }
            if (Act == Act.Mount) { MountTop(w); return; }

            Plat g = Here(w);
            if (g == null) { Leave(); VX = 0; VY = 0; leaping = false; Set(Act.Fall, 1e9); Scare = 1.4; Chat("fell", 240); return; }
            Y = g.Y;
            if (inBox)
            {
                if (Crate == null || !g.Floor) { inBox = nap = false; Goal = Goal.None; Set(Act.Look, 2); }
                else if (Act != Act.Box || Goal != Goal.None) { HopOut(g); return; }
                else X = Crate.X;
            }
            if (inCot)
            {
                if (Cot == null || Cot.Id != g.Id || Math.Abs(Cot.X - X) > 400) inCot = false;
                else if (Goal != Goal.None || riseNow) { OutOfCot(g); return; }
                else X = Cot.X;
            }
            if (g.Low && !Under(dt, w, g)) return;
            if (Goal != Goal.None) { Travel(dt, w, g); return; }
            Rest(dt, w, g);
            if (inBox && (Act != Act.Box || Goal != Goal.None)) HopOut(g); // сразу, чтобы не мелькнуть перед коробкой
        }

        /// <summary>Хозяин вернулся после долгого отсутствия — кот бежит встречать. Кино без единого движения мышью отсутствием не считается.</summary>
        void Meet(WorldState w)
        {
            if (w.Away > 600 && !w.Video && !w.Music) gone = true;
            if (!gone || w.Away > 2 || !hasGround || Act == Act.Climb || Act == Act.Mount || Act == Act.Held || Act == Act.Eat) return;
            gone = false; sayWait = 0; Love = Clamp(Love + 0.05, 0, 1);
            Stop(); Chat("back", 60); Noise("meow"); GoOwner(w);
        }

        /// <summary>Опора под лапами. Окно подвинули — кот едет вместе с ним.</summary>
        Plat Here(WorldState w)
        {
            if (!hasGround) return null;
            Plat best = null;
            foreach (Plat p in w.Plats)
            {
                if (p.Id != ground) continue;
                double x = p.Floor ? X : X + p.WL - groundWL;
                if (x < p.L - 14 || x > p.R + 14) continue;
                if (p.Floor && Math.Abs(p.Y - Y) > 200) continue; // другой монитор
                best = p; X = x; groundWL = p.WL;
                break;
            }
            if (best == null) foreach (Plat p in w.Lows) if (p.Id == ground && X >= p.L - 14 && X <= p.R + 14) best = p;
            return best;
        }

        void Stand(Plat p) { inCot = toCot = false; below = p.Low; leapLow = false; ground = p.Id; groundWL = p.WL; hasGround = true; Y = p.Y; VX = VY = 0; leaping = false; toWall = false; }

        void Fly(double dt, WorldState w)
        {
            if (!thrown) { thrown = true; Cry(w); }
            double y0 = Y;
            VY += G * dt;
            X += VX * dt; Y += VY * dt;
            if (Math.Abs(VX) > 20) Face = VX > 0 ? 1 : -1;

            if (Crate != null && VY > 0 && (toBox || dropped) && Math.Abs(X - Crate.X) < (toBox ? 16 : 38) * Zoom && Y > Crate.Y - 30 * Zoom && Y < Crate.Y + 40)
            {
                foreach (Plat p in w.Plats) if (p.Floor && Math.Abs(p.Y - Crate.Y) < 3 && Crate.X >= p.L && Crate.X <= p.R) { IntoBox(p); return; }
            }

            bool overCot = Cot != null && !leaping && dropped && Math.Abs(X - Cot.X) < 44 * Zoom && Y > Cot.Y - 260;
            if (Cot != null && VY > 0 && (overCot || toCot && Math.Abs(X - Cot.X) < 20 * Zoom) && Y >= Cot.Y - Cot.Lift * Zoom && Y < Cot.Y + 200 && IntoCot(w)) return;

            if (pounce && Hypot(w.CursorX - X, w.CursorY - (Y - 40)) < 48) Caught(w);

            if (toWall && leaping && ActT >= ActLen)
            {
                Plat t = Wall(w, leapTo);
                toWall = false; leaping = false;
                if (t != null)
                {
                    VX = VY = 0; ground = t.Id; groundWL = t.WL;
                    X = wallSide < 0 ? t.WL : t.WR; Y = wallY; Face = -wallSide;
                    Set(Act.Climb, 1e9);
                    return;
                }
            }
            if (VY > 0 && !toWall)
            {
                Plat hit = null;
                foreach (Plat p in w.Lows)
                {
                    if (overCot) break;
                    // Вниз под панель попадает, только если сам прыгнул туда или хозяин уронил его ниже пола
                    Plat top = Over(w, p, X); if (X < p.L - 6 || X > p.R + 6 || Y - p.Y > 200) continue;
                    if (dropped && !leaping && top != null && ActT < 0.05 && y0 > top.Y && y0 < (top.Y + p.Y) / 2) { Landed(top); return; } // чуть промахнулись мимо пола
                    if (Y < p.Y || leaping && y0 > p.Y + 3) continue;
                    if (leaping ? p.Id == leapTo : top != null && y0 > top.Y + 3) { if (!leaping) { lowT = R(25, 60); lowWait = R(200, 420); } Landed(p); return; }
                }
                foreach (Plat p in w.Plats)
                {
                    if (leapLow) break;
                    if (overCot && p.Floor) continue;
                    if (X < p.L - 6 || X > p.R + 6 || y0 > p.Y + 3 || Y < p.Y) continue;
                    if (leaping && !p.Floor && p.Id != leapTo) continue;
                    if (hit == null || p.Y < hit.Y) hit = p;
                }
                if (hit != null) { Landed(hit); Onward(w, hit); return; }
            }
            KeepOnScreen(w);
        }

        // ---------- Под панелью задач ----------

        static Plat LowAt(WorldState w, Plat floor, double x)
        {
            foreach (Plat p in w.Lows) if (x >= p.L && x <= p.R && p.Y > floor.Y && p.Y - floor.Y < 200) return p;
            return null;
        }
        static Plat Over(WorldState w, Plat low, double x)
        {
            foreach (Plat p in w.Plats) if (p.Floor && x >= p.L - 14 && x <= p.R + 14 && p.Y < low.Y && low.Y - p.Y < 200) return p;
            return null;
        }

        /// <summary>Внизу: гуляет вдоль края, а для любого дела наверху сначала запрыгивает обратно. true — можно просто отдыхать.</summary>
        bool Under(double dt, WorldState w, Plat g)
        {
            if (Goal == Goal.Cot || Goal == Goal.Icon)
            {
                goalT += dt;
                if (w.Typing) { Stop(); StartType(); }
                else if ((Act == Act.Land || Act == Act.Stretch) && ActT < ActLen) return false;
                else if (goalT > 50) { Stop(); Set(Act.Sit, 3); }
                else if (Goal == Goal.Cot) SeekCot(dt, g); else Tease(dt, w, g);
                return false;
            }
            if (Goal == Goal.Low || Goal == Goal.Inside)
            {
                bool back = Goal == Goal.Inside;
                if (w.Typing && !(back && seat == Act.Type)) { Stop(); StartType(); return false; }
                if (Act == Act.Land && ActT < ActLen) return false;
                goalT += dt; double tx = Fit(w, g, destX, Pad(Act.Sleep));
                if (Math.Abs(X - tx) > 5 && goalT < 45) { Step(dt, tx, run, g); return false; }
                Stop(); if (back) Set(seat, seatLen); else Set(rnd.Next(2) == 0 ? Act.Sit : Act.Look, R(3, 7));
                return false;
            }
            if (Goal == Goal.None && !riseNow) return true;
            Plat f = Over(w, g, X);
            if (f == null) { Stop(); riseNow = false; return true; }
            if (Act == Act.Land && ActT < ActLen || Act == Act.Stretch && ActT < ActLen) return false;
            if (Act != Act.Crouch) { Set(Act.Crouch, 0.35); return false; }
            if (ActT < ActLen) return false;
            riseNow = false; Leap(Clamp(X + Face * 18 * Zoom, f.L + Edge, f.R - Edge), f.Y, 26 * Zoom); leapTo = f.Id; toWall = false;
            return false;
        }

        void DecideLow(WorldState w, Plat g)
        {
            if (lowT < 0 || begWait < 0 && Hungry(w)) { riseNow = true; return; }
            if (iconWait < 0 && w.CursorY < g.Y - 60 && rnd.Next(2) == 0 && StartIcon(w)) return;
            double r = rnd.NextDouble(), to = Stroll(w, g, 120, 420);
            if (double.IsNaN(to)) to = X;
            if (Cot != null && Cot.Low && Math.Abs(to - Cot.X) < 150 * Zoom) to = Cot.X + 160 * Zoom; // не топтаться перед лежанкой
            if (r < 0.45) Go(Goal.Low, g, to, false);
            else if (r < 0.6) Set(Act.Loaf, R(8, 16));
            else if (r < 0.7) Set(Act.Groom, Wash * 2);
            else if (r < 0.78) Trick("itch");
            else Set(rnd.Next(2) == 0 ? Act.Sit : Act.Look, R(3, 8));
        }

        // ---------- Лежанка ----------

        double CotSide { get { return Cot.X + 96 * Zoom; } }

        /// <summary>Идёт в лежанку спать или просто полежать. false — туда не попасть.</summary>
        bool ToCot(WorldState w, bool sleep)
        {
            Plat g = Here(w);
            if (Cot == null || g == null || double.IsNaN(Cot.Y)) return false;
            if (inCot) { if (sleep) Doze(R(180, 480)); else Set(Act.Loaf, R(20, 60)); return true; }
            Plat f = null;
            if (g.Low) { if (Cot.X >= g.L && Cot.X <= g.R) f = g; }
            else foreach (Plat p in w.Plats) if (p.Floor && Cot.X >= p.L && Cot.X <= p.R && (!g.Floor || p == g || Way(w, g, p, CotSide) != 2)) { f = p; break; }
            if (f == null) return false;
            cotNap = sleep; Go(Goal.Cot, f, CotSide, Math.Abs(CotSide - X) > 600);
            return true;
        }

        void SeekCot(double dt, Plat g)
        {
            if (Cot == null) { Stop(); Set(Act.Look, 2); return; }
            if (Math.Abs(X - CotSide) > 5 && Act != Act.Crouch) { Step(dt, CotSide, run, g); return; }
            FaceTo(Cot.X);
            if (Act != Act.Crouch) { Set(Act.Crouch, 0.4); return; }
            if (ActT < ActLen) return;
            Stop(); Leap(Cot.X, Cot.Y - Cot.Lift * Zoom, (g.Low ? 32 : 20) * Zoom); leapTo = Cot.Id; leapLow = Cot.Low; toCot = true;
        }

        bool IntoCot(WorldState w)
        {
            Plat at = null;
            foreach (Plat p in Cot.Low ? w.Lows : w.Plats) if (p.Id == Cot.Id && Cot.X >= p.L && Cot.X <= p.R) at = p;
            if (at == null) return false;
            if (dropped) cotNap = Energy < 0.5;
            Stop(); Stand(at); X = Cot.X; dropped = false; inCot = true; riseNow = false; cotT = R(100, 260); Love = Clamp(Love + 0.03, 0, 1);
            next = rnd.Next(3) > 0 ? Act.Knead : Act.Loaf; nextLen = next == Act.Knead ? R(2.5, 5) : cotNap ? 4 : R(20, 60); // сначала помять подушку
            Set(Act.Land, 0.2); Noise("land"); Chat("cot", 500);
            return true;
        }

        void OutOfCot(Plat g)
        {
            next = null; if (!g.Low) riseNow = false;
            Leap(Cot.X + 104 * Zoom, g.Y, 30 * Zoom); leapTo = g.Id; leapLow = g.Low; lowT = R(10, 40);
        }

        /// <summary>Отшипелся. Тронули снова — отмахнётся лапой, а потом убежит подальше.</summary>
        void Offended(WorldState w, Plat g)
        {
            if (pokes == Patience + 1)
            {
                FaceTo(w.CursorX); Set(Act.Bat, 0.75);
                if (NudgeCursor && !w.ButtonDown && Math.Abs(w.CursorX - X) < 95 * Zoom && Math.Abs(w.CursorY - Y + 35 * Zoom) < 80 * Zoom) w.Nudge(Face * R(16, 30), R(-10, 2));
                return;
            }
            if (pokes > Patience + 1)
            {
                pokes = 0; int off = w.CursorX > X ? -1 : 1; double to = Fit(w, g, X + off * R(300, 520), Pad(Act.Sleep));
                if (Math.Abs(to - X) < 120) to = Fit(w, g, X - off * R(300, 520), Pad(Act.Sleep));
                Go(g.Low ? Goal.Low : Goal.Wander, g, to, true); return;
            }
            Set(Act.Look, 1.6);
        }

        void DecideCot(WorldState w, Plat g)
        {
            if (cotNap) { cotNap = false; Doze(R(180, 480)); return; }
            if (cotT < 0 || begWait < 0 && Hungry(w))
            {
                cotWait = R(150, 360);
                if (!g.Low) Go(Goal.Wander, g, Cot.X + R(150, 500), false); else if (rnd.Next(3) == 0) Go(Goal.Low, g, Cot.X + R(160, 500), false); else riseNow = true;
                return;
            }
            double r = rnd.NextDouble(); bool night = w.Hour >= 23 || w.Hour < 7;
            if (r < (Energy < 0.6 || night ? 0.4 : 0.12)) Doze(R(120, 300));
            else if (r < 0.62) Set(Act.Loaf, R(20, 60));
            else if (r < 0.74) Set(Act.Groom, Wash * rnd.Next(2, 4));
            else if (r < 0.8) Trick("yawn");
            else if (r < 0.86) Trick("knead");
            else Set(rnd.Next(2) == 0 ? Act.Sit : Act.Look, R(4, 10));
        }

        // ---------- Значки на панели задач ----------

        bool StartIcon(WorldState w)
        {
            Plat g = Here(w); if (g == null) return false;
            var can = new List<double>();
            foreach (Spot s in w.Icons) if (LowOf(w, s.X) != null && (!g.Low || Math.Abs(s.X - X) > 110 * Zoom && s.X > g.L && s.X < g.R)) can.Add(s.X);
            if (can.Count > 1) can.RemoveAll(delegate(double v) { return Math.Abs(v - iconX) < 5; }); // не к тому же самому
            if (can.Count == 0) return false;
            ToIcon(g, can[rnd.Next(can.Count)]);
            return true;
        }
        static Plat LowOf(WorldState w, double x) { foreach (Plat p in w.Lows) if (x > p.L + 60 && x < p.R - 60) return p; return null; }
        void ToIcon(Plat g, double x)
        {
            iconX = x; rounds = 0; need = rnd.Next(2, 4); iconWait = R(150, 330);
            Go(Goal.Icon, g, x, Math.Abs(x - X) > 500);
        }

        /// <summary>На панели появился новый значок: если кот без дела, идёт посмотреть.</summary>
        public void News(double x, WorldState w)
        {
            if (newsWait > 0 || inCot || inBox || Goal != Goal.None || w.Typing || w.Video || !(Act == Act.Sit || Act == Act.Look || Act == Act.Loaf)) return;
            Plat g = Here(w); if (g == null || !g.Floor && !g.Low || LowOf(w, x) == null) return;
            newsWait = 180; ToIcon(g, x);
        }

        /// <summary>Подходит к значку, принюхивается и трогает его лапой.</summary>
        void Tease(double dt, WorldState w, Plat g)
        {
            bool there = false; foreach (Spot s in w.Icons) if (Math.Abs(s.X - iconX) < 6) there = true;
            if (!there) { Stop(); Set(Act.Look, 2); return; } // значок убрали или сдвинули
            if (Act == Act.Bat)
            {
                int beat = (int)((ActT + 0.56) / 0.64), was = (int)((ActT - dt + 0.56) / 0.64);
                bool big = rounds == need - 1 && beat == 3;
                if (beat != was && beat <= 3) { Fun = Clamp(Fun + 0.03, 0, 1); Tapped(iconX, Face, big); if (big && rnd.Next(2) == 0) { rounds++; Scare = 1.1; Set(Act.Look, 1.6); return; } }
                if (ActT >= ActLen) { rounds++; Set(Act.Look, R(0.7, 1.4)); }
                return;
            }
            int side = X < iconX ? 1 : -1; double at = iconX - side * 33 * Zoom;
            if (Math.Abs(X - at) > 4) { Step(dt, at, run && Math.Abs(X - at) > 150, g); return; }
            Face = side;
            if (Act != Act.Look) { Set(Act.Look, R(0.6, 1.1)); return; }
            if (ActT < ActLen) return;
            if (rounds < need) { Set(Act.Bat, 1.9); return; }
            Stop(); Set(Act.Sit, R(3, 6)); Chat("icon", 300);
        }

        /// <summary>Хозяин бросил кота: далеко или с высоты — кричит долго, поближе — коротко, а если просто поставил — молчит.</summary>
        void Cry(WorldState w)
        {
            double x = X, y = Y, vx = VX, vy = VY, top = Y, l = 1e9, r = -1e9; const double h = 1 / 60.0;
            foreach (Plat p in w.Plats) if (p.Floor) { l = Math.Min(l, p.L); r = Math.Max(r, p.R); }
            for (int i = 0; i < 180; i++)
            {
                double was = y; bool hit = false; vy += G * h; y += vy * h; x = Clamp(x + vx * h, l, r); top = Math.Min(top, y);
                foreach (Plat p in w.Plats) if (vy > 0 && x >= p.L && x <= p.R && was <= p.Y + 3 && y >= p.Y) hit = true;
                if (hit) break;
            }
            double drop = y - top, far = Math.Abs(x - X);
            if (drop > 430 || far > 480) { Scare = 1; Noise("fly"); } else if (drop > 90 || far > 110) Noise("fly");
        }

        void Landed(Plat p)
        {
            bool hard = VY > 900;
            Stand(p);
            if (dropped && gentle && p.Floor) FavX = X;
            dropped = toBox = false;
            Set(Act.Land, hard ? 0.45 : 0.2);
            Noise("land");
        }

        // ---------- Коробка ----------

        void IntoBox(Plat floor)
        {
            Goal was = Goal; Stand(floor); X = Crate.X; toBox = dropped = false; inBox = true; next = null;
            if (was != Goal.None) Stop();
            crateWait = R(120, 300); Fun = Clamp(Fun + 0.15, 0, 1);
            Set(Act.Box, nap ? 1e9 : R(18, 45)); Noise("land"); Chat("box", 200);
        }

        /// <summary>Любое другое занятие начинается с прыжка наружу; что собирался делать, кот помнит.</summary>
        void HopOut(Plat g)
        {
            next = Goal != Goal.None || Act == Act.Walk || Act == Act.Run || Act == Act.Box ? (Act?)null : Act; nextLen = ActLen;
            inBox = nap = false;
            int side = Face; if (X + side * 104 * Zoom > g.R - Edge || X + side * 104 * Zoom < g.L + Edge) side = -side;
            Leap(X + side * 104 * Zoom, g.Y, 52 * Zoom); leapTo = g.Id;
        }

        void StartCrate(WorldState w, bool sleep)
        {
            if (Crate == null || Crate.Held || inBox) return;
            foreach (Plat p in w.Plats)
            {
                if (!p.Floor || Crate.X < p.L || Crate.X > p.R || Crate.Y > p.Y + 5) continue; // коробка может ещё падать
                double at = 88 * Zoom, x = Crate.X + (X < Crate.X ? -at : at);
                if (x < p.L + Edge || x > p.R - Edge) x = 2 * Crate.X - x;
                nap = sleep; if (sleep) napLeft = R(90, 300);
                Go(Goal.Crate, p, x, !sleep && Math.Abs(x - X) > 300);
                return;
            }
        }

        // ---------- Бабочка ----------

        public void Sneeze() { Chat("moth", 0); Noise("chirp"); Scare = 0.5; }

        /// <summary>Бабочка прилетела. Бодрый и ничем не занятый кот её замечает.</summary>
        public void Spot(WorldState w) { if (hasGround && Goal == Goal.None && (Act == Act.Sit || Act == Act.Look || Act == Act.Loaf || Act == Act.Hang || Act == Act.Groom)) StartMoth(w); }

        void StartMoth(WorldState w)
        {
            Plat g = Here(w); if (g == null || Moth == null) return;
            Stop(); Go(Goal.Moth, g, Moth.X, false); FaceTo(Moth.X); Set(Act.Look, 1.2);
        }

        bool Flutter(Plat g)
        {
            if (Moth == null) { Stop(); Set(Act.Look, 2); return true; }
            if (Act == Act.Look && ActT < ActLen || Act == Act.Stalk && ActT < ActLen) { FaceTo(Moth.X); return true; }
            if (goalT > 18 || pounces >= 4) { Stop(); mothWait = 60; Set(Act.Sit, 18); return true; } // сдался и просто смотрит
            double dx = Moth.X - X, up = g.Y - Moth.Y;
            if (Act == Act.Stalk)
            {
                pounces++; Fun = Clamp(Fun + 0.08, 0, 1);
                Hop(Clamp(Moth.X + Moth.VX * 0.2, g.L + Edge, g.R - Edge), g, Clamp(up - 55 * Zoom, 30, 190));
                return true;
            }
            if (Math.Abs(dx) < 95 * Zoom) { FaceTo(Moth.X); Set(Act.Stalk, R(0.35, 0.8)); return true; }
            dest = g.Id; destX = Moth.X; run = true;
            if (Math.Abs(X - Clamp(destX, g.L + Edge, g.R - Edge)) < 8) { pounces++; Set(Act.Look, 0.8); return true; }
            return false;
        }

        /// <summary>Улетел за край экранов — возвращается на ближайший пол.</summary>
        void KeepOnScreen(WorldState w)
        {
            double l = double.MaxValue, r = double.MinValue, bottom = double.MinValue; Plat near = null;
            foreach (Plat p in w.Plats)
            {
                if (!p.Floor) continue;
                l = Math.Min(l, p.L); r = Math.Max(r, p.R); bottom = Math.Max(bottom, p.Y);
                if (near == null || Off(p) < Off(near)) near = p;
            }
            foreach (Plat p in w.Lows) bottom = Math.Max(bottom, p.Y);
            if (near == null) return;
            if (X < l + 10) { X = l + 10; VX = Math.Abs(VX) * 0.3; }
            if (X > r - 10) { X = r - 10; VX = -Math.Abs(VX) * 0.3; }
            if (Y > bottom + 60) { X = Clamp(X, near.L + Edge, near.R - Edge); Y = near.Y; Landed(near); }
        }
        double Off(Plat p) { return Math.Abs(X - Clamp(X, p.L, p.R)); }
        static double Hypot(double a, double b) { return Math.Sqrt(a * a + b * b); }

        /// <summary>Сколько места нужно коту в каждую сторону, чтобы его было видно целиком. Лёжа на спине он длиннее.</summary>
        double Pad(Act a) { return (a == Act.Roll || a == Act.Sleep || a == Act.Yawn ? 80 : 64) * Zoom; }

        /// <summary>Ближайшее к x место на опоре, где кот не вылезает за край экрана. Граница с соседним монитором краем не считается.</summary>
        static double Fit(WorldState w, Plat p, double x, double pad)
        {
            double l = p.L + Edge, r = p.R - Edge, mid = (p.L + p.R) / 2; Plat f = p.Floor || p.Low ? p : null;
            if (f == null) foreach (Plat q in w.Plats) if (q.Floor && mid >= q.L && mid <= q.R && q.Y >= p.Y && (f == null || q.Y < f.Y)) f = q;
            if (f != null)
            {
                if (!Beyond(w, f, f.L - 6)) l = Math.Max(l, f.L + pad);
                if (!Beyond(w, f, f.R + 6)) r = Math.Min(r, f.R - pad);
            }
            return Clamp(x, l, r);
        }

        /// <summary>Собрался отдыхать у самого края — сначала отойдёт туда, где его видно целиком.</summary>
        bool StepInside(WorldState w, Plat g)
        {
            if (inBox || inCot || Act == Act.Scratch || Act == Act.Eat || Act == Act.Box || Act == Act.Land || Act == Act.Pet || Act == Act.Hiss || Act == Act.Stow) return false;
            double to = Fit(w, g, X, Pad(Act));
            if (Math.Abs(to - X) < 8) return false;
            seat = Act; seatLen = ActLen; Go(Goal.Inside, g, to, false);
            return true;
        }

        // ---------- Прыжки и лазание ----------

        /// <summary>Прыжок по дуге с приземлением в (tx, p.Y).</summary>
        void Hop(double tx, Plat p, double over)
        {
            if (p == null) return;
            Leap(tx, p.Y, over);
            leapTo = p.Id; toWall = false;
        }

        void Leap(double tx, double ty, double over)
        {
            if (inCot) Y -= Cot.Lift * Zoom; // с подушки
            double top = Math.Min(Y, ty) - over;
            double up = Math.Sqrt(2 * (Y - top) / G), down = Math.Sqrt(2 * (ty - top) / G);
            VY = -G * up; VX = (tx - X) / (up + down);
            leaping = true; leapLow = false;
            Leave();
            Set(Act.Jump, up + down);
        }

        static Plat Wall(WorldState w, IntPtr id)
        {
            foreach (Plat p in w.Plats) if (p.Id == id && !p.Floor) return p;
            return null;
        }

        void ClimbUp(double dt, WorldState w)
        {
            Plat t = null;
            foreach (Plat p in w.Plats) if (p.Id == ground && Corner(p, wallSide)) t = p;
            if (t == null) { Leave(); VX = wallSide * 60; VY = 0; Set(Act.Fall, 1e9); return; }
            groundWL = t.WL;
            X = wallSide < 0 ? t.WL : t.WR;
            double pull = 105 * (1 + 0.5 * Math.Sin(Stride / Zoom * 0.305)) * Zoom * dt; // подтягивается толчками, в такт лапам
            Y -= pull; Stride += pull;
            if (Y <= t.Y + 6)
            {
                Y = t.Y + 6; Set(Act.Mount, 0.62);
            }
        }

        /// <summary>Как лежит тело, пока кот переваливается через край: доля пути внутрь и высота над краем.</summary>
        public static void MountPath(double q, out double inside, out double y)
        {
            q = Math.Max(0, Math.Min(1, q)); double e = q * q * (3 - 2 * q);
            inside = 34 * e; y = 6 * (1 - e) - 9 * Math.Sin(Math.PI * q);
        }

        void MountTop(WorldState w)
        {
            Plat t = null;
            foreach (Plat p in w.Plats) if (p.Id == ground && Corner(p, wallSide)) t = p;
            if (t == null) { Leave(); VX = wallSide * 60; VY = 0; Set(Act.Fall, 1e9); return; }
            double inside, y; MountPath(ActT / ActLen, out inside, out y);
            groundWL = t.WL; X = (wallSide < 0 ? t.WL : t.WR) - wallSide * inside * Zoom; Y = t.Y + y * Zoom;
            if (ActT >= ActLen) { Stand(t); Onward(w, t); Set(Act.Look, 0.25); }
        }

        /// <summary>Угол окна открыт: по этой стороне можно залезть наверх.</summary>
        static bool Corner(Plat p, int side) { return !p.Floor && (side < 0 ? Math.Abs(p.L - p.WL) < 3 : Math.Abs(p.R - p.WR) < 3) && p.R - p.L > 80; }

        static bool OnScreen(WorldState w, double x)
        {
            foreach (Plat p in w.Plats) if (p.Floor && x > p.L + 40 && x < p.R - 40) return true;
            return false;
        }

        /// <summary>Как попасть с одной опоры на другую: сразу прыгнуть (0), влезть слева (-1) или справа (1), никак (2).</summary>
        static int Way(WorldState w, Plat a, Plat b, double x)
        {
            double rise = a.Y - b.Y;
            double land = Clamp(x, b.L + Edge, b.R - Edge), off = Clamp(land, a.L + 8, a.R - 8);
            if (rise <= JumpUp && Math.Abs(land - off) <= Reach) return 0;
            if (rise <= JumpUp || a.Y - b.WB > JumpUp - 60) return 2;
            int best = 2; double far = 1e9;
            for (int s = -1; s <= 1; s += 2)
            {
                double wx = s < 0 ? b.WL : b.WR;
                if (!Corner(b, s) || !OnScreen(w, wx)) continue;
                if (Math.Abs(wx - Clamp(wx, a.L + 8, a.R - 8)) > 260) continue;
                if (Math.Abs(wx - x) < far) { far = Math.Abs(wx - x); best = s; }
            }
            return best;
        }

        // ---------- Дорога к цели ----------

        void Travel(double dt, WorldState w, Plat g)
        {
            goalT += dt;
            // Гулял или охотился, а хозяин начал печатать — тоже за клавиатуру.
            if (w.Typing && Goal != Goal.Food && !(Goal == Goal.Inside && seat == Act.Type) && Act != Act.Land) { Stop(); StartType(); return; }
            if (Act == Act.Land || Act == Act.Stretch) { if (ActT < ActLen) return; }
            if (w.Video && Goal == Goal.Wander && Act != Act.Crouch) { GoVideo(w, g); return; }
            if (Goal == Goal.Video && !w.Video) { Stop(); Set(Act.Look, 2); return; }
            if (goalT > 45) { Stop(); Set(Act.Sit, 3); return; }

            if (Goal == Goal.Cot || Goal == Goal.Icon)
            {
                if (Goal == Goal.Cot && Cot == null) { Stop(); Set(Act.Look, 2); return; }
                double aim = Goal == Goal.Cot ? CotSide : iconX; dest = IntPtr.Zero;
                destX = g.Floor ? aim : Clamp(aim, g.L - 60, g.R + 60); // с окна — сначала вниз, где ближе
                if (Goal == Goal.Cot && g.Floor && Cot.X >= g.L && Cot.X <= g.R) { SeekCot(dt, g); return; }
            }
            if (Goal == Goal.Low || Goal == Goal.Icon && g.Floor)
            {
                Plat l = g.Floor ? LowAt(w, g, X) : null;
                if (l == null || Goal == Goal.Icon && (iconX < l.L || iconX > l.R)) { Stop(); Set(Act.Look, 2); return; }
                if (Act != Act.Crouch) { if (Goal == Goal.Icon) FaceTo(iconX); Set(Act.Crouch, 0.45); return; }
                if (ActT < ActLen) return;
                if (Goal == Goal.Low) Stop(); else goalT = 0;
                lowT = R(30, 75); lowWait = R(200, 420);
                Leap(Clamp(X + Face * 24 * Zoom, l.L + Edge, l.R - Edge), l.Y, 16 * Zoom); leapTo = l.Id; leapLow = true; toWall = false;
                return;
            }
            if (Goal == Goal.Cursor) { if (Hunt(dt, w, g)) return; }
            if (Goal == Goal.Ball) { if (Chase(w, g)) return; }
            if (Goal == Goal.Moth) { if (Flutter(g)) return; }
            if (Goal == Goal.Food)
            {
                if (Bowl == null) { Stop(); Set(Act.Sit, 2); return; }
                destX = Bowl.X;
                if (g.Floor && Math.Abs(g.Y - Bowl.Y) < 5)
                {
                    int side = X < Bowl.X ? -1 : 1;
                    double at = Bowl.X + side * 44 * Zoom;
                    if (Math.Abs(Fit(w, g, at, 50 * Zoom) - at) > 1) { side = -side; at = Bowl.X + side * 44 * Zoom; } // миска у края — подойти с другой стороны
                    if (Math.Abs(X - at) < 5) { Face = -side; Stop(); Set(Act.Eat, 7); return; }
                    Step(dt, at, true, g);
                    return;
                }
            }

            Plat d = null;
            foreach (Plat p in w.Plats)
                if (p.Id == dest && (d == null || Math.Abs(destX - Clamp(destX, p.L, p.R)) < Math.Abs(destX - Clamp(destX, d.L, d.R)))) d = p;
            if (d == null) { Stop(); Set(Act.Look, 2); return; }

            if (d.Id == g.Id && Math.Abs(d.Y - g.Y) < 2 && Math.Abs(d.L - g.L) < 2)
            {
                bool calm = Goal == Goal.Wander || Goal == Goal.Owner || Goal == Goal.Nap || Goal == Goal.Video;
                double tx = calm ? Fit(w, g, destX, Pad(Goal == Goal.Video ? Act.Watch : Act.Sleep)) : Clamp(destX, g.L + Edge, g.R - Edge);
                if (Math.Abs(X - tx) > (Goal == Goal.Claw ? 0.5 : 5)) { Step(dt, tx, run, g); return; }
                if (Goal == Goal.Claw)
                {
                    Stop(); Face = clawSide; ClawWall = g.Floor;
                    if (!ClawThere(w)) { Set(Act.Look, 2); return; }
                    clawWait = 150; Fun = Clamp(Fun + 0.1, 0, 1);
                    Set(Act.Scratch, R(4, 6.5));
                    return;
                }
                if (Goal == Goal.Crate)
                {
                    if (Crate == null || Crate.Held || Math.Abs(X - Crate.X) > 130 * Zoom) { Stop(); nap = false; Set(Act.Look, 2); return; }
                    FaceTo(Crate.X);
                    if (Act != Act.Crouch) { Set(Act.Crouch, 0.45); return; }
                    if (ActT < ActLen) return;
                    Stop(); toBox = true; Leap(Crate.X, g.Y, 66 * Zoom); leapTo = g.Id;
                    return;
                }
                if (Goal == Goal.Inside) { Stop(); Set(seat, seatLen); return; }
                if (Goal == Goal.Nap) { Stop(); Doze(R(90, 300)); return; }
                if (Goal == Goal.Video) { Stop(); FaceTo((w.VL + w.VR) / 2); Set(Act.Watch, 1e9); Chat("watch", 900); return; }
                if (Goal == Goal.Owner)
                {
                    Stop(); FaceTo(w.CursorX);
                    if (Hungry(w)) { Set(Act.Beg, 6); begWait = 200; Chat(Hunger > 0.6 ? "hungry" : "dinner", 5); Noise("meow"); }
                    else Set(Act.Sit, 6);
                }
                else if (Goal != Goal.Cursor && Goal != Goal.Ball && Goal != Goal.Moth) { Stop(); Set(rnd.Next(2) == 0 ? Act.Sit : Act.Look, R(2, 6)); }
                return;
            }

            int way = Way(w, g, d, Clamp(destX, d.L + Edge, d.R - Edge));
            if (way == 0)
            {
                // Прыгать лучше оттуда, где до цели ближе всего.
                double land = Clamp(destX, d.L + Edge, d.R - Edge);
                double off = Clamp(land, g.L + 8, g.R - 8);
                double near = Clamp(X, d.L + Edge, d.R - Edge);
                if (Math.Abs(near - X) < 150) { land = near; off = X; }
                if (Math.Abs(X - off) > 6 && Act != Act.Crouch) { Step(dt, off, run, g); return; }
                if (Act != Act.Crouch) { FaceTo(land); Set(Act.Crouch, 0.35); return; }
                if (ActT < ActLen) return;
                Hop(land, d, d.Y < g.Y ? 34 : 24);
            }
            else if (way != 2)
            {
                double wx = way < 0 ? d.WL : d.WR;
                double off = Clamp(wx + way * 70, g.L + 8, g.R - 8);
                if (Math.Abs(X - off) > 6 && Act != Act.Crouch) { Step(dt, off, run, g); return; }
                if (Act != Act.Crouch) { FaceTo(wx); Set(Act.Crouch, 0.4); return; }
                if (ActT < ActLen) return;
                wallSide = way;
                wallY = Math.Min(g.Y - 60, d.WB - 20);
                Leap(wx, wallY, 14);
                leapTo = d.Id; toWall = true;
            }
            else { Stop(); Set(Act.Look, 2); }
        }

        /// <summary>Проголодался. В привычный час обеда хватает и лёгкого аппетита.</summary>
        bool Hungry(WorldState w) { return Hunger > 0.6 || w.Dinner && Hunger > 0.3; }

        void FaceTo(double x) { if (Math.Abs(x - X) > 3) Face = x > X ? 1 : -1; }

        void Step(double dt, double tx, bool fast, Plat g)
        {
            Act want = fast ? Act.Run : Act.Walk;
            if (Act != want) Set(want, 1e9);
            double d = tx - X, dir = Math.Sign(d), top = (fast ? 235 : 52) * Zoom, up = (fast ? 700 : 190) * Zoom;
            // Разгон и плавная остановка; при развороте скорость начинается с нуля.
            if (pace * dir < 0 || ActT == 0) pace = Math.Abs(pace) < top && pace * dir > 0 ? pace : 0;
            double v = Math.Min(Math.Min(Math.Abs(pace) + up * dt, top), Math.Max(14 * Zoom, Math.Sqrt(2 * up * Math.Abs(d))));
            pace = v * dir;
            FaceTo(tx);
            double step = Math.Min(Math.Abs(d), v * dt);
            X = Clamp(X + step * dir, g.L + 2, g.R - 2);
            Stride += step;
        }

        void StartType() { Set(Act.Type, 1e9); if (rnd.Next(8) == 0) Chat("typing", 240); }

        // ---------- Охота на курсор ----------

        /// <summary>Возвращает true, если в этот раз обошлось без похода к курсору.</summary>
        bool Hunt(double dt, WorldState w, Plat g)
        {
            if (goalT > 25 || pounces >= 4 && Act != Act.Bat) { Stop(); playWait = 90; Set(Act.Sit, 3); return true; }
            double dx = w.CursorX - X, up = g.Y - w.CursorY;

            if (Act == Act.Bat)
            {
                if (Math.Abs(dx) > 85 || up > 95 || up < -20) { Set(Act.Look, 0.3); return true; }
                FaceTo(w.CursorX);
                int beats = (int)(ActT / 0.32), before = (int)((ActT - dt) / 0.32);
                if (beats != before) { Fun = Clamp(Fun + 0.05, 0, 1); if (NudgeCursor && !w.ButtonDown) w.Nudge(Face * R(4, 13), R(-7, 3)); }
                if (ActT > ActLen) { Stop(); playWait = 90; Set(Act.Sit, 3); }
                return true;
            }
            if (Act == Act.Stalk)
            {
                FaceTo(w.CursorX);
                if (ActT < ActLen) return true;
                if (Math.Abs(dx) > 240 || up > 280 || up < -30) { Set(Act.Look, 0.4); pounces++; return true; }
                pounce = true; pounces++;
                double tx = Clamp(w.CursorX, g.L + Edge, g.R - Edge);
                Hop(tx, g, Clamp(up - 30, 26, 230));
                return true;
            }
            pounce = false;
            if (Act == Act.Look && ActT < ActLen) { FaceTo(w.CursorX); return true; }

            Plat under = Under(w, w.CursorX, w.CursorY);
            if (under != null && under.Id == g.Id && Math.Abs(dx) < 130)
            {
                FaceTo(w.CursorX);
                if (up < 90 && Math.Abs(dx) < 60) Set(Act.Bat, R(1.6, 3));
                else if (up < 280) Set(Act.Stalk, R(0.6, 1.2));
                else { Set(Act.Look, 1.2); pounces += 3; } // не достать: взглянул и хватит
                return true;
            }
            if (under != null && Way(w, g, under, w.CursorX) != 2 || under != null && under.Id == g.Id) { dest = under.Id; destX = w.CursorX; }
            else { dest = g.Id; destX = Clamp(w.CursorX, g.L, g.R); if (Math.Abs(X - Clamp(destX, g.L + Edge, g.R - Edge)) < 8) { pounces++; Set(Act.Look, 1); return true; } }
            return false;
        }

        // ---------- Клубок ----------

        /// <summary>Хозяин бросил клубок. Спящий, занятый едой или клавиатурой кот не побежит.</summary>
        public void Fetch(WorldState w)
        {
            if (!hasGround || Act == Act.Sleep || Act == Act.Eat || Act == Act.Type || Act == Act.Climb || Act == Act.Mount || Act == Act.Held || Goal == Goal.Food || Energy < 0.08) return;
            StartBall(w);
        }

        void StartBall(WorldState w)
        {
            Plat g = Here(w);
            if (g == null) return;
            Stop(); kicks = 0; kicked = false;
            Go(Goal.Ball, g, Ball.X, true);
            FaceTo(Ball.X); Set(Act.Stalk, R(0.4, 0.9)); // сначала прицелиться
        }

        /// <summary>Догоняет клубок и бьёт лапой. Возвращает true, если в этот раз идти не надо.</summary>
        bool Chase(WorldState w, Plat g)
        {
            if (Ball == null) { Stop(); Set(Act.Look, 2); return true; }
            if ((goalT > 30 || kicks >= 7) && Act != Act.Bat) { Stop(); ballWait = R(60, 150); Chat("ball", 120); Set(Act.Sit, 4); return true; }
            if (Act == Act.Bat)
            {
                double gap = Math.Abs(Ball.X - X);
                if (!kicked && ActT > 0.22)
                {
                    kicked = true;
                    if (!Ball.Held && gap < 58 * Zoom && Math.Abs(Ball.Y - g.Y) < 70 * Zoom)
                    {
                        Ball.VX = Face * R(170, 480) * Zoom; Ball.VY = -R(60, 420) * Zoom; Ball.Resting = false;
                        kicks++; Fun = Clamp(Fun + 0.07, 0, 1);
                    }
                }
                if (ActT < 0.42) return true;
                Set(Act.Look, R(0.1, 0.45)); return true;
            }
            if ((Act == Act.Stalk || Act == Act.Look) && ActT < ActLen) { FaceTo(Ball.X); return true; }
            Plat on = Under(w, Ball.X, Ball.Y - 4);
            if (on == null || Ball.Held) { FaceTo(Ball.X); Set(Act.Look, 0.3); return true; }
            if (on.Id == g.Id && Math.Abs(on.L - g.L) < 2 && Math.Abs(on.Y - g.Y) < 2)
            {
                double dx = Ball.X - X;
                if (Math.Abs(dx) < 40 * Zoom)
                {
                    FaceTo(Ball.X);
                    if (Ball.Y > g.Y - 50 * Zoom) { kicked = false; Set(Act.Bat, 0.45); } else Set(Act.Look, 0.1);
                    return true;
                }
                dest = g.Id; destX = Ball.X - Math.Sign(dx) * 24 * Zoom;
                if (Math.Abs(X - Clamp(destX, g.L + Edge, g.R - Edge)) < 6) { kicks++; Set(Act.Look, 0.8); return true; } // закатился в угол, не достать
                return false;
            }
            if (!Ball.Resting) { FaceTo(Ball.X); if (Act != Act.Crouch) { Set(Act.Look, 0.15); return true; } }
            if (Way(w, g, on, Ball.X) == 2) { Stop(); ballWait = 45; Set(Act.Look, 2); return true; }
            dest = on.Id; destX = Ball.X;
            return false;
        }

        void Caught(WorldState w)
        {
            pounce = false;
            Fun = Clamp(Fun + 0.3, 0, 1);
            if (NudgeCursor && !w.ButtonDown) w.Nudge(Face * R(10, 24), R(6, 18));
            Chat("caught", 40);
        }

        /// <summary>Опора прямо под точкой.</summary>
        static Plat Under(WorldState w, double x, double y)
        {
            Plat best = null;
            foreach (Plat p in w.Plats)
                if (x >= p.L && x <= p.R && p.Y >= y - 12 && (best == null || p.Y < best.Y)) best = p;
            return best;
        }

        // ---------- Чем заняться ----------

        void Rest(double dt, WorldState w, Plat g)
        {
            // Край окна заехал под кота — отойти от обрыва.
            if (X < g.L || X > g.R) X = Clamp(X, g.L + 4, g.R - 4);
            if (StepInside(w, g)) return;

            switch (Act)
            {
                case Act.Eat:
                    if (Bowl == null) { Set(Act.Sit, 2); return; }
                    double bite = dt / 7;
                    Bowl.Food = Math.Max(0, Bowl.Food - bite);
                    Hunger = Clamp(Hunger - bite * 0.75, 0, 1);
                    if (Bowl.Food > 0) return;
                    Bowl = null; Love = Clamp(Love + 0.1, 0, 1); begWait = 300; sayWait = 0;
                    Chat("thanks", 10); Set(Act.Groom, Wash * 3);
                    return;
                case Act.Sleep:
                    napLeft -= dt;
                    if (Hunger > 0.85 && begWait < 0 && napLeft < 60 || napLeft < 0 && Energy > 0.85) { Set(Act.Stretch, 2.7); Chat("wake", 30); }
                    return;
                case Act.Box:
                    if (w.Typing) { StartType(); return; }
                    if (!nap) break;
                    napLeft -= dt;
                    if (Hunger > 0.85 && begWait < 0 && napLeft < 60 || napLeft < 0 && Energy > 0.85) { nap = false; Set(Act.Box, 6); Chat("wake", 30); }
                    return;
                case Act.Land:
                    if (ActT < ActLen || next == null) break;
                    Act then = next.Value; next = null; Set(then, nextLen);
                    return;
                case Act.Type:
                    if (!w.Typing && ActT > 1.3) Set(Act.Stow, 0.9);
                    return;
                case Act.Stow:
                    if (ActT < ActLen) return;
                    Set(Act.Sit, 3);
                    return;
                case Act.Scratch:
                    if (w.Typing) { StartType(); return; }
                    if (ClawWall && !ClawThere(w)) { Set(Act.Look, 2); return; } // окно убрали из-под лап
                    break;
                case Act.Groom:
                case Act.Yawn: case Act.Loaf: case Act.Hang: case Act.Roll: case Act.Knead: case Act.Itch: case Act.Spin: case Act.Dance:
                case Act.Pet:
                case Act.Beg:
                    if (w.Typing) { StartType(); return; }
                    if (Act == Act.Spin && ActT > TailCaught + 0.2) Chat("owntail", 20);
                    break;
                case Act.Watch:
                    if (w.Typing) { StartType(); return; }
                    if (!w.Video) { Set(Act.Look, 3); return; }
                    if (Energy < 0.12) { Set(Act.Sleep, 1e9); napLeft = 300; return; } // заснул под фильм
                    if (Hunger > 0.8 && begWait < 0) { begWait = 600; Set(Act.Beg, 5); Chat("hungry", 5); Noise("meow"); return; }
                    FaceTo((w.VL + w.VR) / 2);
                    // Видео переехало — пересесть
                    if (ActT > 4 && !ownSeat) { double s; Plat f = Seat(w, out s); if (f != null && (!g.Floor || Math.Abs(f.Y - g.Y) > 5 || Math.Abs(X - s) > 90)) GoVideo(w, g); }
                    return;
                case Act.Sit:
                case Act.Look:
                    if (w.Typing) { StartType(); return; }
                    // За стрелкой поворачивается не сразу и не чаще раза в несколько секунд: иначе вертится как флюгер
                    if (ActT > 0.7 && faceWait < 0 && Math.Abs(w.CursorX - X) > 110 && w.CursorStill < 0.3 && (w.CursorX > X ? 1 : -1) != Face) { FaceTo(w.CursorX); faceWait = R(3, 6); }
                    break;
            }
            if (ActT < ActLen) return;
            if (hopSoon) { hopSoon = false; if (Act == Act.Crouch) { Hop(Clamp(X + Face * 40, g.L + Edge, g.R - Edge), g, 110); return; } }
            if (Act == Act.Hiss) { Offended(w, g); return; }
            if (Bowl != null) { StartFood(); return; }
            if (Act == Act.Yawn && sleepy) { sleepy = false; Set(Act.Sleep, 1e9); return; }
            if (Act == Act.Stretch && !inCot && rnd.Next(2) == 0) { GoClaws(w, g); return; } // спросонья — самое время
            if (w.Video && Energy >= 0.12) { GoVideo(w, g); return; }
            Decide(w, g);
        }

        /// <summary>Взвешивает занятия по потребностям, обстановке и настроению и берёт самое желанное.</summary>
        void Decide(WorldState w, Plat g)
        {
            if (inCot) { DecideCot(w, g); return; }
            if (g.Low) { DecideLow(w, g); return; }
            // Если ничего не горит, часто просто дурачится: что-нибудь случайное, но не то же, что в прошлый раз
            if (Hunger < 0.7 && Energy > 0.25 && rnd.NextDouble() < 0.4)
            {
                var may = new List<string> { "loaf", "loaf", "yawn", "itch", "roll", "knead", "groom" };
                if (!g.Floor) { may.Add("hang"); may.Add("hang"); may.Add("hang"); }
                if (spinWait < 0 && Fun > 0.3) { may.Add("spin"); may.Add("spin"); } // за хвостом гоняется изредка: раз в полчаса или реже
                if (w.Music) { may.Add("dance"); may.Add("dance"); may.Add("dance"); }
                may.RemoveAll(delegate(string t) { return t == lastTrick; });
                lastTrick = may[rnd.Next(may.Count)];
                if (lastTrick == "groom") Set(Act.Groom, Wash * rnd.Next(2, 5)); else Trick(lastTrick);
                return;
            }
            bool night = w.Hour >= 23 || w.Hour < 7;
            bool active = w.CursorStill < 5;
            string pick = "sit"; double top = 0.42 * R(0.4, 1.4);
            Action<string, double> want = delegate(string name, double score)
            {
                score *= R(0.4, 1.4);
                if (score > top) { top = score; pick = name; }
            };
            want("sleep", Math.Pow(1 - Energy, 2) * 2.2 + (night ? 0.25 : 0.03) + (w.Away > 300 ? 0.4 : 0)); // хозяина нет — самое время вздремнуть
            want("walk", 0.36);
            want("other", 0.46 * (0.4 + Energy));
            want("groom", 0.25);
            if (clawWait < 0) want("scratch", 0.45);
            want("look", 0.25);
            if (Cot != null && cotWait < 0 && !inBox) want("cot", 0.85 + (1 - Energy) * 0.6 + (night ? 0.4 : 0));
            if (iconWait < 0 && g.Floor && !inBox && w.CursorY < g.Y - 10 && w.Icons.Count > 0) want("icon", 0.55);
            if (lowWait < 0 && g.Floor && !inBox && LowAt(w, g, X) != null) want("low", 0.9);
            if (playWait < 0 && active && !w.ButtonDown) want("play", (1 - Fun) * 1.3 * (0.3 + Energy));
            if (Ball != null && ballWait < 0 && Energy > 0.25) want("ball", 0.3 + (1 - Fun) * 1.2);
            if (begWait < 0 && Hungry(w)) want("beg", Math.Max(Hunger, 0.6) * 3);
            if (Crate != null && crateWait < 0 && !inBox) want("crate", 0.8);
            if (Moth != null && mothWait < 0 && Energy > 0.25) want("moth", 1.6);
            if (active) want("owner", (1 - Love) * 0.6);

            switch (pick)
            {
                case "sleep": Bed(w); break;
                case "low": Go(Goal.Low, g, X, false); break;
                case "cot": if (!ToCot(w, false)) { cotWait = 60; GoWander(w); } break;
                case "icon": if (!StartIcon(w)) { iconWait = 60; GoWander(w); } break;
                case "crate": StartCrate(w, false); break;
                case "moth": StartMoth(w); break;
                case "walk": GoWander(w); break;
                case "other": if (!GoOther(w)) GoWander(w); break;
                case "groom": Set(Act.Groom, Wash * rnd.Next(2, 5)); break;
                case "scratch": GoClaws(w, g); break;
                case "look": Set(Act.Look, R(4, 9)); break;
                case "play": GoPlay(w); break;
                case "ball": StartBall(w); break;
                case "beg": GoOwner(w); break;
                case "owner": GoOwner(w); if (Fun < 0.25) Chat("bored", 400); break;
                default: Set(Act.Sit, R(8, 20)); break;
            }
        }

        /// <summary>Выбирает, где спать: в коробке, на любимом месте или прямо тут.</summary>
        void Bed(WorldState w)
        {
            if (inBox) { nap = true; napLeft = R(90, 300); Set(Act.Box, 1e9); return; }
            if (Cot != null && rnd.NextDouble() < 0.9 && ToCot(w, true)) return;
            if (Crate != null && rnd.Next(2) == 0) { StartCrate(w, true); if (Goal == Goal.Crate) return; }
            Plat g = Here(w);
            if (FavX >= 0 && g != null && (!g.Floor || Math.Abs(Fit(w, g, FavX, Pad(Act.Sleep)) - X) > 60))
                foreach (Plat p in w.Plats) if (p.Floor && FavX >= p.L && FavX <= p.R && (p == g || Way(w, g, p, FavX) != 2)) { Go(Goal.Nap, p, FavX, false); return; }
            Doze(R(90, 300));
        }

        /// <summary>Идёт точить когти. С пола — к краю экрана или к боку окна, с окна — к концу его верхнего края.</summary>
        void GoClaws(WorldState w, Plat g)
        {
            clawId = IntPtr.Zero;
            if (g.Low) { g = Over(w, g, X); if (g == null) { Set(Act.Look, 2); return; } }
            if (!g.Floor)
            {
                clawSide = X > (g.L + g.R) / 2 ? 1 : -1;
                Go(Goal.Claw, g, clawSide > 0 ? g.R - 52 * Zoom : g.L + 52 * Zoom, false);
                return;
            }
            double best = 1e9, to = X;
            Action<IntPtr, int, double, double> add = delegate(IntPtr id, int side, double edge, double gap)
            {
                double at = edge - side * gap * Zoom, far = Math.Abs(at - X) * R(0.6, 1.4);
                if (far >= best || at < g.L + Edge || at > g.R - Edge) return;
                best = far; to = at; clawId = id; clawSide = side; clawX = edge;
            };
            if (!Beyond(w, g, g.L - 6)) add(IntPtr.Zero, -1, g.L, 45);
            if (!Beyond(w, g, g.R + 6)) add(IntPtr.Zero, 1, g.R, 45);
            foreach (Plat p in w.Plats)
            {
                if (p.Floor || p.Y > g.Y - 100 * Zoom || p.WB < g.Y - 40 * Zoom) continue; // бок окна должен быть на высоте лап
                if (Corner(p, -1)) add(p.Id, 1, p.WL, 40);
                if (Corner(p, 1)) add(p.Id, -1, p.WR, 40);
            }
            if (best > 1e8) { Set(Act.Look, 2); return; }
            Go(Goal.Claw, g, to, Math.Abs(to - X) > 500);
        }

        /// <summary>За краем этого пола начинается другой монитор: это не край экрана.</summary>
        static bool Beyond(WorldState w, Plat g, double x)
        {
            foreach (Plat p in w.Plats) if (p.Floor && p != g && x > p.L && x < p.R) return true;
            return false;
        }

        bool ClawThere(WorldState w)
        {
            if (clawId == IntPtr.Zero) return true;
            foreach (Plat p in w.Plats) if (p.Id == clawId && Corner(p, -clawSide) && Math.Abs((clawSide > 0 ? p.WL : p.WR) - clawX) < 4) return true;
            return false;
        }

        void Go(Goal goal, Plat p, double x, bool fast) { Goal = goal; dest = p.Id; destX = x; run = fast; goalT = 0; }

        void GoWander(WorldState w)
        {
            Plat g = Here(w);
            if (g == null) return;
            double to = Stroll(w, g, 120, 440);
            if (double.IsNaN(to)) { Set(rnd.Next(2) == 0 ? Act.Sit : Act.Look, R(3, 7)); return; } // гулять негде
            Go(Goal.Wander, g, to, Energy > 0.6 && Math.Abs(to - X) > 200 && rnd.Next(5) == 0);
        }

        /// <summary>Куда прогуляться: чаще дальше в ту же сторону, а если там мало места — обратно. NaN — места нет нигде.</summary>
        double Stroll(WorldState w, Plat g, double near, double far)
        {
            int dir = rnd.Next(5) > 0 || ActT < 6 ? Face : -Face; // только что пришёл — не разворачивается обратно
            for (int i = 0; i < 2; i++, dir = -dir)
            {
                if (i == 1 && ActT < 4 && dir != Face) break; // дальше некуда — сперва посидит, потом пойдёт назад
                double to = Fit(w, g, X + dir * R(near, far), Pad(Act.Sleep));
                if ((to - X) * dir > near * 0.7) return to;
            }
            return double.NaN;
        }

        /// <summary>Забрался или спрыгнул, гуляя: идёт дальше туда, куда смотрит, а не разворачивается к месту, откуда пришёл.</summary>
        void Onward(WorldState w, Plat p)
        {
            if (Goal != Goal.Wander || dest != p.Id) return;
            double to = Fit(w, p, X + Face * R(70, 260), Pad(Act.Sleep));
            destX = (to - X) * Face > 40 ? to : X;
        }

        bool GoOther(WorldState w)
        {
            Plat g = Here(w);
            if (g == null) return false;
            var can = new List<Plat>();
            foreach (Plat p in w.Plats)
                if (p.Id != g.Id && Way(w, g, p, Clamp(X, p.L + Edge, p.R - Edge)) != 2) can.Add(p);
            if (can.Count == 0) return false;
            Plat to = can[rnd.Next(can.Count)];
            Go(Goal.Wander, to, Clamp(X + R(-260, 260), to.L + Edge, to.R - Edge), rnd.Next(3) == 0);
            return true;
        }

        void GoPlay(WorldState w)
        {
            Plat g = Here(w);
            if (g == null) return;
            pounces = 0; pounce = false;
            Go(Goal.Cursor, g, w.CursorX, true);
        }

        /// <summary>Место рядом с видео на полу: под ним, если там свободно, иначе сбоку, чтобы не загораживать.</summary>
        Plat Seat(WorldState w, out double x)
        {
            double mid = (w.VL + w.VR) / 2, gap = 66 * Zoom; Plat f = null; x = X;
            foreach (Plat p in w.Plats) if (p.Floor && mid >= p.L && mid <= p.R && p.Y > w.VT && (f == null || p.Y < f.Y)) f = p;
            if (f == null) return null;
            bool right = w.VR + gap <= f.R - 64 * Zoom, left = w.VL - gap >= f.L + 64 * Zoom;
            if (f.Y - w.VB > 112 * Zoom) x = X < mid ? w.VL + gap : w.VR - gap;
            else if (right && (!left || Math.Abs(X - w.VR) <= Math.Abs(X - w.VL))) x = w.VR + gap;
            else if (left) x = w.VL - gap;
            else x = f.R - 64 * Zoom; // видео во всю ширину: в уголке
            x = Clamp(x, f.L + 64 * Zoom, f.R - 64 * Zoom);
            return f;
        }

        void GoVideo(WorldState w, Plat g)
        {
            double x; Plat f = Seat(w, out x);
            if (ownSeat || f == null) { Stop(); FaceTo((w.VL + w.VR) / 2); Set(Act.Watch, 1e9); Chat("watch", 900); return; }
            // С высокого окна сначала спрыгнуть вниз, а уже там дойти
            Go(Goal.Video, f, x, Math.Abs(x - X) > 400);
        }

        void GoOwner(WorldState w)
        {
            Plat g = Here(w);
            if (g == null) return;
            Plat u = Under(w, w.CursorX, w.CursorY);
            if (u == null || u.Id != g.Id && Way(w, g, u, w.CursorX) == 2) u = g;
            double x = w.CursorX + (X < w.CursorX ? -60 : 60);
            Go(Goal.Owner, u, Clamp(x, u.L + Edge, u.R - Edge), Math.Abs(x - X) > 350);
        }
    }
}
