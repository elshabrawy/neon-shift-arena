using System;
using System.Collections.Generic;
using NeonShift.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace NeonShift.Client
{
    /// <summary>All screens built in code with UI Toolkit. English + Arabic (RTL, HarfBuzz shaping).</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class GameUI : MonoBehaviour
    {
        // ---- callbacks wired by GameRoot ----
        public Action OnLeaderboard;
        public Action<byte, bool> OnLbQuery;
        public Action OnVsAi, OnTutorial, OnDaily, OnRotL, OnRotR, OnShield, OnOverdrive, OnEmote, OnHint, OnCancelOnline, OnBackToMenu;
        public Action<int, int> OnLevel;
        public Action<string> OnOnline;
        public Action OnCreateRoom, OnShareRoom;
        public Action<string> OnJoinRoom;
        public Action OnSettingsChanged;
        public int Difficulty = 1;

        Font _latin, _arabic;
        Texture2D _icon, _mini, _fogTex, _splatTex, _prevL, _prevR;
        VisualElement _root, _splash, _menu, _how, _settings, _campaign, _online, _hud, _over, _lb, _lbList;
        Label _lbStatus; byte _lbKind; bool _lbCountry; readonly Button[] _lbTabs = new Button[5];
        Label _levelInfo, _eventInfo, _ratingInfo, _overXp, _rivalLabel;
        VisualElement _levelBar;
        Button _shareCodeBtn;
        TextField _codeField;
        VisualElement _logo, _menuLogo, _barFill, _fog, _warn, _heatFill, _topBar, _meCard, _oppCard, _bottom, _versusBtns, _soloBtns;
        VisualElement _splatScreen, _splatMini, _prevLEl, _prevREl, _overStars, _overButtons, _wheel, _levelRow, _sigRow;
        Label _heatLabel;
        Label _tap, _toast, _time, _oTime, _score, _oScore, _result, _final, _goal, _hint, _banner, _dailyInfo, _worldName, _onlineStatus;
        Button _odBtn, _rotL, _rotR;
        TextField _serverField;
        readonly VisualElement[] _queue = new VisualElement[3];
        readonly Button[] _diff = new Button[3];
        readonly List<(TextElement el, string key)> _localized = new List<(TextElement, string)>();
        readonly List<TextElement> _numeric = new List<TextElement>();
        readonly List<Action> _refreshers = new List<Action>();
        float _toastT = 9, _fogT, _warnT, _logoT = -1, _splatT = 9, _miniSplatT = 9, _pulseArrows;
        bool _sudden;
        int _selectedWorld;

        void Start()
        {
            _latin = Resources.Load<Font>("Fonts/Orbitron");
            _arabic = Resources.Load<Font>("Fonts/NotoSansArabic");
            _icon = Resources.Load<Texture2D>("icon");
            _mini = Tex6(); _prevL = Tex6(); _prevR = Tex6();
            _fogTex = RadialTexture();
            _splatTex = Neon.Splat(5);

            _root = GetComponent<UIDocument>().rootVisualElement;
            _root.pickingMode = PickingMode.Ignore;
            _root.style.flexGrow = 1;

            BuildSplash(); BuildMenu(); BuildSettings(); BuildCampaign(); BuildOnline(); BuildHow(); BuildLeaderboard(); BuildHud(); BuildOver();
            _fog = Layer(); _fog.style.backgroundImage = new StyleBackground(_fogTex); _fog.style.opacity = 0;
            _splatScreen = Layer(); _splatScreen.style.backgroundImage = new StyleBackground(_splatTex); _splatScreen.style.opacity = 0;
            _warn = Layer(); BorderColor(_warn, Neon.Magenta);
            _toast = Text("", 72, Color.white, false);
            _toast.style.position = Position.Absolute; _toast.style.left = 0; _toast.style.right = 0; _toast.style.top = Length.Percent(28);
            _toast.style.unityTextAlign = TextAnchor.MiddleCenter; _toast.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
            _toast.style.opacity = 0; _toast.style.whiteSpace = WhiteSpace.Normal;
            _root.Add(_toast);

            Loc.Changed += Relocalize;
            Settings.Changed += Relocalize;
            Relocalize();
            Show("splash");
        }

        void OnDestroy() { Loc.Changed -= Relocalize; Settings.Changed -= Relocalize; }

        // =====================================================================
        // helpers
        static Texture2D Tex6() => new Texture2D(Board.N, Board.N) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };

        VisualElement Layer()
        {
            var v = new VisualElement { pickingMode = PickingMode.Ignore };
            v.style.position = Position.Absolute; v.style.left = v.style.right = v.style.top = v.style.bottom = 0;
            v.style.alignItems = Align.Center; v.style.justifyContent = Justify.Center;
            _root.Add(v);
            return v;
        }

        VisualElement Panel(Color bg)
        {
            var v = Layer(); v.style.backgroundColor = bg; v.style.display = DisplayStyle.None; return v;
        }

        static VisualElement Row(Justify j = Justify.Center)
        {
            var r = new VisualElement { pickingMode = PickingMode.Ignore };
            r.style.flexDirection = FlexDirection.Row; r.style.justifyContent = j; r.style.alignItems = Align.Center;
            return r;
        }

        Label Text(string keyOrText, int size, Color color, bool localized = true)
        {
            var l = new Label(localized ? Loc.T(keyOrText) : keyOrText) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = size; l.style.color = color;
            l.style.unityTextGenerator = TextGeneratorType.Advanced;
            if (localized) _localized.Add((l, keyOrText)); else _numeric.Add(l);
            return l;
        }

        Button Btn(string key, Action onClick, Color accent, int width = 420, int height = 76, int font = 26)
        {
            var b = new Button(() => onClick?.Invoke()) { text = Loc.T(key) };
            b.style.unityTextGenerator = TextGeneratorType.Advanced;
            b.style.width = width; b.style.height = height; Margin(b, 8);
            b.style.fontSize = font; b.style.color = Color.white; b.style.unityFontStyleAndWeight = FontStyle.Bold;
            b.style.backgroundColor = new Color(.07f, .04f, .19f, .92f);
            Border(b, 3, accent, 18);
            b.userData = accent;
            b.RegisterCallback<PointerEnterEvent>(_ => { b.style.scale = new Scale(new Vector3(1.05f, 1.05f, 1)); BorderColor(b, Neon.Magenta); });
            b.RegisterCallback<PointerLeaveEvent>(_ => { b.style.scale = new Scale(Vector3.one); BorderColor(b, (Color)b.userData); });
            _localized.Add((b, key));
            return b;
        }

        static void Margin(VisualElement v, float m) => v.style.marginTop = v.style.marginBottom = v.style.marginLeft = v.style.marginRight = m;

        static void Border(VisualElement v, float w, Color c, float radius)
        {
            v.style.borderTopWidth = v.style.borderBottomWidth = v.style.borderLeftWidth = v.style.borderRightWidth = w;
            BorderColor(v, c);
            v.style.borderTopLeftRadius = v.style.borderTopRightRadius = v.style.borderBottomLeftRadius = v.style.borderBottomRightRadius = radius;
        }
        static void BorderColor(VisualElement v, Color c) =>
            v.style.borderTopColor = v.style.borderBottomColor = v.style.borderLeftColor = v.style.borderRightColor = c;

        VisualElement Logo(float size)
        {
            var v = new VisualElement { pickingMode = PickingMode.Ignore };
            v.style.width = v.style.height = size;
            v.style.backgroundImage = new StyleBackground(_icon);
            v.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
            Border(v, 3, Neon.Violet, size * .22f);
            return v;
        }

        static VisualElement Card()
        {
            var c = new VisualElement { pickingMode = PickingMode.Ignore };
            c.style.backgroundColor = new Color(.04f, .02f, .15f, .8f);
            Border(c, 1, new Color(1, 1, 1, .15f), 18);
            c.style.paddingTop = c.style.paddingBottom = 14; c.style.paddingLeft = c.style.paddingRight = 20;
            return c;
        }

        static VisualElement Swatch(float size)
        {
            var s = new VisualElement { pickingMode = PickingMode.Ignore };
            s.style.width = s.style.height = size; Margin(s, 4);
            Border(s, 2, new Color(1, 1, 1, .6f), size * .2f);
            s.style.unityBackgroundImageTintColor = new Color(0, 0, 0, .55f);
            return s;
        }

        static void PaintSwatch(VisualElement s, Chroma c)
        {
            s.style.backgroundColor = Neon.Of(c);
            var g = Neon.GlyphOf(c, Settings.ColorBlind);
            s.style.backgroundImage = g == Neon.Glyph.None ? new StyleBackground((Texture2D)null) : new StyleBackground(Neon.Icon(g));
        }

        VisualElement StarsRow(int stars, float size)
        {
            var r = Row();
            for (int i = 0; i < 3; i++)
            {
                var s = new VisualElement { pickingMode = PickingMode.Ignore };
                s.style.width = s.style.height = size;
                s.style.backgroundImage = new StyleBackground(Neon.Icon(Neon.Glyph.Star));
                s.style.unityBackgroundImageTintColor = i < stars ? Neon.Yellow : new Color(1, 1, 1, .18f);
                r.Add(s);
            }
            return r;
        }

        // =====================================================================
        // screens
        void BuildSplash()
        {
            _splash = Layer();
            _logo = Logo(420); _logo.style.opacity = 0; _logo.style.marginTop = 120;
            _splash.Add(_logo);
            _tap = Text("tap", 34, Color.white); _tap.style.marginTop = 50; _tap.style.opacity = 0;
            _tap.style.unityFontStyleAndWeight = FontStyle.Bold; _tap.style.letterSpacing = 10;
            _splash.Add(_tap);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.position = Position.Absolute; bar.style.bottom = 90; bar.style.width = 520; bar.style.height = 8;
            bar.style.backgroundColor = new Color(1, 1, 1, .1f); Border(bar, 0, Color.clear, 4);
            _barFill = new VisualElement { pickingMode = PickingMode.Ignore };
            _barFill.style.height = Length.Percent(100); _barFill.style.backgroundColor = Neon.Cyan;
            bar.Add(_barFill); _splash.Add(bar);
        }

        void BuildMenu()
        {
            _menu = Panel(new Color(.04f, .02f, .12f, .55f));
            _menuLogo = Logo(190); _menuLogo.style.marginBottom = 10;
            _menu.Add(_menuLogo);

            // player level + XP bar, seasonal event
            _levelInfo = Text("", 20, Color.white, false);
            _menu.Add(_levelInfo);
            var bar = new VisualElement { pickingMode = PickingMode.Ignore };
            bar.style.width = 420; bar.style.height = 10; bar.style.marginTop = 4; bar.style.marginBottom = 8;
            bar.style.backgroundColor = new Color(1, 1, 1, .1f); Border(bar, 0, Color.clear, 5);
            _levelBar = new VisualElement { pickingMode = PickingMode.Ignore };
            _levelBar.style.height = Length.Percent(100); _levelBar.style.backgroundColor = Neon.Yellow;
            bar.Add(_levelBar); _menu.Add(bar);
            _eventInfo = Text("eventBanner", 22, Neon.Yellow); _eventInfo.style.unityFontStyleAndWeight = FontStyle.Bold; _eventInfo.style.marginBottom = 6;
            _menu.Add(_eventInfo);
            _refreshers.Add(() =>
            {
                int lvl = Progress.LevelOf(Progress.Xp, out int into, out int need);
                _levelInfo.text = Loc.F("lvl", lvl, into, need); ApplyFont(_levelInfo, true);
                _levelBar.style.width = Length.Percent(100f * into / need);
                _eventInfo.style.display = Progress.EventActive ? DisplayStyle.Flex : DisplayStyle.None;
            });

            var grid = new VisualElement { pickingMode = PickingMode.Ignore };
            grid.style.flexDirection = FlexDirection.Row; grid.style.flexWrap = Wrap.Wrap; grid.style.justifyContent = Justify.Center;
            grid.style.width = 900;
            grid.Add(Btn("play", () => OnVsAi?.Invoke(), Neon.Cyan));
            grid.Add(Btn("online", () => Show("online"), Neon.Magenta));
            grid.Add(Btn("campaign", () => { ShowCampaign(); }, Neon.Yellow));
            grid.Add(Btn("daily", () => OnDaily?.Invoke(), Neon.Cyan));
            _menu.Add(grid);

            var diffRow = Row();
            string[] keys = { "easy", "normal", "hard" };
            for (int i = 0; i < 3; i++)
            {
                int d = i;
                _diff[i] = Btn(keys[i], () => { Difficulty = d; RefreshDiff(); }, Neon.Violet, 180, 54, 20);
                diffRow.Add(_diff[i]);
            }
            _menu.Add(diffRow);

            var row2 = Row();
            row2.Add(Btn("tutorial", () => OnTutorial?.Invoke(), Neon.Violet, 270, 64, 22));
            row2.Add(Btn("settings", () => Show("settings"), Neon.Violet, 270, 64, 22));
            row2.Add(Btn("how", () => Show("how"), Neon.Violet, 270, 64, 22));
            _menu.Add(row2);
            row2 = Row();
            row2.Add(Btn("leaderboard", () => OnLeaderboard?.Invoke(), Neon.Yellow, 420, 64, 22));
            _menu.Add(row2);

            _dailyInfo = Text("", 20, new Color(1, 1, 1, .7f), false); _dailyInfo.style.marginTop = 10;
            _menu.Add(_dailyInfo);
            _refreshers.Add(() =>
            {
                int best = Settings.DailyBest(Settings.Today);
                _dailyInfo.text = best > 0 ? Loc.F("dailyInfo", best, Settings.Streak) : Loc.F("dailyNone", Settings.Streak);
                ApplyFont(_dailyInfo, true);
            });
            RefreshDiff();
        }

        void RefreshDiff()
        {
            for (int i = 0; i < 3; i++) _diff[i].style.backgroundColor = i == Difficulty ? new Color(.48f, .36f, 1f, .6f) : new Color(.07f, .04f, .19f, .92f);
        }

        void BuildHow()
        {
            _how = Panel(new Color(.03f, .01f, .1f, .94f));
            var card = Card(); card.style.maxWidth = 1100; card.style.marginBottom = 24;
            var body = Text("howText", 26, Color.white); body.style.whiteSpace = WhiteSpace.Normal;
            card.Add(body); _how.Add(card);
            _how.Add(Btn("back", () => Show("menu"), Neon.Magenta));
        }

        void BuildSettings()
        {
            _settings = Panel(new Color(.03f, .01f, .1f, .94f));
            Button Toggle(string key, Func<string> state, Action flip)
            {
                var b = Btn(key, () => { flip(); OnSettingsChanged?.Invoke(); }, Neon.Cyan, 640, 60, 22);
                _refreshers.Add(() => { b.text = $"{Loc.T(key)}:  {state()}"; ApplyFont(b, true); });
                return b;
            }
            _settings.Add(Toggle("theme", () => Loc.T(Neon.ThemeKeys[Mathf.Clamp(Settings.Theme, 0, Progress.ThemeCount - 1)]), () =>
            {
                // cycle through unlocked themes only
                int t = Settings.Theme;
                for (int i = 0; i < Progress.ThemeCount; i++)
                {
                    t = (t + 1) % Progress.ThemeCount;
                    if (Progress.ThemeUnlocked(t)) break;
                }
                Settings.Theme = t;
            }));
            var lockInfo = Text("", 18, new Color(1, 1, 1, .55f), false);
            _refreshers.Add(() =>
            {
                var parts = new List<string>();
                for (int t = 0; t < Progress.ThemeCount; t++)
                    if (!Progress.ThemeUnlocked(t)) parts.Add($"{Loc.T(Neon.ThemeKeys[t])}: {Loc.F("locked", Progress.ThemeUnlockAt(t))}");
                lockInfo.text = string.Join("   ", parts); ApplyFont(lockInfo, true);
            });
            _settings.Add(lockInfo);
            _settings.Add(Toggle("colorBlind", () => Loc.T(Settings.ColorBlind ? "on" : "off"), () => Settings.ColorBlind = !Settings.ColorBlind));
            _settings.Add(Toggle("voice", () => Loc.T(Settings.Voice ? "on" : "off"), () => Settings.Voice = !Settings.Voice));
            _settings.Add(Toggle("haptics", () => Loc.T(Settings.Haptics ? "on" : "off"), () => Settings.Haptics = !Settings.Haptics));
            var nameRow = Row();
            nameRow.Add(Text("name", 22, new Color(1, 1, 1, .8f)));
            var nameField = new TextField { value = Settings.PlayerName, maxLength = 16 };
            nameField.style.width = 380; nameField.style.fontSize = 26; nameField.style.marginLeft = 16;
            nameField.RegisterValueChangedCallback(e => Settings.PlayerName = e.newValue);
            nameRow.Add(nameField);
            _settings.Add(nameRow);
            var langBtn = Btn("lang", Loc.Toggle, Neon.Yellow, 640, 60, 22);
            _settings.Add(langBtn);

            var sigLabel = Text("signature", 22, new Color(1, 1, 1, .8f)); sigLabel.style.marginTop = 14;
            _settings.Add(sigLabel);
            _sigRow = Row();
            for (int i = 0; i < 6; i++)
            {
                int idx = i;
                var sw = new Button(() => { Settings.Signature = idx; OnSettingsChanged?.Invoke(); }) { text = "" };
                sw.style.width = sw.style.height = 60; Margin(sw, 6);
                sw.style.backgroundColor = Neon.Of(Settings.SignatureColors[i]);
                Border(sw, 3, Color.white, 35);
                _sigRow.Add(sw);
            }
            _refreshers.Add(() =>
            {
                for (int i = 0; i < 6; i++)
                {
                    var sw = _sigRow[i];
                    Border(sw, i == Settings.Signature ? 7 : 2, i == Settings.Signature ? Color.white : new Color(1, 1, 1, .3f), 35);
                }
            });
            _settings.Add(_sigRow);
            _settings.Add(Btn("back", () => Show("menu"), Neon.Magenta));
        }

        void BuildCampaign()
        {
            _campaign = Panel(new Color(.03f, .01f, .1f, .9f));
            _wheel = new VisualElement { pickingMode = PickingMode.Ignore };
            _wheel.style.width = _wheel.style.height = 620;
            var layout = Row(); layout.style.alignItems = Align.Center;
            layout.Add(_wheel);
            _campaign.Add(layout);

            // right of the wheel: selected world + its levels (wrapping grid)
            var levels = new VisualElement { pickingMode = PickingMode.Ignore };
            levels.style.width = 560; levels.style.alignItems = Align.Center; levels.style.marginLeft = 30;
            _worldName = Text("", 26, Color.white, false); _worldName.style.whiteSpace = WhiteSpace.Normal; _worldName.style.unityTextAlign = TextAnchor.MiddleCenter;
            _worldName.style.marginBottom = 12;
            levels.Add(_worldName);
            _levelRow = Row(); _levelRow.style.flexWrap = Wrap.Wrap; _levelRow.style.width = 560;
            levels.Add(_levelRow);
            layout.Add(levels);
            // keep _wheel[0] a placeholder so world buttons stay at _wheel[w + 1]
            _wheel.Add(new VisualElement { pickingMode = PickingMode.Ignore });

            for (int w = 0; w < Campaign.Worlds; w++)
            {
                int world = w;
                float a = -Mathf.PI / 2 + w * Mathf.PI * 2 / Campaign.Worlds;
                var b = new Button(() => { _selectedWorld = world; RefreshCampaign(); }) { text = (w + 1).ToString() };
                b.style.position = Position.Absolute;
                b.style.width = b.style.height = 140;
                b.style.left = 310 + Mathf.Cos(a) * 240 - 70; b.style.top = 310 + Mathf.Sin(a) * 240 - 70;
                var col = Neon.Of(Campaign.WorldColor[w]);
                b.style.backgroundColor = Color.Lerp(col, Color.black, .55f);
                Border(b, 4, col, 70);
                b.style.fontSize = 44; b.style.color = Color.white; b.style.unityFontStyleAndWeight = FontStyle.Bold;
                b.style.unityFontDefinition = FontDefinition.FromFont(_latin);
                _wheel.Add(b);
            }
            _campaign.Add(Btn("back", () => Show("menu"), Neon.Magenta));
        }

        void ShowCampaign()
        {
            Show("campaign");
            for (int w = Campaign.Worlds - 1; w >= 0; w--) if (Settings.Unlocked(w, 0)) { _selectedWorld = w; break; }
            RefreshCampaign();
        }

        void RefreshCampaign()
        {
            for (int w = 0; w < Campaign.Worlds; w++)
            {
                var b = (Button)_wheel[w + 1];
                bool open = Settings.Unlocked(w, 0);
                b.style.opacity = open ? 1f : .35f;
                b.text = $"{w + 1}\n<size=20>{Settings.WorldStars(w)}/{Campaign.LevelsPerWorld * 3}</size>";
                b.style.scale = new Scale(Vector3.one * (w == _selectedWorld ? 1.12f : 1f));
            }
            _worldName.text = Loc.T(Campaign.WorldKey[_selectedWorld]);
            ApplyFont(_worldName, true);
            _levelRow.Clear();
            for (int i = 0; i < Campaign.LevelsPerWorld; i++)
            {
                int idx = i, world = _selectedWorld;
                bool open = Settings.Unlocked(world, i);
                var col = new VisualElement { pickingMode = PickingMode.Ignore }; col.style.alignItems = Align.Center;
                var b = new Button(() => { if (open) OnLevel?.Invoke(world, idx); }) { text = $"{world + 1}-{i + 1}" };
                b.style.width = 92; b.style.height = 64; Margin(b, 6); b.style.fontSize = 22; b.style.color = Color.white;
                b.style.unityFontDefinition = FontDefinition.FromFont(_latin);
                b.style.backgroundColor = new Color(.07f, .04f, .19f, .95f);
                Border(b, 3, open ? Neon.Of(Campaign.WorldColor[world]) : Color.gray, 14);
                b.style.opacity = open ? 1 : .4f;
                col.Add(b);
                col.Add(StarsRow(Settings.Stars(Campaign.Get(world, i).Id), 22));
                _levelRow.Add(col);
            }
        }

        void BuildOnline()
        {
            _online = Panel(new Color(.03f, .01f, .1f, .92f));
            _online.Add(Text("server", 22, new Color(1, 1, 1, .8f)));
            _serverField = new TextField { value = Settings.ServerAddress };
            _serverField.style.width = 520; _serverField.style.fontSize = 28; _serverField.style.marginBottom = 14;
            _online.Add(_serverField);
            _online.Add(Btn("connect", () => { Settings.ServerAddress = _serverField.value.Trim(); OnOnline?.Invoke(Settings.ServerAddress); }, Neon.Cyan));
            _ratingInfo = Text("", 22, Neon.Cyan, false); _online.Add(_ratingInfo);
            _refreshers.Add(() => { _ratingInfo.text = Loc.F("ratingInfo", Progress.TierName(Progress.Rating), Progress.Rating); ApplyFont(_ratingInfo, true); });

            // private rooms: create one and send the code, or join a friend's code
            var friends = Row(); friends.style.marginTop = 10;
            friends.Add(Btn("createRoom", () => { Settings.ServerAddress = _serverField.value.Trim(); OnCreateRoom?.Invoke(); }, Neon.Yellow, 300, 64, 22));
            _codeField = new TextField { maxLength = 4 };
            _codeField.style.width = 140; _codeField.style.fontSize = 30; _codeField.style.marginLeft = 12;
            friends.Add(_codeField);
            friends.Add(Btn("joinRoom", () => { Settings.ServerAddress = _serverField.value.Trim(); OnJoinRoom?.Invoke(_codeField.value.Trim()); }, Neon.Yellow, 300, 64, 22));
            _online.Add(friends);

            _onlineStatus = Text("", 26, Neon.Yellow, false); _onlineStatus.style.marginTop = 10; _onlineStatus.style.marginBottom = 10;
            _onlineStatus.style.whiteSpace = WhiteSpace.Normal; _onlineStatus.style.maxWidth = 1000; _onlineStatus.style.unityTextAlign = TextAnchor.MiddleCenter;
            _online.Add(_onlineStatus);
            _shareCodeBtn = Btn("shareCode", () => OnShareRoom?.Invoke(), Neon.Cyan, 300, 64, 22);
            _shareCodeBtn.style.display = DisplayStyle.None;
            _online.Add(_shareCodeBtn);
            _online.Add(Btn("back", () => { OnCancelOnline?.Invoke(); Show("menu"); }, Neon.Magenta));
        }

        void BuildLeaderboard()
        {
            _lb = Panel(new Color(.03f, .01f, .1f, .94f));
            var tabs = Row();
            _lbTabs[0] = Btn("todayBoard", () => { _lbKind = 0; Query(); }, Neon.Cyan, 290, 64, 22);
            _lbTabs[1] = Btn("winsBoard", () => { _lbKind = 1; Query(); }, Neon.Magenta, 290, 64, 22);
            _lbTabs[4] = Btn("rankedBoard", () => { _lbKind = 2; Query(); }, Neon.Yellow, 290, 64, 22);
            tabs.Add(_lbTabs[0]); tabs.Add(_lbTabs[1]); tabs.Add(_lbTabs[4]); _lb.Add(tabs);
            var filters = Row();
            _lbTabs[2] = Btn("world", () => { _lbCountry = false; Query(); }, Neon.Violet, 220, 52, 20);
            _lbTabs[3] = Btn("myCountry", () => { _lbCountry = true; Query(); }, Neon.Violet, 220, 52, 20);
            filters.Add(_lbTabs[2]); filters.Add(_lbTabs[3]); _lb.Add(filters);
            var card = Card(); card.style.width = 900; card.style.minHeight = 470; card.style.marginTop = 10; card.style.marginBottom = 10;
            _lbList = new VisualElement { pickingMode = PickingMode.Ignore };
            card.Add(_lbList);
            _lbStatus = Text("", 24, Neon.Yellow, false); _lbStatus.style.unityTextAlign = TextAnchor.MiddleCenter; card.Add(_lbStatus);
            _lb.Add(card);
            _lb.Add(Btn("back", () => Show("menu"), Neon.Magenta));
        }

        void Query()
        {
            for (int i = 0; i < 5; i++)
            {
                bool on = (i < 2 && i == _lbKind) || (i == 4 && _lbKind == 2) || (i == 2 && !_lbCountry) || (i == 3 && _lbCountry);
                _lbTabs[i].style.backgroundColor = on ? new Color(.48f, .36f, 1f, .6f) : new Color(.07f, .04f, .19f, .92f);
            }
            _lbList.Clear();
            LbStatus("loading");
            OnLbQuery?.Invoke(_lbKind, _lbCountry);
        }

        public void ShowLeaderboard() { Show("leaderboard"); Query(); }

        public void LbStatus(string key) { _lbStatus.text = string.IsNullOrEmpty(key) ? "" : Loc.T(key); ApplyFont(_lbStatus, true); }

        public void SetBoard(byte kind, List<NeonShift.Protocol.BoardEntry> entries)
        {
            if (kind != _lbKind) return;
            _lbList.Clear();
            LbStatus(entries.Count == 0 ? "noEntries" : "");
            foreach (var e in entries)
            {
                var row = Row(Justify.SpaceBetween);
                row.style.paddingTop = row.style.paddingBottom = 6;
                row.style.borderBottomWidth = 1; row.style.borderBottomColor = new Color(1, 1, 1, .08f);
                if (e.IsYou) row.style.backgroundColor = new Color(.48f, .36f, 1f, .25f);
                var c = e.Rank == 1 ? Neon.Yellow : e.Rank <= 3 ? Neon.Cyan : Color.white;
                var left = Row(Justify.FlexStart);
                var rank = Text("#" + e.Rank, 28, c, false); rank.style.width = 90; left.Add(rank);
                var name = Text(e.Name, 28, Color.white, false); name.style.unityTextGenerator = TextGeneratorType.Advanced;
                name.style.unityFontDefinition = FontDefinition.FromFont(_arabic); left.Add(name);
                var flag = Text(e.Country, 20, new Color(1, 1, 1, .5f), false); flag.style.marginLeft = 12; left.Add(flag);
                row.Add(left);
                string unit = Loc.T(kind == 0 ? "dropsUnit" : kind == 2 ? "ratingUnit" : "winsUnit");
                var val = Text($"{e.Value} {unit}", 26, c, true); val.text = $"{e.Value} {unit}";
                _localized.Remove((val, $"{e.Value} {unit}"));
                row.Add(val);
                _lbList.Add(row);
            }
        }

        public void OnlineStatus(string key)
        {
            _onlineStatus.text = string.IsNullOrEmpty(key) ? "" : Loc.T(key);
            ApplyFont(_onlineStatus, true);
            _shareCodeBtn.style.display = DisplayStyle.None;
        }

        /// <summary>Shows the private room code (with a share button), or "room not found".</summary>
        public void RoomCode(string code)
        {
            if (string.IsNullOrEmpty(code)) { OnlineStatus("roomNotFound"); return; }
            _onlineStatus.text = Loc.F("roomCode", code); ApplyFont(_onlineStatus, true);
            _shareCodeBtn.style.display = DisplayStyle.Flex;
        }

        public void RefreshMenu() => RunRefreshers();

        void BuildHud()
        {
            _hud = Layer();
            _hud.style.justifyContent = Justify.SpaceBetween; _hud.style.alignItems = Align.Stretch;

            _topBar = Row(Justify.SpaceBetween);
            _topBar.style.alignItems = Align.FlexStart;
            _topBar.style.paddingTop = _topBar.style.paddingLeft = _topBar.style.paddingRight = 24;

            _meCard = Card();
            _meCard.Add(Text("you", 20, new Color(1, 1, 1, .7f)));
            _time = Text("60.0", 64, Neon.Cyan, false); _meCard.Add(_time);
            _score = Text("0", 30, Color.white, false); _meCard.Add(_score);
            var q = Row(Justify.FlexStart); q.style.marginTop = 8;
            for (int i = 0; i < 3; i++) { _queue[i] = Swatch(i == 0 ? 58 : 36); q.Add(_queue[i]); }
            _meCard.Add(q);
            _heatLabel = Text("heat", 18, new Color(1, 1, 1, .7f)); _meCard.Add(_heatLabel);
            var heat = new VisualElement { pickingMode = PickingMode.Ignore };
            heat.style.width = 300; heat.style.height = 12; heat.style.backgroundColor = new Color(1, 1, 1, .1f); Border(heat, 0, Color.clear, 6);
            _heatFill = new VisualElement { pickingMode = PickingMode.Ignore }; _heatFill.style.height = Length.Percent(100); _heatFill.style.backgroundColor = Neon.Yellow;
            heat.Add(_heatFill); _meCard.Add(heat);
            _goal = Text("", 22, Neon.Yellow, false); _goal.style.marginTop = 8; _meCard.Add(_goal);

            var middle = new VisualElement { pickingMode = PickingMode.Ignore }; middle.style.alignItems = Align.Center; middle.style.flexShrink = 1;
            _banner = Text("", 34, Color.red, false); _banner.style.unityFontStyleAndWeight = FontStyle.Bold; middle.Add(_banner);
            _hint = Text("", 26, Color.white, false); _hint.style.whiteSpace = WhiteSpace.Normal; _hint.style.maxWidth = 720;
            _hint.style.unityTextAlign = TextAnchor.MiddleCenter; _hint.style.marginTop = 8; middle.Add(_hint);

            _oppCard = Card(); _oppCard.style.alignItems = Align.FlexEnd;
            _rivalLabel = Text("rival", 20, new Color(1, 1, 1, .7f)); _oppCard.Add(_rivalLabel);
            _oTime = Text("60.0", 64, Neon.Magenta, false); _oppCard.Add(_oTime);
            _oScore = Text("0", 30, Color.white, false); _oppCard.Add(_oScore);
            var mini = new VisualElement { pickingMode = PickingMode.Ignore };
            mini.style.width = mini.style.height = 180; mini.style.marginTop = 8;
            mini.style.backgroundImage = new StyleBackground(_mini); Border(mini, 1, new Color(1, 1, 1, .2f), 10);
            _splatMini = new VisualElement { pickingMode = PickingMode.Ignore };
            _splatMini.style.position = Position.Absolute; _splatMini.style.left = _splatMini.style.top = _splatMini.style.right = _splatMini.style.bottom = 0;
            _splatMini.style.backgroundImage = new StyleBackground(_splatTex); _splatMini.style.opacity = 0;
            mini.Add(_splatMini);
            _oppCard.Add(mini);

            _topBar.Add(_meCard); _topBar.Add(middle); _topBar.Add(_oppCard); _hud.Add(_topBar);

            _bottom = Row(); _bottom.style.paddingBottom = 20; _bottom.style.alignItems = Align.FlexEnd;
            _rotL = Btn("<", () => OnRotL?.Invoke(), Neon.Cyan, 130, 84, 34); _rotL.text = "<";
            _rotR = Btn(">", () => OnRotR?.Invoke(), Neon.Cyan, 130, 84, 34); _rotR.text = ">";
            _localized.RemoveAll(p => p.el == _rotL || p.el == _rotR);
            var leftCol = new VisualElement { pickingMode = PickingMode.Ignore }; leftCol.style.alignItems = Align.Center;
            var rightCol = new VisualElement { pickingMode = PickingMode.Ignore }; rightCol.style.alignItems = Align.Center;
            _prevLEl = Preview(_prevL); _prevREl = Preview(_prevR);
            leftCol.Add(_prevLEl); leftCol.Add(_rotL); rightCol.Add(_prevREl); rightCol.Add(_rotR);

            _versusBtns = Row();
            _versusBtns.Add(Btn("shield", () => OnShield?.Invoke(), Neon.Magenta, 200, 84, 24));
            _odBtn = Btn("od", () => OnOverdrive?.Invoke(), Neon.Yellow, 280, 84, 24);
            _versusBtns.Add(_odBtn);
            _versusBtns.Add(Btn("emote", () => OnEmote?.Invoke(), Neon.Cyan, 180, 84, 24));
            _soloBtns = Row();
            _soloBtns.Add(Btn("hint", () => OnHint?.Invoke(), Neon.Yellow, 220, 84, 24));
            _soloBtns.Add(Btn("menu", () => OnBackToMenu?.Invoke(), Neon.Magenta, 220, 84, 24));

            _bottom.Add(leftCol); _bottom.Add(_versusBtns); _bottom.Add(_soloBtns); _bottom.Add(rightCol);
            _hud.Add(_bottom);
        }

        VisualElement Preview(Texture2D t)
        {
            var v = new VisualElement { pickingMode = PickingMode.Ignore };
            v.style.width = v.style.height = 96; v.style.marginBottom = 4;
            v.style.backgroundImage = new StyleBackground(t);
            Border(v, 2, Neon.Magenta, 8);
            return v;
        }

        void BuildOver()
        {
            _over = Panel(new Color(.04f, .02f, .12f, .85f));
            _result = Text("", 110, Neon.Cyan, false); _result.style.unityFontStyleAndWeight = FontStyle.BoldAndItalic;
            _final = Text("", 32, Color.white, false); _final.style.marginTop = 8; _final.style.marginBottom = 16;
            _overStars = Row();
            _overButtons = new VisualElement { pickingMode = PickingMode.Ignore }; _overButtons.style.alignItems = Align.Center; _overButtons.style.marginTop = 20;
            _overButtons.style.flexDirection = FlexDirection.Row; _overButtons.style.flexWrap = Wrap.Wrap; _overButtons.style.justifyContent = Justify.Center; _overButtons.style.width = 1100;
            _overXp = Text("", 30, Neon.Yellow, false); _overXp.style.marginTop = 10; _overXp.style.unityFontStyleAndWeight = FontStyle.Bold;
            _over.Add(_result); _over.Add(_final); _over.Add(_overStars); _over.Add(_overXp); _over.Add(_overButtons);
        }

        // =====================================================================
        // public API
        public void Show(string screen)
        {
            void Vis(VisualElement v, bool on) => v.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            Vis(_splash, screen == "splash"); Vis(_menu, screen == "menu"); Vis(_how, screen == "how");
            Vis(_settings, screen == "settings"); Vis(_campaign, screen == "campaign"); Vis(_online, screen == "online"); Vis(_lb, screen == "leaderboard");
            Vis(_hud, screen == "hud" || screen == "over" || screen == "replay");
            Vis(_over, screen == "over");
            Vis(_bottom, screen == "hud");
            if (screen != "hud") { _fogT = 0; _warnT = 0; }
            if (screen == "menu" || screen == "settings" || screen == "online") RunRefreshers();
            if (screen == "online") OnlineStatus("");
        }

        /// <summary>Configure the HUD for a match. solo = campaign/daily/tutorial.</summary>
        public void SetupHud(bool solo, bool showHint, bool showTime = true)
        {
            _oppCard.style.visibility = solo ? Visibility.Hidden : Visibility.Visible;
            _versusBtns.style.display = solo ? DisplayStyle.None : DisplayStyle.Flex;
            _soloBtns.style.display = solo ? DisplayStyle.Flex : DisplayStyle.None;
            _soloBtns[0].style.display = showHint ? DisplayStyle.Flex : DisplayStyle.None;
            _prevLEl.style.visibility = _prevREl.style.visibility = solo ? Visibility.Hidden : Visibility.Visible;
            _heatFill.parent.style.display = _heatLabel.style.display = solo ? DisplayStyle.None : DisplayStyle.Flex;
            _time.style.display = showTime ? DisplayStyle.Flex : DisplayStyle.None;
            _goal.text = ""; _hint.text = ""; _banner.text = ""; _sudden = false;
            _rivalLabel.text = Loc.T("rival"); ApplyFont(_rivalLabel, true);
        }

        /// <summary>Shows the rival's display name on the HUD instead of "RIVAL".</summary>
        public void RivalName(string name)
        {
            if (string.IsNullOrEmpty(name)) return;
            _rivalLabel.text = name;
            _rivalLabel.style.unityFontDefinition = FontDefinition.FromFont(_arabic);   // names may be Arabic or Latin
        }

        /// <summary>The XP / rating line on the end screen (call after Over()).</summary>
        public void OverXp(string text) { _overXp.text = text ?? ""; ApplyFont(_overXp, true); }

        public void Hint(string key) { _hint.text = string.IsNullOrEmpty(key) ? "" : Loc.T(key); ApplyFont(_hint, true); }
        public void Banner(string key) { _banner.text = string.IsNullOrEmpty(key) ? "" : Loc.T(key); ApplyFont(_banner, true); }
        public void SuddenDeath(bool on) { _sudden = on; Banner(on ? "sudden" : ""); }
        public void PulseArrows(bool on) => _pulseArrows = on ? 1 : 0;

        public void Splash(float t, float assemble, bool ready)
        {
            _barFill.style.width = Length.Percent(Mathf.Clamp01(t / assemble) * 100f);
            if (ready && _logoT < 0) _logoT = 0;
            if (_logoT >= 0)
            {
                _logoT += Time.deltaTime;
                float k = Mathf.Clamp01(_logoT / .8f), e = 1 + 2.7f * Mathf.Pow(k - 1, 3) + 1.7f * Mathf.Pow(k - 1, 2);
                _logo.style.opacity = k; _logo.style.scale = new Scale(Vector3.one * Mathf.Lerp(.6f, 1f, e));
                _tap.style.opacity = _logoT > 1.2f ? .3f + .7f * Mathf.Abs(Mathf.Sin((_logoT - 1.2f) * 2.6f)) : 0;
            }
        }

        public void MenuIdle() => _menuLogo.style.translate = new Translate(0, -Mathf.Sin(Time.time * 2f) * 10f);

        public void Toast(string text, Color c)
        {
            _toast.text = text; _toast.style.color = c; _toastT = 0;
            ApplyFont(_toast, true);
        }
        public void Fog(float seconds) => _fogT = seconds;
        public void Warn() => _warnT = .35f;

        public void SplatScreen(Color c) { _splatT = 0; _splatScreen.style.unityBackgroundImageTintColor = c; }
        public void SplatRival(Color c) { _miniSplatT = 0; _splatMini.style.unityBackgroundImageTintColor = c; }

        public bool IsOverUI(Vector2 screenPos)
        {
            var panel = _root?.panel;
            if (panel == null) return false;
            var p = RuntimePanelUtils.ScreenToPanel(panel, new Vector2(screenPos.x, Screen.height - screenPos.y));
            var hit = panel.Pick(p);
            return hit != null && hit != _root;
        }

        public void Hud(Simulation sim, int me)
        {
            var my = sim.Players[me]; var rival = sim.Players[1 - me];
            _time.text = (Mathf.Max(0, my.TimeMs) / 1000f).ToString("0.0");
            _oTime.text = (Mathf.Max(0, rival.TimeMs) / 1000f).ToString("0.0");
            _time.style.color = my.TimeMs < 15000 && (Time.time % .5f) < .25f ? Color.red : Neon.Cyan;
            _score.text = my.Score.ToString("N0") + (my.Shield ? "  [" + Loc.T("shield") + "]" : "") + (my.Combo > 1 ? $"  x{my.Combo}" : "");
            _oScore.text = rival.Score.ToString("N0");
            for (int i = 0; i < 3; i++) PaintSwatch(_queue[i], my.Queue[i]);
            _heatFill.style.width = Length.Percent(my.Heat);
            bool full = my.Heat >= 100;
            _odBtn.style.opacity = full ? .6f + .4f * Mathf.Abs(Mathf.Sin(Time.time * 6f)) : .35f;
            Border(_odBtn, full ? 5 : 3, Neon.Yellow, 18);

            var lvl = sim.Config.Level;
            if (lvl != null && (lvl.GoalRows > 0 || lvl.MaxDrops > 0) && lvl.MaxDrops < 99)
            {
                _goal.text = Loc.F("goal", my.Rows, lvl.GoalRows, my.Drops, lvl.MaxDrops);
                ApplyFont(_goal, true);
            }

            if (!sim.Config.Solo)
            {
                Fill(_mini, rival.Grid, topDown: true);
                if (_sudden) BorderColor(_warn, Color.red);
            }
        }

        public void Previews(Chroma[,] left, Chroma[,] right)
        {
            FillMap(_prevL, left); FillMap(_prevR, right);
        }

        static void Fill(Texture2D t, VoxelGrid g, bool topDown)
        {
            for (int x = 0; x < Board.N; x++)
            for (int z = 0; z < Board.N; z++)
            {
                Chroma top = Chroma.None; int h = 0;
                for (int y = 0; y < Board.N; y++) { var c = g.Get(new Int3(x, y, z)); if (c != Chroma.None) { top = c; h = y + 1; } }
                var col = top == Chroma.None ? Color.black : Color.Lerp(Color.black, ChromaRules.Base(top) == Chroma.Static ? Neon.StaticTint : Neon.Of(top), .35f + .65f * h / Board.N);
                t.SetPixel(x, Board.N - 1 - z, col);
            }
            t.Apply();
        }

        static void FillMap(Texture2D t, Chroma[,] map)
        {
            for (int u = 0; u < Board.N; u++)
            for (int v = 0; v < Board.N; v++)
                t.SetPixel(u, v, map[u, v] == Chroma.None ? new Color(0, 0, 0, .6f) : Neon.Of(map[u, v]));
            t.Apply();
        }

        /// <summary>End screen. buttons: (locKey, action) shown top to bottom.</summary>
        public void Over(string titleKey, Color color, string subtitle, int stars, params (string key, Action action)[] buttons)
        {
            _result.text = Loc.T(titleKey); _result.style.color = color; ApplyFont(_result, true);
            _overXp.text = "";
            _final.text = subtitle; ApplyFont(_final, true);
            _overStars.Clear();
            if (stars > 0) _overStars.Add(StarsRow(stars, 90));
            _overButtons.Clear();
            for (int i = 0; i < buttons.Length; i++)
            {
                var (key, action) = buttons[i];
                var b = Btn(key, action, i == 0 ? Neon.Cyan : i == 1 ? Neon.Yellow : Neon.Magenta, 520, 76, 26);
                ApplyFont(b, true);
                _overButtons.Add(b);
            }
            Show("over");
        }

        // =====================================================================
        void Update()
        {
            if (_root == null) return;
            float dt = Time.unscaledDeltaTime;
            _toastT += dt;
            float k = _toastT / .9f;
            _toast.style.opacity = k < .2f ? k / .2f : Mathf.Clamp01(1 - (k - .2f) / .8f);
            _toast.style.scale = new Scale(Vector3.one * (k < .2f ? Mathf.Lerp(.4f, 1.15f, k / .2f) : 1f));
            _toast.style.translate = new Translate(0, -Mathf.Max(0, k - .2f) * 50f);

            _fogT -= dt;
            _fog.style.opacity = Mathf.Clamp01(_fogT * 2f);
            _warnT -= dt;
            float w = _sudden ? 10f + 8f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : Mathf.Clamp01(_warnT / .35f) * 22f;
            if (!_sudden) BorderColor(_warn, Neon.Magenta);
            _warn.style.borderTopWidth = _warn.style.borderBottomWidth = _warn.style.borderLeftWidth = _warn.style.borderRightWidth = w;
            if (_sudden) _banner.style.opacity = .6f + .4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));

            _splatT += dt; _miniSplatT += dt;
            _splatScreen.style.opacity = _splatT < 2.2f ? Mathf.Clamp01(1.6f - _splatT * .7f) * .55f : 0;
            _splatScreen.style.scale = new Scale(Vector3.one * (1f + Mathf.Min(_splatT, .15f) * 2f));
            _splatMini.style.opacity = _miniSplatT < 1.5f ? 1f - _miniSplatT / 1.5f : 0;

            float pa = _pulseArrows > 0 ? 1f + .1f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 6f)) : 1f;
            _rotL.style.scale = _rotR.style.scale = new Scale(Vector3.one * pa);
        }

        // ---------- language / settings ----------
        void ApplyFont(TextElement el, bool localized)
        {
            var f = localized && Loc.IsRtl ? _arabic : _latin;
            el.style.unityFontDefinition = FontDefinition.FromFont(f);
            el.style.unityTextGenerator = TextGeneratorType.Advanced;
        }

        void RunRefreshers() { foreach (var r in _refreshers) r(); }

        void Relocalize()
        {
            foreach (var (el, key) in _localized) { el.text = Loc.T(key); ApplyFont(el, true); }
            foreach (var el in _numeric) ApplyFont(el, false);
            ApplyFont(_toast, true);
            _root.languageDirection = Loc.IsRtl ? LanguageDirection.RTL : LanguageDirection.LTR;
            _topBar.style.flexDirection = Loc.IsRtl ? FlexDirection.RowReverse : FlexDirection.Row;
            _meCard.style.alignItems = Loc.IsRtl ? Align.FlexEnd : Align.FlexStart;
            _oppCard.style.alignItems = Loc.IsRtl ? Align.FlexStart : Align.FlexEnd;
            RunRefreshers();
            if (_campaign.style.display == DisplayStyle.Flex) RefreshCampaign();
        }

        static Texture2D RadialTexture()
        {
            const int S = 128;
            var t = new Texture2D(S, S) { wrapMode = TextureWrapMode.Clamp };
            var fog = new Color(.1f, .04f, .23f);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(S / 2f, S / 2f)) / (S / 2f);
                fog.a = Mathf.SmoothStep(0f, .95f, (d - .15f) / .55f);
                t.SetPixel(x, y, fog);
            }
            t.Apply();
            return t;
        }
    }
}
