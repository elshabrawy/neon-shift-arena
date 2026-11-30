using System;
using System.Collections.Generic;
using UnityEngine;

namespace NeonShift.Client
{
    public enum Language { English, Arabic }

    /// <summary>English + Arabic only. Arabic is rendered right-to-left with Unity's advanced (HarfBuzz) text shaping.</summary>
    public static class Loc
    {
        const string PrefKey = "ns.lang";
        public static event Action Changed;

        public static Language Current { get; private set; } =
            PlayerPrefs.HasKey(PrefKey) ? (Language)PlayerPrefs.GetInt(PrefKey)
            : Application.systemLanguage == SystemLanguage.Arabic ? Language.Arabic : Language.English;

        public static bool IsRtl => Current == Language.Arabic;
        public static string Code => IsRtl ? "ar" : "en";

        public static void Set(Language l)
        {
            Current = l; PlayerPrefs.SetInt(PrefKey, (int)l); PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static void Toggle() => Set(Current == Language.English ? Language.Arabic : Language.English);

        public static string T(string key) =>
            (Current == Language.Arabic ? Ar : En).TryGetValue(key, out var s) ? s : key;

        public static string F(string key, params object[] args) => string.Format(T(key), args);

        static readonly Dictionary<string, string> En = new Dictionary<string, string>
        {
            ["tap"] = "TAP TO START",
            ["play"] = "VS AI", ["online"] = "ONLINE 1V1", ["campaign"] = "CAMPAIGN", ["daily"] = "DAILY PUZZLE",
            ["tutorial"] = "TUTORIAL", ["settings"] = "SETTINGS", ["how"] = "HOW TO PLAY",
            ["lang"] = "العربية",
            ["easy"] = "EASY", ["normal"] = "NORMAL", ["hard"] = "HARD",
            ["you"] = "YOU", ["heat"] = "HEAT", ["rival"] = "RIVAL",
            ["od"] = "OVERDRIVE", ["shield"] = "SHIELD", ["emote"] = "SPLASH", ["hint"] = "HINT",
            ["again"] = "PLAY AGAIN", ["menu"] = "MENU", ["back"] = "BACK", ["next"] = "NEXT LEVEL", ["retry"] = "RETRY",
            ["replay"] = "WATCH BEST MOMENT", ["bestMoment"] = "BEST MOMENT", ["saved"] = "Saved to {0}",
            ["howText"] =
                "Tap a column to <b>drop</b> the next light-block.\n\n" +
                "Fill a full row in any direction:\n" +
                "• <b><color=#ffe23d>One colour</color></b> → Chroma Burst\n" +
                "• <b><color=#ff3df2>Red + Green + Blue</color></b> → Prism Burst (also clears grey junk)\n\n" +
                "<b>Rotate the view</b>: the colours you see are <b>painted onto your rival's bottom layer</b>. The small grids above the arrows preview your paint.\n\n" +
                "Special blocks: <b>Prism</b> = any colour · <b>Bomb</b> blasts its neighbours · <b>Ice</b> needs two clears · <b>Mirror</b> copies the colour below.\n\n" +
                "Clears <b>on the beat</b> score ×2. Fill HEAT → <b>OVERDRIVE</b>. The last 15 s are <b>SUDDEN DEATH</b>.\n" +
                "Fill your board to the top or run out of time and you lose.",
            ["chroma"] = "CHROMA BURST", ["prism"] = "PRISM BURST", ["onBeat"] = "ON BEAT", ["boom"] = "BOOM",
            ["cooling"] = "LENS COOLING", ["shift"] = "LENS SHIFT → PAINT",
            ["blocked"] = "SHIELD BLOCKED", ["fog"] = "FOG!", ["forced"] = "FORCED SHIFT!",
            ["painted"] = "PAINTED", ["paintCombo"] = "PAINT COMBO +{0}", ["overdrive"] = "OVERDRIVE!!", ["shieldUp"] = "SHIELD UP",
            ["sudden"] = "SUDDEN DEATH", ["danger"] = "DANGER!", ["full"] = "BOARD FULL",
            ["win"] = "YOU WIN", ["lose"] = "GAME OVER", ["levelClear"] = "LEVEL CLEAR", ["failed"] = "TRY AGAIN",
            ["goal"] = "ROWS {0}/{1}   DROPS {2}/{3}",
            ["ready"] = "READY… GO!",
            ["theme"] = "THEME", ["themeNeon"] = "NEON", ["themeRamadan"] = "RAMADAN NIGHTS",
            ["colorBlind"] = "SHAPES ON BLOCKS", ["voice"] = "ANNOUNCER", ["on"] = "ON", ["off"] = "OFF",
            ["signature"] = "YOUR SIGNATURE COLOUR",
            ["w_mono"] = "RED WORLD · BASICS", ["w_prism"] = "YELLOW WORLD · PRISM", ["w_ice"] = "CYAN WORLD · ICE",
            ["w_bomb"] = "MAGENTA WORLD · BOMBS", ["w_mirror"] = "BLUE WORLD · MIRRORS", ["w_white"] = "WHITE WORLD · STATIC",
            ["hint_mono"] = "Fill each gap with the matching colour.",
            ["hint_prism"] = "Two-colour rows need the third colour — or a Prism.",
            ["hint_ice"] = "Ice blocks survive the first clear.",
            ["hint_bomb"] = "Bombs blast every neighbour when their row clears.",
            ["hint_mirror"] = "A Mirror copies the colour of the block it lands on.",
            ["hint_white"] = "Grey junk only clears in a red + green + blue row.",
            ["hint_daily"] = "Same puzzle for everyone today. Fewest drops wins.",
            ["dailyInfo"] = "TODAY'S BEST: {0} DROPS   STREAK: {1} DAYS",
            ["dailyNone"] = "NOT SOLVED YET   STREAK: {0} DAYS",
            ["tut_drop"] = "Tap any column to DROP the glowing block.",
            ["tut_row"] = "Drop the red block into the gap to complete the row!",
            ["tut_rotate"] = "Swipe or press an arrow to ROTATE the view.\nIn battles, your view PAINTS your rival's board!",
            ["tut_prism"] = "Red + Green + Blue in one row = PRISM BURST!",
            ["tut_done"] = "You're ready. Go win!",
            ["searching"] = "FINDING A RIVAL…", ["server"] = "SERVER", ["connect"] = "FIND MATCH", ["cancel"] = "CANCEL",
            ["disconnected"] = "RIVAL DISCONNECTED", ["noServer"] = "CAN'T REACH SERVER",
            ["stars"] = "★ {0}",
            ["leaderboard"] = "LEADERBOARD", ["todayBoard"] = "TODAY'S PUZZLE", ["winsBoard"] = "ONLINE WINS", ["world"] = "WORLD", ["myCountry"] = "MY COUNTRY",
            ["name"] = "YOUR NAME", ["loading"] = "LOADING…", ["noEntries"] = "NO ENTRIES YET — BE THE FIRST!", ["dropsUnit"] = "DROPS", ["winsUnit"] = "WINS", ["submitted"] = "SCORE SUBMITTED", ["vsName"] = "VS {0}",
            ["haptics"] = "VIBRATION", ["themeSunset"] = "SUNSET", ["themeEmerald"] = "EMERALD", ["locked"] = "LOCKED · LEVEL {0}",
            ["lvl"] = "LEVEL {0}   {1}/{2} XP", ["xpGain"] = "+{0} XP", ["levelUp"] = "LEVEL UP!  {0}", ["unlockedTheme"] = "NEW THEME UNLOCKED: {0}",
            ["dailyReward"] = "DAILY REWARD +{0} XP  ·  DAY {1}", ["eventBanner"] = "RAMADAN EVENT · DOUBLE XP",
            ["share"] = "SHARE", ["copied"] = "COPIED — PASTE IT ANYWHERE", ["doubleXp"] = "WATCH AD: DOUBLE XP",
            ["rankedBoard"] = "RANKED", ["ratingUnit"] = "PTS", ["ratingInfo"] = "RANK: {0}  ·  {1} PTS", ["ratingDelta"] = "{0} PTS  ({1})",
            ["tier0"] = "BRONZE", ["tier1"] = "SILVER", ["tier2"] = "GOLD", ["tier3"] = "PLATINUM", ["tier4"] = "DIAMOND", ["tier5"] = "NEON",
            ["createRoom"] = "PLAY A FRIEND", ["joinRoom"] = "JOIN WITH CODE", ["roomCode"] = "ROOM CODE {0} — SEND IT TO YOUR FRIEND",
            ["roomNotFound"] = "ROOM NOT FOUND", ["shareCode"] = "SEND CODE", ["practiceRival"] = "PRACTICE RIVAL", ["noRivalFound"] = "NO ONE ONLINE — PRACTICE MATCH",
            ["shareDaily"] = "Neon Shift Daily {0}\n{1} solved in {2} drops · streak {3} 🔥\nCan you beat me?",
            ["shareMatch"] = "I scored {0} in Neon Shift: Arena {1}\nThink you can beat me?",
            ["shareLevel"] = "I cleared level {0} in Neon Shift: Arena {1}",
            ["shareRoom"] = "Play me in Neon Shift: Arena! ONLINE 1V1 → JOIN WITH CODE → {0}",
        };

        static readonly Dictionary<string, string> Ar = new Dictionary<string, string>
        {
            ["tap"] = "اضغط للبدء",
            ["play"] = "ضد الذكاء الاصطناعي", ["online"] = "مباراة أونلاين", ["campaign"] = "الحملة", ["daily"] = "لغز اليوم",
            ["tutorial"] = "التدريب", ["settings"] = "الإعدادات", ["how"] = "طريقة اللعب",
            ["lang"] = "English",
            ["easy"] = "سهل", ["normal"] = "متوسط", ["hard"] = "صعب",
            ["you"] = "أنت", ["heat"] = "الطاقة", ["rival"] = "المنافس",
            ["od"] = "الشحن الأقصى", ["shield"] = "درع", ["emote"] = "رشّة", ["hint"] = "تلميح",
            ["again"] = "العب مرة أخرى", ["menu"] = "القائمة", ["back"] = "رجوع", ["next"] = "المرحلة التالية", ["retry"] = "إعادة",
            ["replay"] = "شاهد أفضل لحظة", ["bestMoment"] = "أفضل لحظة", ["saved"] = "تم الحفظ في {0}",
            ["howText"] =
                "اضغط على عمود <b>لإسقاط</b> المكعب الضوئي التالي.\n\n" +
                "املأ صفًا كاملًا في أي اتجاه:\n" +
                "• <b><color=#ffe23d>لون واحد</color></b> ← انفجار لوني\n" +
                "• <b><color=#ff3df2>أحمر + أخضر + أزرق</color></b> ← انفجار المنشور (يمسح المكعبات الرمادية أيضًا)\n\n" +
                "<b>دوّر زاوية الرؤية</b>: الألوان التي تراها <b>تُلوِّن الطبقة السفلى لمنافسك</b>. الشبكات الصغيرة فوق الأسهم تعرض التلوين مسبقًا.\n\n" +
                "مكعبات خاصة: <b>المنشور</b> = أي لون · <b>القنبلة</b> تفجّر ما حولها · <b>الجليد</b> يحتاج مسحين · <b>المرآة</b> تنسخ لون ما تحتها.\n\n" +
                "المسح <b>مع الإيقاع</b> يضاعف النقاط ×2. املأ الطاقة ← <b>الشحن الأقصى</b>. آخر 15 ثانية <b>موت مفاجئ</b>.\n" +
                "إذا امتلأت لوحتك أو انتهى وقتك تخسر.",
            ["chroma"] = "انفجار لوني", ["prism"] = "انفجار المنشور", ["onBeat"] = "مع الإيقاع", ["boom"] = "بوم",
            ["cooling"] = "العدسة تبرد", ["shift"] = "تغيير الزاوية ← تلوين",
            ["blocked"] = "الدرع صدّ الهجوم", ["fog"] = "ضباب!", ["forced"] = "دوران إجباري!",
            ["painted"] = "تم التلوين", ["paintCombo"] = "ضربة ألوان +{0}", ["overdrive"] = "الشحن الأقصى!!", ["shieldUp"] = "الدرع مفعّل",
            ["sudden"] = "الموت المفاجئ", ["danger"] = "خطر!", ["full"] = "اللوحة ممتلئة",
            ["win"] = "لقد فزت", ["lose"] = "انتهت اللعبة", ["levelClear"] = "المرحلة اكتملت", ["failed"] = "حاول مرة أخرى",
            ["goal"] = "الصفوف {0}/{1}   الإسقاطات {2}/{3}",
            ["ready"] = "استعد… انطلق!",
            ["theme"] = "المظهر", ["themeNeon"] = "نيون", ["themeRamadan"] = "ليالي رمضان",
            ["colorBlind"] = "أشكال على المكعبات", ["voice"] = "المعلّق الصوتي", ["on"] = "تشغيل", ["off"] = "إيقاف",
            ["signature"] = "لونك المميز",
            ["w_mono"] = "العالم الأحمر · الأساسيات", ["w_prism"] = "العالم الأصفر · المنشور", ["w_ice"] = "العالم السماوي · الجليد",
            ["w_bomb"] = "العالم الوردي · القنابل", ["w_mirror"] = "العالم الأزرق · المرايا", ["w_white"] = "العالم الأبيض · العوائق",
            ["hint_mono"] = "املأ كل فراغ باللون المطابق.",
            ["hint_prism"] = "الصفوف ذات اللونين تحتاج اللون الثالث — أو منشورًا.",
            ["hint_ice"] = "مكعبات الجليد تصمد أمام المسح الأول.",
            ["hint_bomb"] = "القنبلة تفجّر كل ما حولها عند مسح صفها.",
            ["hint_mirror"] = "المرآة تنسخ لون المكعب الذي تهبط عليه.",
            ["hint_white"] = "المكعبات الرمادية لا تُمسح إلا في صف أحمر + أخضر + أزرق.",
            ["hint_daily"] = "نفس اللغز للجميع اليوم. الأقل إسقاطات يفوز.",
            ["dailyInfo"] = "أفضل نتيجة اليوم: {0} إسقاطات   السلسلة: {1} أيام",
            ["dailyNone"] = "لم يُحل بعد   السلسلة: {0} أيام",
            ["tut_drop"] = "اضغط على أي عمود لإسقاط المكعب المضيء.",
            ["tut_row"] = "أسقط المكعب الأحمر في الفراغ لإكمال الصف!",
            ["tut_rotate"] = "اسحب أو اضغط سهمًا لتدوير الزاوية.\nفي المعارك، زاويتك تُلوِّن لوحة منافسك!",
            ["tut_prism"] = "أحمر + أخضر + أزرق في صف واحد = انفجار المنشور!",
            ["tut_done"] = "أنت جاهز. انطلق للفوز!",
            ["searching"] = "جارٍ البحث عن منافس…", ["server"] = "الخادم", ["connect"] = "ابحث عن مباراة", ["cancel"] = "إلغاء",
            ["disconnected"] = "المنافس غادر", ["noServer"] = "تعذّر الوصول للخادم",
            ["stars"] = "★ {0}",
            ["leaderboard"] = "لوحة الصدارة", ["todayBoard"] = "لغز اليوم", ["winsBoard"] = "انتصارات أونلاين", ["world"] = "العالم", ["myCountry"] = "دولتي",
            ["name"] = "اسمك", ["loading"] = "جارٍ التحميل…", ["noEntries"] = "لا توجد نتائج بعد — كن الأول!", ["dropsUnit"] = "إسقاطات", ["winsUnit"] = "انتصارات", ["submitted"] = "تم إرسال النتيجة", ["vsName"] = "ضد {0}",
            ["haptics"] = "الاهتزاز", ["themeSunset"] = "الغروب", ["themeEmerald"] = "الزمرد", ["locked"] = "مقفل · المستوى {0}",
            ["lvl"] = "المستوى {0}   {1}/{2} XP", ["xpGain"] = "+{0} XP", ["levelUp"] = "ترقية!  {0}", ["unlockedTheme"] = "مظهر جديد: {0}",
            ["dailyReward"] = "مكافأة اليوم +{0} XP  ·  اليوم {1}", ["eventBanner"] = "حدث رمضان · ضعف الخبرة",
            ["share"] = "مشاركة", ["copied"] = "تم النسخ — الصقه في أي مكان", ["doubleXp"] = "شاهد إعلانًا: ضعف الخبرة",
            ["rankedBoard"] = "المصنّف", ["ratingUnit"] = "نقطة", ["ratingInfo"] = "الرتبة: {0}  ·  {1} نقطة", ["ratingDelta"] = "{0} نقطة  ({1})",
            ["tier0"] = "برونزي", ["tier1"] = "فضي", ["tier2"] = "ذهبي", ["tier3"] = "بلاتيني", ["tier4"] = "ماسي", ["tier5"] = "نيون",
            ["createRoom"] = "العب مع صديق", ["joinRoom"] = "انضم بالرمز", ["roomCode"] = "رمز الغرفة {0} — أرسله لصديقك",
            ["roomNotFound"] = "الغرفة غير موجودة", ["shareCode"] = "أرسل الرمز", ["practiceRival"] = "منافس تدريبي", ["noRivalFound"] = "لا يوجد لاعبون الآن — مباراة تدريبية",
            ["shareDaily"] = "لغز نيون شيفت اليومي {0}\n{1} حللته في {2} إسقاطات · سلسلة {3} 🔥\nهل تستطيع التفوق علي؟",
            ["shareMatch"] = "حققت {0} نقطة في Neon Shift: Arena {1}\nهل تستطيع هزيمتي؟",
            ["shareLevel"] = "أنهيت المرحلة {0} في Neon Shift: Arena {1}",
            ["shareRoom"] = "العب ضدي في Neon Shift: Arena! مباراة أونلاين ← انضم بالرمز ← {0}",
        };
    }
}
