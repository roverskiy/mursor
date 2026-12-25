using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;

namespace Kotik
{
    /// <summary>Всё, что кот помнит между запусками. Лежит в папке пользователя, а если рядом с программой есть mursor.json — то в нём.</summary>
    public sealed class Memory
    {
        public Memory Copy() { return (Memory)MemberwiseClone(); }
        /// <summary>То, что выбирают в окне настроек (кроме клички).</summary>
        public void TakeLook(Memory m) { Skin = m.Skin; Collar = m.Collar; Hat = m.Hat; Zoom = m.Zoom; Volume = m.Volume; Taps = m.Taps; Cot = m.Cot; Watch = m.Watch; Nudge = m.Nudge; Moths = m.Moths; }
        public bool SameLook(Memory m) { return Skin == m.Skin && Collar == m.Collar && Hat == m.Hat && Zoom == m.Zoom && Volume == m.Volume && Taps == m.Taps && Cot == m.Cot && Watch == m.Watch && Nudge == m.Nudge && Moths == m.Moths; }

        /// <summary>Кличка без лишних пробелов и не длиннее 24 знаков.</summary>
        public static string Clean(string s)
        {
            s = System.Text.RegularExpressions.Regex.Replace(s ?? "", @"[\s\p{C}]+", " ").Trim();
            return s.Length > 24 ? s.Substring(0, 24).Trim() : s;
        }
        public static string Days(int n) { int a = n % 100, b = n % 10; return a > 10 && a < 20 || b == 0 || b > 4 ? "дней" : b == 1 ? "день" : "дня"; }

        public string Name = "Мурзик", Owner = "", Model = "claude-opus-5-6", Key = "";
        public int Skin = 0, Meals = 0, Collar = 0;
        public double Volume = 0.5, Zoom = 1, Hunger = 0.35, Energy = 0.8, Fun = 0.5, Love = 0.5;
        public bool Moths = true, Hat = true, Watch = true, Taps = true, Nudge = true, Cot = true, Hidden = false;
        public DateTime Seen = DateTime.MinValue, Born = DateTime.UtcNow;
        public double CrateX = -1, FavX = -1; // где стоит коробка и где любит спать
        public int[] Meal = new int[24]; public DateTime Fed = DateTime.MinValue; // в какие часы кормят
        public List<string> Facts = new List<string>();

        /// <summary>Общее место памяти: переживает обновление и переустановку.</summary>
        public static string Shared { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Mursor\mursor.json"); } }
        static string place;
        /// <summary>Где лежит нейронка: рядом с программой, если там же и память, иначе в папке пользователя.</summary>
        public static string BrainHome { get { return File == Shared ? SharedBrain : Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "brain"); } }
        public static string SharedBrain { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Mursor\brain"); } }
        static string File
        {
            get
            {
                if (place != null) return place;
                string near = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "mursor.json"), old = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "kotik.json");
                try { if (!System.IO.File.Exists(near) && System.IO.File.Exists(old)) System.IO.File.Move(old, near); } catch (Exception) { if (System.IO.File.Exists(old)) return place = old; }
                return place = System.IO.File.Exists(near) ? near : Shared;
            }
        }

        public static Memory Load()
        {
            try { return new JavaScriptSerializer().Deserialize<Memory>(System.IO.File.ReadAllText(File)) ?? new Memory(); }
            catch (FileNotFoundException) { return new Memory(); }
            catch (DirectoryNotFoundException) { return new Memory(); }
            catch (Exception)
            {
                try { System.IO.File.Copy(File, File + ".bad", true); } catch (Exception) { }
                return new Memory();
            }
        }

        public void Save()
        {
            try
            {
                Seen = DateTime.UtcNow;
                Directory.CreateDirectory(Path.GetDirectoryName(File)); string tmp = File + ".tmp";
                System.IO.File.WriteAllText(tmp, new JavaScriptSerializer().Serialize(this), Encoding.UTF8);
                if (System.IO.File.Exists(File)) System.IO.File.Replace(tmp, File, null); else System.IO.File.Move(tmp, File);
            }
            catch (Exception) { }
        }

