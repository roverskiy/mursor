using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Text;
using System.Threading;

namespace Kotik
{
    static class Tests
    {
        static int bad;
        static void Check(bool ok, string what) { Console.WriteLine((ok ? "ок      " : "ОШИБКА  ") + what); if (!ok) bad++; }

        static Plat Win(int id, double l, double t, double r, double b) { return new Plat { Id = (IntPtr)id, L = l, R = r, Y = t, WL = l, WR = r, WB = b }; }
        static WorldState World(params Plat[] wins)
        {
            var w = new WorldState { CursorX = 700, CursorY = 780 };
            w.Plats.Add(new Plat { L = 0, R = 1536, Y = 816 });
            w.Lows.Add(new Plat { Id = (IntPtr)(-101), Low = true, L = 0, R = 1536, Y = 863 });
            w.Plats.AddRange(wins);
            return w;
        }
        static Cat New(int seed) { return new Cat(seed) { X = 300, Y = 700 }; }
        static bool Until(Cat c, WorldState w, double sec, Func<bool> f) { for (double t = 0; t < sec; t += 1 / 60.0) { c.Tick(1 / 60.0, w); if (f()) return true; } return false; }

        static int Main()
        { Lang.Use("ru");
            // Долгая жизнь в меняющемся мире
            var seen = new HashSet<Act>(); bool broken = false; string how = ""; int onWin = 0;
            for (int seed = 0; seed < 12; seed++)
            {
                var rnd = new Random(seed); WorldState w = World(); Cat c = New(seed); c.Hunger = 0.55; if (seed % 2 == 1) { c.Crate = new Crate { X = 200 + seed * 100, Y = 816 }; c.Ball = new Ball { X = 500, Y = 500 }; c.FavX = 900; } if (seed % 3 == 0) c.Cot = new Cot { X = 76 };
                for (int i = 0; i < 60 * 60 * 40; i++)
                {
                    if (i % 1800 == 0)
                    {
                        w = World();
                        for (int k = rnd.Next(4); k > 0; k--) { double l = rnd.Next(1000), t = 100 + rnd.Next(600); w.Plats.Add(Win(k, l, t, Math.Min(1536, l + 250 + rnd.Next(500)), t + 100 + rnd.Next(500))); }
                    }
                    if (i % 300 < 60) { w.CursorX = Math.Max(0, Math.Min(1535, w.CursorX + rnd.Next(-30, 31))); w.CursorY = Math.Max(0, Math.Min(863, w.CursorY + rnd.Next(-30, 31))); w.CursorStill = 0; } else w.CursorStill += 1 / 60.0;
                    w.Typing = i % 5000 > 4700;
                    if (seed % 2 == 1 && i % 9000 == 0) { c.Moth = new Moth(i) { X = c.X + 200, Y = c.Y - 200 }; c.Spot(w); }
                    if (i % 7919 == 0) { c.Grab(); c.Tick(1 / 60.0, w); c.Release(rnd.Next(-900, 900), rnd.Next(-900, 900)); }
                    if (i % 40000 == 39999) c.Feed(new Bowl { X = 600, Y = 816 });
                    c.Tick(1 / 60.0, w);
                    seen.Add(c.Act); if (c.Grounded && !c.OnFloor) onWin++;
                    if (double.IsNaN(c.X + c.Y) || c.X < -60 || c.X > 1600 || c.Y > 947 || c.Y < -400) { broken = true; how = "seed " + seed + " шаг " + i + " " + c.Act + " " + c.X + ";" + c.Y; break; }
                }
            }
            Check(!broken, "8 часов жизни: кот не теряется за экраном " + how);
            Check(onWin > 10000, "ходит по окнам");
            foreach (Act a in new[] { Act.Walk, Act.Run, Act.Jump, Act.Climb, Act.Sleep, Act.Groom, Act.Beg, Act.Eat, Act.Stalk, Act.Bat, Act.Type, Act.Stow, Act.Scratch, Act.Yawn, Act.Loaf, Act.Hang, Act.Roll, Act.Knead, Act.Itch, Act.Box }) Check(seen.Contains(a), "встречается занятие " + a);

            // Запрыгнуть и залезть
            WorldState lo = World(Win(1, 300, 650, 800, 810)); Cat j = New(1); Until(j, lo, 3, () => j.Grounded); lo.CursorX = 600; lo.CursorY = 640; j.Command("come", lo);
            Check(Until(j, lo, 15, () => j.Ground == (IntPtr)1 && j.Grounded), "запрыгивает на низкое окно");
            WorldState hi = World(Win(1, 500, 300, 1000, 800)); Cat k2 = New(2); Until(k2, hi, 3, () => k2.Grounded); hi.CursorX = 700; hi.CursorY = 280; k2.Command("come", hi);
            bool climbed = Until(k2, hi, 20, () => k2.Act == Act.Climb);
            Check(climbed && Until(k2, hi, 10, () => k2.Grounded), "залезает на высокое окно по стенке");

            // Окно двигают и закрывают
            Plat p = hi.Plats[1]; double x0 = k2.X; p.L += 50; p.R += 50; p.WL += 50; p.WR += 50; p.Y += 30; k2.Command("sit", hi); k2.Tick(0.016, hi);
            Check(Math.Abs(k2.X - x0 - 50) < 1 && k2.Y == p.Y, "едет вместе с окном");
            hi.Plats.RemoveAt(1);
            Check(Until(k2, hi, 4, () => k2.OnFloor), "окно закрыли — упал на пол");

            // Голод и еда
            WorldState f = World(); Cat h = New(3); var said = new List<string>(); h.Say = said.Add; h.Hunger = 0.9; h.Energy = 1;
            Check(Until(h, f, 200, () => h.Act == Act.Beg) && said.Contains("hungry"), "голодный просит есть");
            h.Feed(new Bowl { X = 900, Y = 816 });
            Check(Until(h, f, 60, () => h.Bowl == null) && h.Hunger < 0.4 && said.Contains("thanks"), "съел миску и сказал спасибо");

            // Печать отрывает от охоты, а шаги считаются по пути
            Cat ty = New(5); WorldState tw = World(); Until(ty, tw, 3, () => ty.Grounded); tw.CursorX = 1200; ty.Command("play", tw); Until(ty, tw, 1, () => false);
            Check(ty.Stride > 50 && ty.Act == Act.Run, "бежит к курсору"); tw.Typing = true;
            Check(Until(ty, tw, 1, () => ty.Act == Act.Type), "начали печатать — достаёт клавиатуру"); tw.Typing = false;
            Check(Until(ty, tw, 3, () => ty.Act == Act.Stow) && Until(ty, tw, 2, () => ty.Act == Act.Sit), "закончили — убирает её");

            // Клавиатура убирается один раз: после долгой печати кот не должен доставать её снова
            var ts = new TypeSense(); int starts = 0; bool was = false;
            for (int i = 0; i < 60 * 20; i++) { bool now = ts.Feed(i < 600 && i % 6 == 0 ? 1 : 0, 1 / 60.0); if (now && !was) starts++; was = now; }
            Check(starts == 1 && !was, "после печати клавиатура убирается один раз, достаёт: " + starts);

            // Когти: край экрана, бок окна, верхний край окна — и никакой когтеточки посреди пола
            Cat q = New(7); WorldState qw = World(); Until(q, qw, 3, () => q.Grounded); q.Command("scratch", qw);
            Check(Until(q, qw, 45, () => q.Act == Act.Scratch) && q.ClawWall && (Math.Abs(q.X - 45) < 1 && q.Face < 0 || Math.Abs(q.X - 1491) < 1 && q.Face > 0), "точит когти о край экрана");
            q = New(8); qw = World(Win(1, 420, 300, 900, 810)); Until(q, qw, 3, () => q.Grounded); q.Command("scratch", qw);
            Check(Until(q, qw, 45, () => q.Act == Act.Scratch) && Math.Abs(q.X - 380) < 1 && q.Face > 0, "точит когти о бок окна");
            qw.Plats.RemoveAt(1); Check(Until(q, qw, 0.1, () => q.Act != Act.Scratch), "окно убрали — перестаёт");
            q = New(9); q.X = 500; q.Y = 200; qw = World(Win(1, 420, 300, 900, 700)); Until(q, qw, 3, () => q.Grounded); q.Command("scratch", qw);
            Check(Until(q, qw, 45, () => q.Act == Act.Scratch) && !q.ClawWall && Math.Abs(q.X - 472) < 1 && q.Face < 0, "на окне точит о его край");

            // Перед сном зевает, под музыку танцует, трюк прерывается печатью
            Cat z = New(10); WorldState zw = World(); Until(z, zw, 3, () => z.Grounded); z.Command("sleep", zw);
            Check(z.Act == Act.Yawn && Until(z, zw, 4, () => z.Act == Act.Sleep), "зевает и засыпает");
            z = New(11); z.Energy = 1; zw = World(); zw.Music = true; Check(Until(z, zw, 900, () => z.Act == Act.Dance), "танцует под музыку");
            zw.Typing = true; Check(Until(z, zw, 0.1, () => z.Act == Act.Type), "печать прерывает танец");

            // Видео: сесть сбоку, не загораживая, и уйти, когда кончилось
            Cat v = New(6); WorldState vw = World(); Until(v, vw, 3, () => v.Grounded);
            vw.Video = true; vw.VL = 27; vw.VT = 182; vw.VR = 1062; vw.VB = 764;
            Check(Until(v, vw, 40, () => v.Act == Act.Watch) && v.X > 1100 && v.X < 1200 && v.Face == -1, "садится справа от видео, мордой к нему");
            Check(!Until(v, vw, 120, () => v.Act != Act.Watch), "смотрит и никуда не уходит");
            v.Grab(); vw.CursorX = 500; vw.CursorY = 600; v.Tick(0.016, vw); v.Release(0, 0);
            Check(Until(v, vw, 20, () => v.Act == Act.Watch) && Math.Abs(v.X - 500) < 5, "пересадили — смотрит оттуда");
            vw.Video = false; Check(Until(v, vw, 5, () => v.Act != Act.Watch), "видео кончилось — занимается своим");

            // Поиск видео на экране 1920 на 1080: лицо шевелится всегда, фон только в опорных кадрах
            var mo = new Motion(240, 135); var px = new int[240 * 135]; var rn = new Random(1); var none = new List<Box>(); double when = 0;
            Action<double, bool, bool> play = delegate(double sec, bool video, bool scroll)
            {
                for (int n = 0; n < sec * 2; n++)
                {
                    when += 0.5;
                    if (video) for (int y = 30; y < 118; y++) for (int x = 5; x < 165; x++) if (n % 9 == 0 || x > 60 && x < 100 && y > 45) px[y * 240 + x] = rn.Next(0xFFFFFF);
                    if (scroll) for (int i = 0; i < px.Length; i++) px[i] = rn.Next(0xFFFFFF);
                    for (int i = 0; i < 40; i++) px[2 * 240 + i] = n; // мигает что-то мелкое
                    mo.Feed(px, when, none);
                }
            };
            play(20, false, false); Check(!mo.On, "на неподвижной странице видео не мерещится");
            play(25, true, false); Check(mo.On && Math.Abs(mo.Where.L - 5) < 6 && Math.Abs(mo.Where.R - 165) < 6 && Math.Abs(mo.Where.T - 30) < 6 && Math.Abs(mo.Where.B - 118) < 6, "видео найдено целиком: " + mo.Where.L + "," + mo.Where.T + "," + mo.Where.R + "," + mo.Where.B);
            play(12, false, false); Check(!mo.On, "пауза замечена");
            play(1, false, true); play(4, false, false); Check(!mo.On, "прокрутка страницы не похожа на видео");

            // Взяли на руки и бросили
            h.Grab(); h.Tick(0.016, f); h.Release(5000, -5000);
            Check(Until(h, f, 6, () => h.OnFloor), "брошенный приземляется");

            // Клубок: отскакивает, докатывается и останавливается, кот его гоняет
            Cat bc = New(12); bc.Energy = 1; WorldState bw = World(Win(1, 900, 600, 1300, 800)); Until(bc, bw, 3, () => bc.Grounded);
            int jumps = 0; bc.Ball = new Ball { X = 700, Y = 300, VX = 200, Bounced = v2 => jumps++ }; bc.Ball.Held = false;
            Check(Until(bc, bw, 12, () => jumps > 1 && (bc.Ball.Resting && !bc.Ball.Moving || bc.Goal == Goal.Ball)), "клубок отскакивает: " + jumps);
            bc.Ball.X = 1000; bc.Ball.Y = 500; bc.Ball.VX = 0; bc.Ball.Resting = false; Until(bc, bw, 0.02, () => false); bc.Fetch(bw);
            double was2 = bc.Ball.X; int hitsSeen = 0; double pv = 0; bool lost = false, up2 = false;
            for (int i = 0; i < 60 * 40; i++) { bc.Tick(1 / 60.0, bw); if (Math.Abs(bc.Ball.VX) > Math.Abs(pv) + 100) hitsSeen++; pv = bc.Ball.VX; up2 |= bc.Ground == (IntPtr)1 && bc.Grounded; if (double.IsNaN(bc.Ball.X + bc.Ball.Y) || bc.Ball.X < 0 || bc.Ball.X > 1536 || bc.Ball.Y > 830) lost = true; }
            Check(hitsSeen >= 3 && !lost, "кот гоняет клубок, ударов: " + hitsSeen); Check(up2, "запрыгнул за клубком на окно");
            var br = new Random(4); var bb = new Ball { X = 500, Y = 400 }; bool far = false;
            for (int i = 0; i < 60 * 600; i++) { if (i % 200 == 0) { bb.VX = br.Next(-1500, 1500); bb.VY = br.Next(-1500, 1200); bb.Resting = false; } bb.Tick(br.Next(8, 100) / 1000.0, bw); far |= !(bb.X >= 0 && bb.X <= 1536 && bb.Y < 1300); }
            Check(!far, "клубок не теряется даже при рывках");

            // Хозяин отошёл и вернулся; окно пропало из-под лап
            Cat mt = New(13); WorldState mw = World(); var told = new List<string>(); mt.Say = told.Add; Until(mt, mw, 3, () => mt.Grounded);
            mw.Away = 700; Until(mt, mw, 5, () => false); mw.Away = 0; Until(mt, mw, 0.1, () => false);
            Check(told.Contains("back") && mt.Goal == Goal.Owner, "встречает хозяина"); told.Clear(); Until(mt, mw, 30, () => false); Check(!told.Contains("back"), "и только один раз");
            mt = New(14); mw = World(); Until(mt, mw, 3, () => mt.Grounded); mw.Video = true; mw.VL = 27; mw.VT = 182; mw.VR = 1062; mw.VB = 764; mt.Say = told.Add; mw.Away = 900; Until(mt, mw, 5, () => false); mw.Away = 0; Until(mt, mw, 1, () => false);
            Check(!told.Contains("back"), "после фильма встречать некого");
            mt = New(15); mt.X = 500; mt.Y = 200; mw = World(Win(1, 420, 300, 900, 700)); Until(mt, mw, 3, () => mt.Grounded); mt.Command("sit", mw); mw.Plats.RemoveAt(1); mt.Tick(0.016, mw);
            Check(mt.Scare > 0, "пугается, когда окно исчезло");

            // Коробка: залезть, выскочить по делу, уснуть внутри, уронить кота в неё
            Cat cr = New(20); WorldState cw = World(); Until(cr, cw, 3, () => cr.Grounded); cr.Crate = new Crate { X = 800, Y = 600 }; Until(cr, cw, 2, () => false); cr.Command("box", cw);
            Check(Until(cr, cw, 20, () => cr.Act == Act.Box) && Math.Abs(cr.X - 800) < 1 && cr.Y == 816, "запрыгивает в коробку");
            cw.Typing = true; cr.Tick(1 / 60.0, cw); bool flew = cr.Airborne; Check(flew && Until(cr, cw, 3, () => cr.Act == Act.Type) && Math.Abs(cr.X - 800) > 60, "печать: выпрыгивает и достаёт клавиатуру"); cw.Typing = false;
            Until(cr, cw, 6, () => cr.Act == Act.Sit); cr.Command("box", cw); Until(cr, cw, 20, () => cr.Act == Act.Box); cr.Feed(new Bowl { X = 400, Y = 816 });
            Check(Until(cr, cw, 20, () => cr.Act == Act.Eat), "из коробки бежит к миске");
            cr = New(21); Until(cr, cw, 3, () => cr.Grounded); cr.Crate = new Crate { X = 60, Y = 816 }; cr.Command("box", cw); Check(Until(cr, cw, 20, () => cr.Act == Act.Box), "залезает и в коробку у края экрана");
            cr.Command("sit", cw); Check(Until(cr, cw, 3, () => cr.Act == Act.Sit) && cr.X > 100, "по просьбе вылезает"); cr.Crate = null; Until(cr, cw, 5, () => false); Check(cr.Grounded || cr.Airborne, "коробку убрали — кот цел");
            cr = New(22); Until(cr, cw, 3, () => cr.Grounded); cr.Crate = new Crate { X = 700, Y = 816 }; cr.Grab(); cw.CursorX = 715; cw.CursorY = 500; cr.Tick(0.016, cw); cr.Release(0, 0);
            Check(Until(cr, cw, 3, () => cr.Act == Act.Box), "если уронить над коробкой, попадает внутрь");
            cr = New(26); Until(cr, cw, 3, () => cr.Grounded); cr.Crate = new Crate { X = 800, Y = 600 }; cr.Command("box", cw); Check(Until(cr, cw, 15, () => cr.Act == Act.Box), "бежит к коробке, которая ещё падает");
            cr = New(23); cr.Energy = 0.05; cr.Hunger = 0.1; Until(cr, cw, 3, () => cr.Grounded); cr.Crate = new Crate { X = 700, Y = 816 }; bool napped = false; for (int i = 0; i < 40 && !napped; i++) { napped = Until(cr, cw, 60, () => cr.Napping); if (!napped) { cr.Energy = 0.05; cr.Command("sit", cw); } }
            Check(napped && Until(cr, cw, 1500, () => !cr.Napping) && cr.Energy > 0.8, "высыпается в коробке");

            // Бабочка: охота, посадка на нос, улетела
            Cat bm = New(24); bm.Energy = 1; WorldState mw2 = World(); Until(bm, mw2, 3, () => bm.Grounded); var saidM = new List<string>(); bm.Say = saidM.Add; bool leapt = false, nose = false;
            for (int k = 0; k < 6; k++) { bm.Command("sit", mw2); bm.Moth = new Moth(k) { X = bm.X + 200, Y = 600 }; if (k < 3) bm.Spot(mw2); Until(bm, mw2, 60, () => { leapt |= bm.Act == Act.Jump; if (bm.Moth != null) nose |= bm.Moth.OnCat; if (k >= 3 && bm.Goal == Goal.None && bm.Act != Act.Sit) bm.Command("sit", mw2); return bm.Moth == null; }); Check(bm.Moth == null, "бабочка улетела " + k); }
            Check(leapt, "прыгает за бабочкой"); Check(nose && saidM.Contains("moth"), "бабочка садилась на нос, кот чихнул");

            // Поглаживания, любимое место, обед по часам, праздники
            Cat pt = New(25); WorldState pw = World(); Until(pt, pw, 3, () => pt.Grounded); pt.Command("sit", pw); double lv = pt.Love; pt.Stroke(200, "tail"); Check(pt.Cross > 0 && pt.Love < lv && !pt.Purring, "сердится, когда трогают хвост");
            Cat hs = New(71); WorldState hw = World(); int hissed = 0; hs.Noise = n => { if (n == "hiss") hissed++; }; Until(hs, hw, 3, () => hs.Grounded); hs.Command("sit", hw); Action poke = () => { Until(hs, hw, 0.6, () => false); hs.Stroke(200, "tail"); };
            hs.Stroke(200, "tail"); hs.Stroke(200, "tail"); hs.Stroke(200, "tail"); Check(hissed == 0, "одно движение по хвосту — один тычок"); poke(); Check(hissed == 0 && hs.Cross > 0 && hs.Act == Act.Look, "первые два тычка терпит молча");
            int faced = hs.Face; poke(); Check(hs.Act == Act.Hiss && hissed == 1 && hs.Face == -faced, "на третий оборачивается и шипит"); hs.Stroke(300, "head"); Check(hs.Act == Act.Hiss && !hs.Purring, "пока шипит, не ласкается");
            Action again = () => { Until(hs, hw, 5, () => hs.Act != Act.Hiss && hs.Cross < 1.2); hs.Command("sit", hw); hs.Stroke(200, "tail"); };
            again(); bool swat = Until(hs, hw, 3, () => hs.Act == Act.Bat); again(); Check(swat && Until(hs, hw, 3, () => hs.Act == Act.Run), "четвёртый раз — отмахивается, пятый — убегает");
            Until(hs, hw, 40, () => hs.Goal == Goal.None && hs.Act != Act.Run); Until(hs, hw, 16, () => false); int calmed = hissed; hs.Command("sit", hw); hs.Stroke(200, "tail"); Check(hissed == calmed, "остыл — снова терпит");
            Func<double, double, double, string> toss = (high, tvx, tvy) => { string cry = ""; Cat tc = New(72); WorldState airW = World(); tc.Noise = n => { if (n.StartsWith("fly")) cry += n; }; Until(tc, airW, 3, () => tc.Grounded); cry = ""; tc.Grab(); airW.CursorX = 500; airW.CursorY = 816 - high - 74; tc.Tick(0.016, airW); tc.Release(tvx, tvy); Until(tc, airW, 4, () => tc.Grounded); return cry; };
            Check(toss(20, 0, 0) == "" && toss(200, 0, 0) == "fly" && toss(40, 300, -300) == "fly" && toss(600, 0, 0) == "fly" && toss(150, 1000, -600) == "fly", "крик по дальности броска: " + toss(20, 0, 0) + "," + toss(200, 0, 0) + "," + toss(40, 300, -300) + "," + toss(600, 0, 0) + "," + toss(150, 1000, -600));
            foreach (string kz in new[] { "knead", "scratch" }) { Cat kc = New(26); WorldState kw = World(); Until(kc, kw, 3, () => kc.Grounded); kc.Command(kz, kw); bool did = false, loud = false; Until(kc, kw, 12, () => { did |= kc.Act == Act.Knead || kc.Act == Act.Scratch; loud |= kc.Purring; return false; }); Check(did && !loud, "не мурчит, когда точит когти: " + kz); }
            int onceM = 0, twiceM = 0; bool quietOk = true;
            for (int sd = 0; sd < 40; sd++)
            {
                var helloM = new Hello(sd); int nM = 0; for (int i = 0; i < 40; i++) quietOk &= !helloM.Step(0.25, true, false); for (int i = 0; i < 600; i++) if (helloM.Step(0.016, false, false)) nM++;
                if (nM == 1) onceM++; else if (nM == 2) twiceM++; for (int i = 0; i < 600; i++) quietOk &= !helloM.Step(0.016, false, false);
            }
            Check(onceM + twiceM == 40 && onceM > 5 && twiceM > 5 && quietOk, "после полного экрана мяукает один или два раза");
            var hf = new Hello(1); int hn = 0; for (int i = 0; i < 300; i++) if (hf.Step(0.016, false, false)) hn++; for (int i = 0; i < 4; i++) hf.Step(0.25, true, false); for (int i = 0; i < 300; i++) if (hf.Step(0.016, false, false)) hn++;
            for (int i = 0; i < 40; i++) hf.Step(0.25, true, true); for (int i = 0; i < 300; i++) if (hf.Step(0.016, false, i < 100)) hn++;
            Check(hn == 0, "молчит при запуске, мелькнувшем окне и когда его спрятали");
            WorldState uw = World(); uw.CursorY = 100; Cat uc = New(31); Until(uc, uw, 3, () => uc.Grounded); uc.Command("low", uw);
            Check(Until(uc, uw, 4, () => uc.Grounded && uc.Y == 863) && uc.Lowered, "спускается ниже панели задач");
            double ux = uc.X; bool umoved = false, uback = Until(uc, uw, 160, () => { umoved |= uc.Lowered && Math.Abs(uc.X - ux) > 60; return uc.Grounded && uc.Y == 816; }); Check(uback && umoved && !uc.Lowered, "гуляет внизу и сам возвращается");
            uc.Command("low", uw); Until(uc, uw, 4, () => uc.Grounded && uc.Lowered && uc.Act != Act.Land); uc.Feed(new Bowl { X = uc.X > 700 ? 400 : 1000, Y = 816 }); Check(Until(uc, uw, 25, () => uc.Act == Act.Eat && uc.Y == 816), "снизу поднимается к миске");
            int went = 0; for (int sd = 0; sd < 6; sd++) { Cat ul = New(40 + sd); ul.Hunger = 0.1; if (Until(ul, uw, 1500, () => { ul.Hunger = 0.1; ul.Energy = 0.8; return ul.Lowered; })) went++; } Check(went == 6, "иногда спускается сам: " + went);
            WorldState bedW = World(); bedW.CursorY = 100; Cat ct = New(51); ct.Cot = new Cot { X = 76 }; Until(ct, bedW, 3, () => ct.Grounded); ct.Command("cot", bedW);
            Check(Until(ct, bedW, 25, () => ct.InCot) && ct.Y == 863 && ct.X == 76, "ложится в лежанку в углу");
            ct.Command("sleep", bedW); Check(Until(ct, bedW, 6, () => ct.Act == Act.Sleep) && ct.InCot, "спит в лежанке");
            bedW.CursorX = 900; ct.Command("come", bedW); Check(Until(ct, bedW, 30, () => ct.Goal == Goal.None && ct.Y == 816) && !ct.InCot, "выходит из лежанки, когда зовут");
            WorldState ch = World(Win(1, 900, 500, 1300, 700)); ch.CursorY = 100; Cat cb = New(52); cb.X = 1100; cb.Y = 400; cb.Cot = new Cot { X = 76 }; Until(cb, ch, 3, () => cb.Grounded); bool top = cb.Ground == (IntPtr)1; cb.Command("sleep", ch); Check(top && Until(cb, ch, 45, () => cb.InCot && cb.Act == Act.Sleep), "спускается с окна спать в лежанку");
            WorldState cf = World(); cf.Lows.Clear(); Cat cg = New(53); cg.Cot = new Cot { X = 76 }; Until(cg, cf, 3, () => cg.Grounded); cg.Command("cot", cf); Check(Until(cg, cf, 25, () => cg.InCot) && cg.Y == 816, "без панели задач лежанка стоит на полу");
            cg.Grab(); bedW.CursorX = 90; bedW.CursorY = 650; cg.Tick(1 / 60.0, bedW); cg.Release(0, 0); Check(Until(cg, bedW, 3, () => cg.Grounded) && cg.InCot && cg.Y == 863, "можно уложить в лежанку мышкой");
            double lying = 0, rest = 0; for (int sd = 0; sd < 6; sd++) { Cat cl = New(60 + sd); cl.Cot = new Cot { X = 76 }; cl.Hunger = 0.1; WorldState longW = World(Win(1, 500, 600, 900, 800)); longW.CursorY = 100; Until(cl, longW, 3600, () => { cl.Hunger = 0.1; if (cl.Act == Act.Sleep || cl.Act == Act.Loaf) { rest++; if (cl.InCot) lying++; } return false; }); } Check(lying / rest > 0.6, "чаще всего спит и лежит в лежанке: " + (lying / rest).ToString("P0"));
            WorldState iw = World(); iw.CursorY = 100; foreach (double at in new[] { 600.0, 650, 700 }) iw.Icons.Add(new Spot { X = at, Y = 840 }); Cat ic = New(54); int hits = 0, bigs = 0; bool near = true; ic.Tapped = (x, side, big) => { hits++; if (big) bigs++; near &= Math.Abs(x - ic.X) < 45 && Math.Sign(x - ic.X) == side && ic.Y == 863; };
            Until(ic, iw, 3, () => ic.Grounded); ic.Command("icon", iw); Check(Until(ic, iw, 40, () => ic.Goal == Goal.None) && hits >= 6 && bigs == 1 && near, "трогает значок лапой: " + hits + "/" + bigs);
            ic.Command("icon", iw); Until(ic, iw, 30, () => ic.Act == Act.Bat); iw.Icons.Clear(); Check(Until(ic, iw, 1, () => ic.Goal == Goal.None), "значок исчез — кот отстаёт");
            WorldState un = World(); un.Lows.Clear(); Cat uz = New(33); Until(uz, un, 3, () => uz.Grounded); uz.Command("low", un); Check(!Until(uz, un, 6, () => uz.Y > 820), "без панели задач вниз не проваливается");
            uc.Grab(); uw.CursorX = 600; uw.CursorY = 780; uc.Tick(1 / 60.0, uw); uc.Release(0, 0); Check(Until(uc, uw, 3, () => uc.Grounded) && uc.Lowered, "остаётся внизу, если его туда опустили");
            Until(pt, pw, 3, () => pt.Act != Act.Hiss); pt.Stroke(400, "head"); Check(pt.Purring && pt.Act == Act.Pet, "и мурчит, когда гладят голову");
            pt.Grab(); pw.CursorX = 1000; pw.CursorY = 700; pt.Tick(0.016, pw); pt.Release(0, 0); Until(pt, pw, 3, () => pt.Grounded); Check(Math.Abs(pt.FavX - 1000) < 2, "запоминает, куда посадили");
            pt.Command("walk", pw); Until(pt, pw, 8, () => false); bool slept = false; for (int i = 0; i < 40 && !slept; i++) { pt.Energy = 0.02; pt.Hunger = 0.1; pt.Command("sit", pw); slept = Until(pt, pw, 60, () => pt.Act == Act.Sleep); } Check(slept && Math.Abs(pt.X - 1000) < 62, "спит на любимом месте: " + (int)pt.X);
            var dm = new Memory(); var noon = new DateTime(2026, 6, 1, 13, 0, 0); dm.Ate(noon); dm.Ate(noon.AddDays(1)); Check(dm.Dinner(noon.AddDays(2)) && !dm.Dinner(noon.AddDays(2).AddHours(3)) && !dm.Dinner(noon.AddDays(1).AddMinutes(30)), "помнит час обеда");
            var js = new System.Web.Script.Serialization.JavaScriptSerializer(); var dm2 = js.Deserialize<Memory>(js.Serialize(dm)); Check(dm2.Dinner(noon.AddDays(2)), "и не забывает после перезапуска");
            Check(js.Deserialize<Memory>("{\"Name\":\"Мурзик\",\"Skin\":3}").CrateX < 0, "старый файл памяти читается"); Check(Memory.Holidays(new DateTime(2026, 12, 25)) && !Memory.Holidays(new DateTime(2027, 1, 11)), "праздники по календарю");

            // Перелезание через край: без скачка, не срывается от ласки и миски, переживает пропажу окна
            for (int k = 0; k < 3; k++)
            {
                WorldState edgeW = World(Win(1, 500, 300, 1100, 760)); edgeW.CursorX = 800; edgeW.CursorY = 280; Cat edgeC = New(30 + k); edgeC.X = 440; Until(edgeC, edgeW, 3, () => edgeC.Grounded); edgeC.Command("come", edgeW);
                if (!Until(edgeC, edgeW, 25, () => edgeC.Act == Act.Mount)) { Check(false, "добрался до края " + k); continue; }
                if (k == 1) { edgeC.Stroke(300, "head"); edgeC.Feed(new Bowl { X = 900, Y = 300 }); Check(edgeC.Act == Act.Mount, "ласка и миска не срывают перелезание"); }
                if (k == 2) { edgeW.Plats.RemoveAll(pl => !pl.Floor); Check(Until(edgeC, edgeW, 1, () => edgeC.Act == Act.Fall) && Until(edgeC, edgeW, 5, () => edgeC.Grounded), "окно закрыли на краю — упал и цел"); continue; }
                double jump = 0, wasX = edgeC.X, wasY = edgeC.Y; bool on = Until(edgeC, edgeW, 2, () => { jump = Math.Max(jump, Math.Abs(edgeC.X - wasX) + Math.Abs(edgeC.Y - wasY)); wasX = edgeC.X; wasY = edgeC.Y; return edgeC.Act != Act.Mount; });
                Check(on && edgeC.Grounded && edgeC.Y == 300 && jump < 8, "перелез плавно, самый большой шаг " + jump.ToString("0.0"));
            }

            // У края экрана кот не отдыхает наполовину спрятанным
            Act[] calmActs = { Act.Sit, Act.Look, Act.Sleep, Act.Groom, Act.Beg, Act.Watch, Act.Yawn, Act.Loaf, Act.Hang, Act.Roll, Act.Knead, Act.Itch, Act.Spin, Act.Dance, Act.Type, Act.Eat };
            foreach (string whatDo in new[] { "sit", "sleep", "loaf", "roll", "groom", "hang" })
                foreach (double from in new[] { 12.0, 1524.0 })
                {
                    bool onTop = whatDo == "hang"; WorldState nw = onTop ? World(Win(1, 0, 600, 1536, 800)) : World(); Cat nc = New(40); nc.X = from; nc.Y = onTop ? 560 : 780; Until(nc, nw, 3, () => nc.Grounded); nc.X = from; nc.Command(whatDo, nw);
                    Act wish = nc.Act; Check(Until(nc, nw, 5, () => nc.Act == wish && nc.Goal == Goal.None && nc.X >= 56 && nc.X <= 1480), "отходит от края и делает своё: " + whatDo + " " + from);
                }
            {
                WorldState nw = World(); Cat nc = New(41); nc.X = 12; Until(nc, nw, 3, () => nc.Grounded); nc.X = 12; nc.Command("sit", nw); nw.Typing = true;
                Check(Until(nc, nw, 5, () => nc.Act == Act.Type && nc.X >= 56) && !Until(nc, nw, 2, () => nc.Act != Act.Type), "печатает целиком на экране");
                var two = new WorldState { CursorX = 700, CursorY = 780 }; two.Plats.Add(new Plat { L = 0, R = 1536, Y = 816 }); two.Plats.Add(new Plat { L = 1536, R = 3000, Y = 816 });
                nc = New(42); nc.X = 1500; Until(nc, two, 3, () => nc.Grounded); nc.X = 1500; nc.Command("sit", two); nc.Tick(1 / 60.0, two); Check(nc.Act == Act.Sit, "граница с соседним монитором — не край");
                int cut = 0, run = 0; string where = "";
                for (int seed = 60; seed < 72; seed++)
                {
                    var rnd = new Random(seed); nw = World(); nc = New(seed); nc.Hunger = 0.5; nc.Ball = new Ball { X = 500, Y = 500 }; nc.FavX = seed % 2 == 0 ? 10 : 1526;
                    for (int i = 0; i < 60 * 60 * 20; i++)
                    {
                        if (i % 1800 == 0)
                        {
                            nw = World(); if (rnd.Next(2) == 0) nw.Plats.Add(Win(1, 0, 550, 500, 780)); if (rnd.Next(2) == 0) nw.Plats.Add(Win(2, 1000, 620, 1536, 800));
                            nw.CursorX = rnd.Next(2) * 1535; nw.CursorY = rnd.Next(500, 816); if (nc.Ball != null) { nc.Ball.X = rnd.Next(2) * 1500 + 18; }
                        }
                        nw.CursorStill = i % 600 < 200 ? 0 : 9; nw.Typing = i % 5000 > 4700;
                        if (i % 7000 == 0) { nc.Moth = new Moth(i) { X = nc.X, Y = nc.Y - 200 }; }
                        if (i % 9000 == 0) { nc.Grab(); nw.CursorX = rnd.Next(2) * 1535; nc.Tick(1 / 60.0, nw); nc.Release(0, 0); }
                        if (i % 20000 == 19999) nc.Feed(new Bowl { X = rnd.Next(2) == 0 ? 60 : 1476, Y = 816 });
                        nc.Tick(1 / 60.0, nw);
                        bool half = nc.Goal == Goal.None && Array.IndexOf(calmActs, nc.Act) >= 0 && (nc.X < 49 || nc.X > 1487);
                        run = half ? run + 1 : 0; if (run > 2) { cut++; where = seed + "/" + i + " " + nc.Act + " " + nc.X.ToString("0"); }
                    }
                }
                Check(cut == 0, "4 часа у краёв экрана: ни разу не спрятался наполовину " + where);
            }

            // Разговор без Claude
            var mem = new Memory(); var mind = new Mind(mem);
            Check(mind.Simple("Иди сюда!", h).Action == "come" && mind.Simple("давай играть", h).Action == "play" && mind.Simple("пора спать", h).Action == "sleep", "понимает простые команды"); Check(mind.Simple("лови мячик", h).Action == "ball", "понимает про мячик");
            mind.Simple("меня зовут Аня", h); Check(mem.Owner == "Аня", "запоминает имя хозяина");
            mem.SetKey("secret-test"); Check(mem.GetKey() == "secret-test" && !mem.Key.Contains("secret"), "ключ хранится зашифрованным");

            // Разговор с поддельным сервером Claude
            string got = null, error; int code = 200;
            string body = "{\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"thinking\",\"thinking\":\"\"},{\"type\":\"text\",\"text\":\"{\\\"say\\\":\\\"Мяу\\\",\\\"action\\\":\\\"jump\\\",\\\"remember\\\":\\\"любит чай\\\"}\"}]}";
            var srv = new HttpListener(); srv.Prefixes.Add("http://localhost:18734/"); srv.Start();
            new Thread(delegate()
            {
                while (true)
                {
                    HttpListenerContext c; try { c = srv.GetContext(); } catch (Exception) { return; }
                    got = c.Request.Headers["anthropic-version"] + "|" + new StreamReader(c.Request.InputStream, Encoding.UTF8).ReadToEnd();
                    byte[] b = Encoding.UTF8.GetBytes(body); c.Response.StatusCode = code; c.Response.OutputStream.Write(b, 0, b.Length); c.Response.Close();
                }
            }) { IsBackground = true }.Start();
            Reply r = Mind.Ask("http://localhost:18734/", "k", mind.Request("Привет", h), out error);
            Check(r != null && r.Say == "Мяу" && r.Action == "jump" && r.Remember == "любит чай", "разбирает ответ Claude");
            Check(got.StartsWith("2026-10-21|") && got.Contains("claude-opus-5-6") && got.Contains("json_schema") && !got.Contains("temperature"), "запрос собран по документации");
            code = 401; Check(Mind.Ask("http://localhost:18734/", "k", "{}", out error) == null && error.Contains("ключ"), "неверный ключ объясняет словами");
            code = 200; body = "{\"stop_reason\":\"refusal\",\"content\":[]}"; Check(Mind.Ask("http://localhost:18734/", "k", "{}", out error) == null && error != null, "отказ не ломает кота");
            srv.Stop();
            Check(Memory.Clean("  Барсик \t  Пушистый\n") == "Барсик Пушистый", "кличка чистится от лишних пробелов");
            Check(Memory.Clean(" \r\n ") == "" && Memory.Clean(null) == "", "пустая кличка остаётся пустой и не принимается");
            Check(Memory.Clean(new string('я', 60)).Length == 24, "длинная кличка обрезается");
            var draft = new Memory(); Memory real = draft.Copy(); draft.Skin = 3; draft.Zoom = 1.4; draft.Hunger = 0.9;
            Check(!draft.SameLook(real) && real.Skin == 0, "выбор в настройках не трогает кота, пока не нажато «Применить»");
            real.TakeLook(draft); Check(draft.SameLook(real) && real.Skin == 3 && real.Zoom == 1.4 && real.Hunger != 0.9, "«Применить» переносит выбор, но не сытость");
            var talk = new Mind(new Memory()); var pet = new Cat(5);
            Check(talk.Quick("поймай хвост", pet).Action == "spin" && talk.Quick("поймай свой хвостик", pet).Action == "spin", "просьбу поймать хвост не путает с ловлей курсора");
            Check(talk.Quick("иди ко мне", pet).Action == "come" && talk.Quick("потанцуй", pet).Action == "dance", "простые команды выполняются сразу, без нейронки");
            Check(talk.Quick("почему кошки ловят мышей?", pet) == null && talk.Quick("расскажи мне про игрушки для маленьких котят", pet) == null && talk.Quick("мне грустно", pet) == null, "вопросы и рассказы достаются нейронке");
            Check(talk.Quick("тебя зовут Барсик", pet).Say.StartsWith("Барсик"), "кличка словами меняется и с нейронкой");
            Check(talk.LocalRequest("привет", pet).Contains("json_schema"), "запрос к своей нейронке собран");
            Cat tailCat = New(12); WorldState tailW = World(); var boasts = new List<string>(); Until(tailCat, tailW, 3, () => tailCat.Grounded); tailCat.Command("sit", tailW); Until(tailCat, tailW, 25, () => false); tailCat.Say = n => boasts.Add(n); tailCat.Command("spin", tailW); bool early = false; Until(tailCat, tailW, Cat.TailTime + 0.5, () => { if (boasts.Contains("owntail") && tailCat.Act == Act.Spin && tailCat.ActT < Cat.TailCaught) early = true; return tailCat.Act != Act.Spin; }); Check(boasts.FindAll(n => n == "owntail").Count == 1 && !early, "поймал хвост и один раз похвастался");
            int whirls = 0, quickBack = 0, strolls = 0; Cat idle = New(9); WorldState calmW = World(); int facing = 0; double since = 99; bool going = false, wasSpin = false;
            for (int tick = 0; tick < 30 * 3600 * 3; tick++)
            {
                calmW.CursorStill = 60; idle.Tick(1 / 30.0, calmW); if (idle.Hunger > 0.5) idle.Hunger = 0.2; if (idle.Act == Act.Spin && !wasSpin) whirls++; wasSpin = idle.Act == Act.Spin;
                bool nowGo = idle.Act == Act.Walk && idle.Goal == Goal.Wander; since += 1 / 30.0;
                if (nowGo && !going) { strolls++; if (since < 4 && idle.Face != facing) quickBack++; }
                if (nowGo) { facing = idle.Face; since = 0; } going = nowGo;
            }
            Check(whirls >= 1 && whirls <= 6, "сам гоняется за хвостом изредка: " + whirls + " за три часа"); idle.Command("sit", calmW); idle.Command("spin", calmW); Check(idle.Act == Act.Spin, "по просьбе ловит свой хвост"); Check(strolls > 50 && quickBack * 10 < strolls, "после прогулки не разворачивается сразу обратно: " + quickBack + " из " + strolls);
            Check(Memory.Days(1) == "день" && Memory.Days(3) == "дня" && Memory.Days(5) == "дней" && Memory.Days(12) == "дней" && Memory.Days(21) == "день", "дни склоняются правильно");
            // Украинский язык
            var ukMem = new Memory(); var ukMind = new Mind(ukMem); var ukCat = new Cat(6); Lang.Use("uk"); string alien = "";
            foreach (KeyValuePair<string, string> ukPair in Lang.All) if (ukPair.Value.Trim() == "" || ukPair.Value.IndexOfAny("ыэёъЫЭЁЪ".ToCharArray()) >= 0 || ukPair.Key.Contains("{0}") != ukPair.Value.Contains("{0}") || ukPair.Key.Contains("{1}") != ukPair.Value.Contains("{1}")) alien += ukPair.Key + "; ";
            Check(alien == "", "в украинском переводе нет русских букв и пропусков " + alien);
            string[] orders = { "Іди сюди!", "come", "кицю, до мене", "come", "давай пограємо", "play", "пора спати", "sleep", "злови хвіст", "spin", "принеси м’яч", "ball", "злови метелика", "moth", "хочеш їсти?", "eat", "стрибни", "jump", "погуляй", "walk", "сядь", "sit", "вмийся", "groom", "поточи кігтики", "scratch", "потанцюй", "dance", "покажи животик", "roll", "зроби масаж", "knead", "позіхни", "yawn", "почухай вушко", "itch", "потягнися", "stretch", "лізь у коробку", "box", "приляж", "cot", "лягай спати", "sleep" }; string ukLost = "";
            for (int n = 0; n < orders.Length; n += 2) { Reply got2 = ukMind.Simple(orders[n], ukCat); if (got2.Action != orders[n + 1]) ukLost += orders[n] + " → " + got2.Action + "; "; }
            Check(ukLost == "", "понимает команды по-украински " + ukLost);
            ukMind.Simple("мене звати Мар’яна", ukCat); Check(ukMem.Owner == "Мар’яна" && ukMind.Simple("запам'ятай, що я люблю чай", ukCat).Remember == "я люблю чай", "запоминает имя и слова по-украински");
            Check(ukMind.Quick("чому коти муркочуть?", ukCat) == null && ukMind.Quick("не стрибай", ukCat) == null && ukMind.Quick("іди до мене", ukCat).Action == "come", "украинские вопросы достаются нейронке, команды — сразу");
            string ukLeft = ""; string[] whys = { "hungry", "thanks", "caught", "owntail", "purr", "wake", "bored", "typing", "watch", "hello", "back", "dinner", "box", "cot", "icon", "tail", "moth", "fell", "ball", "nofood" }, asks = { "привіт", "як справи", "хто ти", "що ти знаєш", "гарний котик", "геть", "дякую", "абракадабра", "иди сюда", "поймай хвост" };
            var known = new HashSet<string>(); foreach (KeyValuePair<string, string> ukPair in Lang.All) known.Add(ukPair.Value.Replace("{0}", ", Мар’яна")); 
            for (int n = 0; n < 40; n++) foreach (string w0 in whys) { string said2 = ukMind.Remark(w0); if (!known.Contains(said2)) ukLeft += said2 + "; "; }
            for (int n = 0; n < 40; n++) foreach (string a0 in asks) { string said2 = ukMind.Simple(a0, ukCat).Say; if (said2.IndexOfAny("ыэёъЫЭЁЪ".ToCharArray()) >= 0 || said2 == "" || Lang.Knows(said2) && Lang.T(said2) != said2) ukLeft += said2 + "; "; }
            Check(ukLeft == "", "все реплики переведены " + ukLeft); Check(ukMind.LocalRequest("привіт", ukCat).Contains("українською"), "нейронку просит отвечать по-украински");
            Lang.Use("ru"); Check(ukMind.Simple("іди сюди", ukCat).Action == "come" && ukMind.Simple("дякую", ukCat).Say == "Мур, обращайся", "по-украински понимает и с русским языком, отвечает по-русски");
            var ukDraft = new Memory { Lang = "uk" }; Check(!ukDraft.SameLook(new Memory()) && js.Deserialize<Memory>(js.Serialize(ukDraft)).Lang == "uk" && js.Deserialize<Memory>("{\"Name\":\"Мурзик\"}").Lang == "", "язык сохраняется, а старая память читается");
            Console.WriteLine(bad == 0 ? "Всё в порядке" : "Ошибок: " + bad);
            return bad;
        }
    }
}