        /// <summary>Ключ шифруется средствами Windows: прочитать его может только этот пользователь на этом компьютере.</summary>
        public void SetKey(string key) { Key = key == "" ? "" : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key), null, DataProtectionScope.CurrentUser)); }

        public string GetKey()
        {
            try { if (Key != "") return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(Key), null, DataProtectionScope.CurrentUser)); }
            catch (Exception) { }
            return Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") ?? "";
        }

        /// <summary>Запоминает час кормления. Старые привычки понемногу забываются.</summary>
        public void Ate(DateTime now)
        {
            if (Meal == null || Meal.Length != 24) Meal = new int[24];
            if (++Meal[now.Hour] > 12) for (int i = 0; i < 24; i++) Meal[i] /= 2;
            Fed = now.ToUniversalTime();
        }
        /// <summary>В этот час обычно кормят, а сегодня ещё не кормили.</summary>
        public bool Dinner(DateTime now) { return Meal != null && Meal.Length == 24 && Meal[now.Hour] >= 2 && (now.ToUniversalTime() - Fed.ToUniversalTime()).TotalHours > 3; }

        /// <summary>С 20 декабря по 10 января кот ходит в новогоднем колпаке.</summary>
        public static bool Holidays(DateTime d) { return d.Month == 12 && d.Day >= 20 || d.Month == 1 && d.Day <= 10; }

        public void Remember(string fact)
        {
            fact = (fact ?? "").Trim();
            if (fact == "" || Facts.Contains(fact)) return;
            Facts.Add(fact.Length > 200 ? fact.Substring(0, 200) : fact);
            if (Facts.Count > 40) Facts.RemoveAt(0);
        }
    }

    public sealed class Reply { public string Say = "", Action = "none", Remember = ""; }

    /// <summary>Разговоры: простые слова кот понимает сам, а с ключом за него думает Claude.</summary>
    public sealed class Mind
    {
        public static readonly string[] Actions = { "none", "come", "play", "sleep", "eat", "jump", "walk", "sit", "groom", "stretch", "scratch", "yawn", "loaf", "hang", "roll", "knead", "itch", "spin", "dance", "ball", "box", "moth", "cot", "icon" };
        readonly Memory mem;
        readonly Random rnd = new Random();
        readonly List<string[]> history = new List<string[]>();

        public Mind(Memory m) { mem = m; }

        string Any(params string[] s) { return s[rnd.Next(s.Length)]; }

        /// <summary>Реплики по поводу. Пустая строка — промолчать.</summary>
        public string Remark(string why)
        {
            string who = mem.Owner == "" ? "" : ", " + mem.Owner;
            switch (why)
            {
                case "hungry": return Any("Мяу! Покорми меня" + who + "!", "Миска пустая. Я проверял. Дважды.", "Кушать хочу… мяу?", "Я сейчас упаду от голода. Вот прямо тут.");
                case "thanks": return Any("Мур! Вкусно было.", "Спасибо" + who + "! Мррр.", "А добавка будет?");
                case "caught": return Any("Поймал!", "Ага! Попалась, стрелка!", "Моё!");
                case "owntail": return Any("Поймал!", "Ага, попался, хвостик!", "Мой хвост. Никому не отдам.");
                case "purr": return Any("Мррр…", "Мур-мур", "Ещё вот тут, за ушком", "Мрррр ♥");
                case "wake": return Any("Мяу… Доброе утро", "Выспался!", "Мне снилась рыба");
                case "bored": return Any("Скучно! Поиграй со мной" + who, "Пошевели стрелкой, а?", "Мяу! Обрати внимание на кота");
                case "typing": return Any("Тук-тук-тук", "Помогаю печатать!", "Работаем" + who);
                case "watch": return Any("О, кино! Подвинься", "Что смотрим?", "Я тоже хочу посмотреть", "Мур. Только не переключай");
                case "hello": return Any("Мяу! Я тут", "Привет" + who + "!", "О, ты снова тут!");
                case "back": return DateTime.Now.Hour < 5 || DateTime.Now.Hour > 11 ? Any("Мяу! Где ты пропадаешь" + who + "?", "Наконец-то! Я скучал", "О, хозяйские руки вернулись!", "Мяу! А я тут всё охранял") : Any("Доброе утро" + who + "!", "Мяу! Утро. Завтрак?", "Наконец-то! Я скучал");
                case "dinner": return Any("Я время знаю: пора кушать!", "В этот час меня обычно кормят. Намекаю", "Мяу! Обед по расписанию");
                case "box": return Any("Моя коробка!", "Влез — значит, моё", "Меня тут нет");
                case "cot": return Any("Моя лежаночка ♥", "Мягко… мррр", "Чур, это моё место");
                case "icon": return Any("Оно само качается!", "Я ничего не нажимал!", "Какая интересная штука");
                case "tail": return Any("Хвост не трогать!", "Фыр! Только не хвост", "Мряв!");
                case "moth": return Any("Апчхи!", "Ап… апчхи!");
                case "fell": return Any("Эй! Я там стоял!", "Мяв! Куда делось окно?!", "Так и задумано.");
                case "ball": return Any("Фух! Загонял", "Клубок повержен!", "Ещё! Но потом");
                case "nofood": return Any("Уже ем!", "Миска ещё полная");
            }
            return "";
        }

        static bool Has(string s, string pattern) { return Regex.IsMatch(s, pattern, RegexOptions.IgnoreCase); }

        public Reply Simple(string text, Cat cat)
        {
            var r = new Reply();
            Match m = Regex.Match(text, @"меня зовут\s+([\p{L}\-]+)", RegexOptions.IgnoreCase);
            if (m.Success) { mem.Owner = m.Groups[1].Value; r.Say = "Мяу, " + mem.Owner + "! Запомнил."; return r; }
            m = Regex.Match(text, @"(?:тебя зовут|тво[её] имя)\s+([\p{L}\-]+)", RegexOptions.IgnoreCase);
            if (m.Success) { mem.Name = m.Groups[1].Value; r.Say = mem.Name + "? Мне нравится!"; return r; }
            m = Regex.Match(text, @"^\s*запомни[,:]?\s+(?:что\s+)?(.+)$", RegexOptions.IgnoreCase);
            if (m.Success) { r.Remember = m.Groups[1].Value; r.Say = "Мур. Запомнил!"; return r; }

            if (Has(text, "помнишь|что ты знаешь")) r.Say = mem.Facts.Count == 0 ? "Пока ничего. Скажи «запомни…»" : "Помню: " + string.Join("; ", mem.Facts.GetRange(Math.Max(0, mem.Facts.Count - 3), Math.Min(3, mem.Facts.Count)).ToArray());
            else if (Has(text, "как тебя зовут|кто ты")) r.Say = "Я " + mem.Name + ". Я тут живу.";
            else if (Has(text, "как (ты|дела)|настроени|голод")) r.Say = Mood(cat);
            else if (Has(text, "хвост|покрути|кружи")) { r.Action = "spin"; r.Say = "Сейчас я его поймаю!"; }
            else if (Has(text, "сюда|ко мне|иди к|кис")) { r.Say = Any("Бегу!", "Мяу? Иду"); r.Action = "come"; }
            else if (Has(text, "лежанк|полежи|отдохни|приляг")) { r.Say = Any("Моя лежаночка!", "Мур. Пойду прилягу"); r.Action = "cot"; }
            else if (Has(text, "значк|значок|иконк")) { r.Say = Any("Сейчас потрогаю лапкой!", "Они сами качаются. Честно"); r.Action = "icon"; }
            else if (Has(text, "короб")) { r.Say = Any("Коробка? Где?!", "Уже лезу!"); r.Action = "box"; }
            else if (Has(text, "бабоч")) { r.Say = Any("Где бабочка?", "Ловлю!"); r.Action = "moth"; }
            else if (Has(text, "мяч|клуб(ок|к)|апорт")) { r.Say = Any("Клубок! Где клубок?", "Бросай!"); r.Action = "ball"; }
            else if (Has(text, "игра|лови|поймай|мыш")) { r.Say = Any("Сейчас поймаю!", "Стрелка, берегись!"); r.Action = "play"; }
            else if (Has(text, @"\bсп(и|ите|ать)\b|спокойной|баю")) { r.Say = Any("Хррр…", "Разбуди к ужину"); r.Action = "sleep"; }
            else if (Has(text, "ку(ш|с)а|есть хо|корм|рыб|молок|вкусн")) { r.Say = cat.Hunger > 0.4 ? "Да! Да! Насыпь в миску!" : "Я сыт, но от вкусного не откажусь"; r.Action = "eat"; }
            else if (Has(text, "прыг")) { r.Say = "Хоп!"; r.Action = "jump"; }
            else if (Has(text, "гуля|походи|побегай")) { r.Say = "Пойду осмотрюсь"; r.Action = "walk"; }
            else if (Has(text, "сиди|сидеть|стой|подожди")) { r.Say = "Сижу."; r.Action = "sit"; }
            else if (Has(text, "умой|помой")) { r.Action = "groom"; r.Say = "И так красивый"; }
            else if (Has(text, "ког(т|от)|точи|цап")) { r.Action = "scratch"; r.Say = Any("Коготки должны быть острыми", "Шкряб-шкряб!"); }
            else if (Has(text, "танц|пляш")) { r.Action = "dance"; r.Say = Any("Музыку погромче!", "Оп-оп!"); }
            else if (Has(text, "пуз|живот|валя|перевер")) { r.Action = "roll"; r.Say = Any("Только чур не щекотать", "Мррр, чеши"); }
            else if (Has(text, "буханк|булк|хлеб")) { r.Action = "loaf"; r.Say = "Я — буханка"; }
            else if (Has(text, "меси|мять|массаж")) { r.Action = "knead"; r.Say = "Мну-мну-мну"; }
            else if (Has(text, "зевн")) { r.Action = "yawn"; r.Say = "Уааа…"; }
            else if (Has(text, "почеши")) { r.Action = "itch"; r.Say = "Чух-чух-чух"; }
            else if (Has(text, "свес|повиси")) { r.Action = "hang"; r.Say = "Лапки вниз"; }
            else if (Has(text, "потян")) { r.Action = "stretch"; r.Say = "Ммм-яу"; }
            else if (Has(text, "привет|здравст|здоров|доброе|хай")) r.Say = Remark("hello");
            else if (Has(text, "хорош|молод|умн|красав|люблю|милый")) { r.Say = Any("Мррр ♥", "Я знаю. Но говори ещё"); cat.Love = Math.Min(1, cat.Love + 0.08); }
            else if (Has(text, "плох|дурак|уйди|брысь")) { r.Say = "Фыр. Обиделся."; r.Action = "walk"; cat.Love = Math.Max(0, cat.Love - 0.08); }
            else if (Has(text, "спасибо")) r.Say = "Мур, обращайся";
            else r.Say = Any("Мяу?", "*наклоняет голову*", "Мррр. Не понял, но звучит вкусно", "Мяу-мяу. Попробуй: «иди сюда», «играть», «спать»");
            return r;
        }

        public string Mood(Cat c)
        {
            if (c.Hunger > 0.65) return "Голодный я! Покорми.";
            if (c.Energy < 0.3) return "Сонный. Мяу-у-у…";
            if (c.Fun < 0.3) return "Скучновато. Поиграем?";
            if (c.Love < 0.3) return "Погладь меня, а?";
            return "Мур! Сытый, бодрый, красивый.";
        }

        // ---------- Claude ----------

        string Prompt()
        {
            var s = new StringBuilder();
            s.Append("Ты — " + mem.Name + ", домашний кот, который живёт на рабочем столе компьютера: ходит по верхним краям окон, ловит курсор, спит и ест из миски. ");
            s.Append("Ты настоящий кот с характером: ласковый, любопытный, немного нахальный. Отвечай по-русски от лица кота, одной-двумя короткими фразами до 160 знаков, потому что они появляются в облачке над головой. ");
            s.Append("На настоящие вопросы отвечай правильно и по делу, но по-кошачьи. Содержимого экрана, окон и файлов ты не видишь; если спросят о них, честно скажи. ");
            s.Append("В поле action выбери действие, если оно подходит к разговору, иначе none: come — подойти, play — ловить курсор, sleep — спать, eat — идти к миске или просить еду, jump — прыгнуть, walk — гулять, sit — сидеть, groom — умываться, stretch — потянуться, scratch — поточить когти, yawn — зевнуть, loaf — лечь буханкой, hang — свесить лапы с окна, roll — валяться пузом вверх, knead — месить лапками, itch — почесать ухо, spin — ловить свой хвост, dance — танцевать, ball — гонять клубок, box — залезть в коробку, moth — ловить бабочку, cot — полежать в своей лежанке, icon — потрогать лапой значки на панели задач. ");
            s.Append("В remember запиши короткий факт о хозяине, если узнал что-то, что стоит помнить долго, иначе пустую строку.");
            if (mem.Owner != "") s.Append("\nХозяина зовут " + mem.Owner + ".");
            if (mem.Facts.Count > 0) s.Append("\nТы помнишь:\n- " + string.Join("\n- ", mem.Facts.ToArray()));
            return s.ToString();
        }

        static string Level(double v) { return v < 0.25 ? "очень мало" : v < 0.5 ? "мало" : v < 0.75 ? "средне" : "много"; }

        /// <summary>Собирает запрос. Вызывать из основного потока.</summary>
        public string Request(string text, Cat c)
        {
            var msgs = new List<object>();
            foreach (string[] h in history) msgs.Add(new Dictionary<string, object> { { "role", h[0] }, { "content", h[1] } });
            string state = "[Твоё состояние: голод — " + Level(c.Hunger) + ", силы — " + Level(c.Energy) + ", веселье — " + Level(c.Fun) + ", ласка — " + Level(c.Love) +
                (c.Act == Act.Watch ? "; сидишь рядом с хозяином и вместе смотрите видео, какое — не знаешь" : "") + "; миска " + (c.Bowl == null ? "пустая" : "полная") + "; сейчас " + DateTime.Now.ToString("HH:mm") + "]\n";
            msgs.Add(new Dictionary<string, object> { { "role", "user" }, { "content", state + text } });
            var str = new Dictionary<string, object> { { "type", "string" } };
            var schema = new Dictionary<string, object>
            {
                { "type", "object" }, { "additionalProperties", false }, { "required", new[] { "say", "action", "remember" } },
                { "properties", new Dictionary<string, object> { { "say", str }, { "action", new Dictionary<string, object> { { "type", "string" }, { "enum", Actions } } }, { "remember", str } } }
            };
            var body = new Dictionary<string, object>
            {
                { "model", mem.Model }, { "max_tokens", 4000 }, { "system", Prompt() }, { "messages", msgs },
                { "output_config", new Dictionary<string, object> { { "effort", "low" }, { "format", new Dictionary<string, object> { { "type", "json_schema" }, { "schema", schema } } } } }
            };
            // У Haiku запасной модели на стороне сервера нет.
            if (!mem.Model.Contains("haiku")) body["fallbacks"] = "default";
            return new JavaScriptSerializer().Serialize(body);
        }

        /// <summary>Простые слова поняты без нейронки.</summary>
        public static bool Personal(string text) { return Has(text, @"меня зовут\s|тебя зовут\s+\p{L}|тво[её] имя\s+\p{L}|^\s*запомни|что ты (обо мне )?(помнишь|знаешь)"); }

        /// <summary>Короткая понятная команда выполняется сразу, без нейронки.</summary>
        public Reply Quick(string text, Cat c)
        {
            if (Personal(text)) return Simple(text, c);
            if (text.Contains("?") || text.Trim().Split(' ').Length > 4 || Has(text, "^\\s*(не|как|что|кто|где|почему|зачем|когда)\\b")) return null;
            double love = c.Love; Reply r = Simple(text, c); if (r.Action != "none") return r; c.Love = love; return null;
        }

        /// <summary>Запрос к своей нейронке: он короче, потому что она маленькая.</summary>
        public string LocalRequest(string text, Cat c)
        {
            var s = new StringBuilder("Ты — " + mem.Name + ", домашний кот. Ты живёшь на экране компьютера: ходишь по окнам, ловишь курсор, спишь в лежанке, ешь из миски. Характер ласковый, любопытный, немного нахальный. ");
            s.Append("Говори по-русски, о себе в мужском роде, к хозяину на «ты». Отвечай прямо на слова хозяина одной или двумя короткими простыми фразами. Если спросили о чём-то из жизни или школы, первая фраза — точный правильный ответ без шуток. На «почему» коротко объясни причину. Просят совет — предложи что-нибудь определённое. О хозяине не выдумывай. Хозяин — человек, корма для кошек ему не предлагай. Экран, окна и файлы ты не видишь. ");
            s.Append("Ответ — JSON. say — твои слова. action — действие, только если хозяин о нём попросил или оно прямо подходит, иначе none: come подойти, play ловить курсор, sleep спать, eat есть, jump прыгнуть, walk гулять, sit сидеть, groom умываться, stretch потянуться, scratch точить когти, yawn зевнуть, loaf лечь, roll валяться, knead месить лапками, itch чесаться, spin ловить хвост, dance танцевать, ball играть с клубком, box залезть в коробку, moth ловить бабочку, cot лечь в лежанку, icon трогать значки, hang свесить лапы.");
            if (mem.Owner != "") s.Append("\nХозяина зовут " + mem.Owner + ".");
            if (mem.Facts.Count > 0) s.Append("\nТы помнишь о хозяине: " + string.Join("; ", mem.Facts.GetRange(Math.Max(0, mem.Facts.Count - 12), Math.Min(12, mem.Facts.Count)).ToArray()) + ".");
            s.Append("\nСейчас " + DateTime.Now.ToString("HH:mm") + ". " + (c.Hunger > 0.65 ? "Ты голодный. " : "Ты сыт. ") + (c.Energy < 0.3 ? "Ты сонный. " : "") + (c.Fun < 0.3 ? "Тебе скучно. " : "") + (c.Act == Act.Watch ? "Ты смотришь видео вместе с хозяином." : ""));
            var msgs = new List<object> { new Dictionary<string, object> { { "role", "system" }, { "content", s.ToString() } } };
            // Несколько образцов: маленькая модель лучше понимает манеру на примерах
            string[] show = { "сколько будет шесть плюс три?", "Девять. Я считал по рыбкам!", "none", "у меня плохое настроение", "Иди сюда, посижу рядом и помурчу. Что случилось?", "come", "какая самая большая планета?", "Юпитер. На нём поместилось бы очень много лежанок.", "none", "почему идёт дождь?", "Вода испаряется, собирается в тучи и капает вниз. Мокрые лапы — фу!", "none", "ты хороший", "Мур! Я знаю, но говори ещё.", "none" };
            for (int i = 0; i < show.Length; i += 3) { msgs.Add(new Dictionary<string, object> { { "role", "user" }, { "content", show[i] } }); msgs.Add(new Dictionary<string, object> { { "role", "assistant" }, { "content", new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "say", show[i + 1] }, { "action", show[i + 2] } }) } }); }
            foreach (string[] h in history.GetRange(Math.Max(0, history.Count - 8), Math.Min(8, history.Count))) msgs.Add(new Dictionary<string, object> { { "role", h[0] }, { "content", h[0] == "user" ? h[1] : new JavaScriptSerializer().Serialize(new Dictionary<string, object> { { "say", h[1] }, { "action", "none" } }) } });
            msgs.Add(new Dictionary<string, object> { { "role", "user" }, { "content", text } });
            var schema = new Dictionary<string, object>
            {
                { "type", "object" }, { "additionalProperties", false }, { "required", new[] { "say", "action" } },
                { "properties", new Dictionary<string, object> { { "say", new Dictionary<string, object> { { "type", "string" }, { "maxLength", 220 } } }, { "action", new Dictionary<string, object> { { "type", "string" }, { "enum", Actions } } } } }
            };
            return new JavaScriptSerializer().Serialize(new Dictionary<string, object>
            {
                { "messages", msgs }, { "max_tokens", 300 }, { "temperature", 0.5 }, { "top_p", 0.9 }, { "chat_template_kwargs", new Dictionary<string, object> { { "enable_thinking", false } } },
                { "response_format", new Dictionary<string, object> { { "type", "json_schema" }, { "json_schema", new Dictionary<string, object> { { "name", "reply" }, { "schema", schema } } } } }
            });
        }

        /// <summary>Отправляет запрос и ждёт ответ. Вызывать из фонового потока. При неудаче error — причина для человека.</summary>
        public static Reply Ask(string url, string key, string body, out string error)
        {
            error = null;
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var q = (HttpWebRequest)WebRequest.Create(url);
                q.Method = "POST"; q.ContentType = "application/json"; q.Timeout = q.ReadWriteTimeout = 60000;
                q.Headers["x-api-key"] = key;
                q.Headers["anthropic-version"] = "2026-10-21";
                if (body.Contains("\"fallbacks\":")) q.Headers["anthropic-beta"] = "server-side-fallback-2026-07-01";
                byte[] data = Encoding.UTF8.GetBytes(body);
                using (Stream s = q.GetRequestStream()) s.Write(data, 0, data.Length);
                using (WebResponse a = q.GetResponse())
                using (var rd = new StreamReader(a.GetResponseStream(), Encoding.UTF8))
                    return Parse(rd.ReadToEnd(), out error);
            }
            catch (WebException e)
            {
                var h = e.Response as HttpWebResponse;
                if (h == null) { error = "нет связи с Claude"; return null; }
                int code = (int)h.StatusCode; string text = "";
                try { using (var rd = new StreamReader(h.GetResponseStream(), Encoding.UTF8)) text = rd.ReadToEnd(); } catch (Exception) { }
                error = code == 401 ? "ключ Claude не подошёл" : text.Contains("credit balance") ? "на счёте Claude API кончились деньги" :
                    code == 429 ? "слишком много вопросов подряд" : code == 404 ? "такой модели нет" : code >= 500 ? "Claude сейчас перегружен" : "Claude ответил ошибкой " + code;
                return null;
            }
            catch (Exception) { error = "не разобрал ответ Claude"; return null; }
        }

        public static Reply Parse(string json, out string error)
        {
            error = null;
            var js = new JavaScriptSerializer();
            var o = (Dictionary<string, object>)js.DeserializeObject(json);
            object stop; o.TryGetValue("stop_reason", out stop);
            if ((string)stop != "end_turn") { error = (string)stop == "refusal" ? "Claude не стал на это отвечать" : "Claude не договорил"; return null; }
            var text = new StringBuilder();
            foreach (object b in (IEnumerable)o["content"])
            {
                var d = (Dictionary<string, object>)b;
                if ((string)d["type"] == "text") text.Append((string)d["text"]);
            }
            var r = (Dictionary<string, object>)js.DeserializeObject(text.ToString());
            var reply = new Reply { Say = (string)r["say"], Action = (string)r["action"], Remember = (string)r["remember"] };
            if (Array.IndexOf(Actions, reply.Action) < 0) reply.Action = "none";
            return reply;
        }

        public void Keep(string said, string answered)
        {
            history.Add(new[] { "user", said });
            history.Add(new[] { "assistant", answered });
            while (history.Count > 24) history.RemoveRange(0, 2);
        }
    }
}
