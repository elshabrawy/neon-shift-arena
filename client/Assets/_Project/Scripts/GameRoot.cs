using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NeonShift.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using PlayerInput = NeonShift.Core.PlayerInput;
using Pointer = UnityEngine.InputSystem.Pointer;
using Projector = NeonShift.Core.Projector;

namespace NeonShift.Client
{
    /// <summary>
    /// Single entry point: builds the scene in code and runs every mode —
    /// Splash → Menu → (VS AI | Online 1v1 | Campaign | Daily | Tutorial) → Game Over → Replay.
    /// Matches are the shared deterministic Simulation, clocked by the audio DSP clock.
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        enum Screen2 { Splash, Menu, Playing, Over, Replay }
        enum MatchKind { VsAi, Online, Campaign, Daily, Tutorial }

        const float PreRoll = 1.6f;

        Screen2 _screen;
        MatchKind _kind;
        Camera _cam;
        BeatSynth _synth;
        Voice _voice;
        SplashCube _splash;
        BoardView _board;
        GameUI _ui;
        Transform _stars;
        Material _starMat;
        Light[] _lights;
        Bloom _bloom; ChromaticAberration _ca; ColorAdjustments _adj;
        readonly NetClient _net = new NetClient();

        // match state
        Simulation _sim;
        Bot _bot;
        MatchConfig _config;
        uint _seed;
        int _me;
        LevelDef _level;
        int _world = -1, _levelIndex, _tutStep;
        readonly Queue<PlayerInput> _inputs = new Queue<PlayerInput>();
        readonly List<PlayerInput[]> _log = new List<PlayerInput[]>();
        readonly Dictionary<int, PlayerInput> _localOnline = new Dictionary<int, PlayerInput>();
        int _sentTick, _bestTick, _bestGain, _lastLensForPreview = -1;
        ulong _lastPreviewHash;
        bool _wasDanger, _said321;
        float _emoteCooldown, _dangerVoiceAt, _hintUntil;
        Vector2Int? _hintCol;
        int _hintsUsed;
        Color _rivalColor;

        // online extras: bot fallback when nobody is searching, private rooms, end-of-match rewards
        const float BotFallbackSeconds = 12f;
        float _searchStart = -1;
        bool _fakeOnline, _xpDoubled;
        string _botName = "", _roomCode = "", _overXpText = "";
        int _lastXp;

        // replay
        Simulation _replay;
        int _replayEnd;
        float _replayClock;
        bool _replayShot;

        // input
        Vector2 _pressPos; bool _pressing;
        Vector2Int? _hover;

        // =====================================================================
        void Awake()
        {
            Application.targetFrameRate = 60;
            UnityEngine.Screen.sleepTimeout = SleepTimeout.NeverSleep;

            _cam = new GameObject("Camera").AddComponent<Camera>();
            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.fieldOfView = 45; _cam.nearClipPlane = .1f; _cam.farClipPlane = 120;
            _cam.allowHDR = true;
            _cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            _cam.gameObject.AddComponent<AudioListener>();

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 16; RenderSettings.fogEndDistance = 45;
            _lights = new[] { AddLight(new Vector3(-6, 10, 6)), AddLight(new Vector3(8, 6, -6)) };
            var sun = new GameObject("Key").AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = .4f; sun.color = Neon.Hex("#b9a8ff");
            sun.transform.rotation = Quaternion.Euler(50, -30, 0);

            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            _bloom = profile.Add<Bloom>(true); _bloom.intensity.Override(1.4f); _bloom.threshold.Override(.85f); _bloom.scatter.Override(.7f);
            _ca = profile.Add<ChromaticAberration>(true); _ca.intensity.Override(0f);
            _adj = profile.Add<ColorAdjustments>(true); _adj.hueShift.Override(0f); _adj.saturation.Override(10f);
            var vig = profile.Add<Vignette>(true); vig.intensity.Override(.35f); vig.color.Override(Color.black);
            var tm = profile.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.Neutral);
            volume.profile = profile;

            _starMat = new Material(Neon.Unlit(Color.white));
            _stars = Neon.MeshObject("Stars", Neon.StarField(1500, 45f, 7), _starMat, null).transform;

            var audio = new GameObject("Synth"); audio.AddComponent<AudioSource>();
            _synth = audio.AddComponent<BeatSynth>();
            _voice = new GameObject("Voice").AddComponent<Voice>();
            new GameObject("Ads").AddComponent<Ads>();

            _splash = new GameObject("SplashCube").AddComponent<SplashCube>();
            _splash.Synth = _synth;
            _board = new GameObject("Board").AddComponent<BoardView>();
            _board.Cam = _cam; _board.Synth = _synth;
            _board.gameObject.SetActive(false);

            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();
            var uiGo = new GameObject("UI");
            uiGo.AddComponent<UIDocument>().panelSettings = Resources.Load<PanelSettings>("NeonPanel");
            _ui = uiGo.AddComponent<GameUI>();
            _ui.OnVsAi = () => { _fakeOnline = false; StartMatch(MatchKind.VsAi); };
            _ui.OnDaily = () => StartMatch(MatchKind.Daily);
            _ui.OnTutorial = () => { _tutStep = 0; StartMatch(MatchKind.Tutorial); };
            _ui.OnLevel = (w, i) => { _world = w; _levelIndex = i; StartMatch(MatchKind.Campaign); };
            _ui.OnOnline = host => { _net.FindMatch(host, Settings.Me); _ui.OnlineStatus("searching"); _searchStart = Time.time; };
            _ui.OnCreateRoom = () => { _searchStart = -1; _net.CreateRoom(Settings.ServerAddress, Settings.Me); _ui.OnlineStatus("searching"); };
            _ui.OnJoinRoom = code => { if (code.Length == 0) return; _searchStart = -1; _net.JoinRoom(Settings.ServerAddress, Settings.Me, code); _ui.OnlineStatus("searching"); };
            _ui.OnShareRoom = () => ShareText(Loc.F("shareRoom", _roomCode));
            _net.OnRoomCode = code => { _roomCode = code; _ui.RoomCode(code); };
            _net.OnRating = (rating, delta, season) =>
            {
                Progress.Rating = rating; Progress.Season = season;
                if (delta != 0 && _screen == Screen2.Over && _kind == MatchKind.Online)
                    _ui.OverXp(_overXpText + "\n" + Loc.F("ratingDelta", (delta > 0 ? "+" : "") + delta, Progress.TierName(rating)));
            };
            _ui.OnLeaderboard = () => _ui.ShowLeaderboard();
            _ui.OnLbQuery = (kind, country) =>
                _net.Request(Settings.ServerAddress, Settings.Me, NeonShift.Protocol.Lockstep.Query(kind, Settings.Today, country ? Settings.Country : ""));
            _net.OnBoard = (kind, entries) => _ui.SetBoard(kind, entries);
            _ui.OnCancelOnline = () => { _net.Stop(); _searchStart = -1; };
            _ui.OnBackToMenu = ToMenu;
            _ui.OnRotL = () => Push(ActionType.LensLeft); _ui.OnRotR = () => Push(ActionType.LensRight);
            _ui.OnShield = () => Push(ActionType.Shield); _ui.OnOverdrive = () => Push(ActionType.Overdrive);
            _ui.OnEmote = SendEmote; _ui.OnHint = ShowHint;
            _ui.OnSettingsChanged = ApplyTheme;
            _net.OnEmote = k => { _ui.SplatScreen(Neon.Of(Settings.SignatureColors[k % 6])); _synth.Sfx(300, .25f, .12f, 900, 4); };

            ApplyTheme();
            _screen = Screen2.Splash;
        }

        static Light AddLight(Vector3 pos)
        {
            var l = new GameObject("Light").AddComponent<Light>();
            l.type = LightType.Point; l.range = 40; l.intensity = 60;
            l.transform.position = pos;
            return l;
        }

        void ApplyTheme()
        {
            Neon.ClearCache();
            _cam.backgroundColor = Neon.Bg;
            RenderSettings.fogColor = Neon.Bg;
            RenderSettings.ambientLight = Neon.Ambient;
            _lights[0].color = Neon.Magenta; _lights[1].color = Neon.Cyan;
            _starMat.SetColor("_BaseColor", Neon.Stars * 1.5f);
            _board.BuildDeco();
            if (_sim != null) _board.Sync(_sim.Players[_me].Grid, true);
        }

        static uint Fnv(string s) { uint h = 2166136261; foreach (char c in s) { h ^= c; h *= 16777619; } return h | 1; }

        void Push(ActionType a) { if (_screen == Screen2.Playing) _inputs.Enqueue(PlayerInput.Of(a)); }

        // =====================================================================
        // flow
        void ToMenu()
        {
            _net.LeaveMatch();
            _screen = Screen2.Menu;
            _sim = null;
            _board.gameObject.SetActive(false);
            _board.AutoOrbit = false;
            _splash.gameObject.SetActive(true);
            _synth.Overdrive = _synth.SuddenDeath = false;
            Time.timeScale = 1;
            _searchStart = -1;
            _fakeOnline = false;
            int reward = Settings.TutorialDone ? Progress.ClaimDailyReward() : 0;
            _ui.Show("menu");
            if (reward > 0)
            {
                _ui.Toast(Loc.F("dailyReward", reward, Progress.LoginStreak), Neon.Yellow);
                _synth.Sfx(784, .4f, .1f, 1568, 3);
                Haptics.Play(Haptics.Kind.Medium);
            }
        }

        /// <summary>Nobody else is searching: start a clearly labelled practice match against a bot at your rating.</summary>
        void StartBotFallback()
        {
            _net.Stop();
            _searchStart = -1;
            _fakeOnline = true;
            _botName = Loc.T("practiceRival");
            StartMatch(MatchKind.VsAi);
            _ui.Hint("noRivalFound");
        }

        void ShareText(string text)
        {
            if (!Share.Text(text)) _ui.Toast(Loc.T("copied"), Neon.Cyan);
        }

        static string StarsText(int stars) => new string('★', Mathf.Clamp(stars, 0, 3)) + new string('☆', 3 - Mathf.Clamp(stars, 0, 3));

        void StartMatch(MatchKind kind)
        {
            _kind = kind;
            _seed = (uint)Environment.TickCount | 1;
            _me = 0;
            switch (kind)
            {
                case MatchKind.VsAi: _config = MatchConfig.Versus(); _level = null; break;
                case MatchKind.Online: _seed = _net.Seed; _me = _net.MyIndex; _config = MatchConfig.Versus(); _level = null; break;
                case MatchKind.Campaign: _level = Campaign.Get(_world, _levelIndex); _config = MatchConfig.ForLevel(_level); _seed = Fnv(_level.Id); break;
                case MatchKind.Daily: _level = Campaign.Daily(Settings.Today); _config = MatchConfig.ForLevel(_level); _seed = (uint)Settings.Today; break;
                case MatchKind.Tutorial: _level = Campaign.Tutorial(_tutStep); _config = MatchConfig.ForLevel(_level); break;
            }
            _sim = new Simulation(_seed, _config);
            // bot fallback plays at roughly your ranked level
            int botLevel = _fakeOnline ? (Progress.Rating < 950 ? 0 : Progress.Rating < 1150 ? 1 : 2) : _ui.Difficulty;
            _bot = kind == MatchKind.VsAi ? new Bot(_seed * 2654435761u, botLevel) : null;

            // rival signature colour tints the junk you receive
            if (kind == MatchKind.Online)
                _rivalColor = Neon.Of(Settings.SignatureColors[(_me == 0 ? _net.Sig1 : _net.Sig0) % 6]);
            else
                _rivalColor = Neon.Of(Settings.SignatureColors[(Settings.Signature + 1 + (int)(_seed % 5)) % 6]);
            Neon.StaticTint = _rivalColor;
            Neon.ClearCache();

            _inputs.Clear(); _log.Clear(); _localOnline.Clear();
            _sentTick = 0; _bestTick = -1; _bestGain = 0; _wasDanger = false; _said321 = false; _lastPreviewHash = 0; _lastLensForPreview = -1;
            _hintCol = null; _hintsUsed = 0;
            _synth.ResetClock();
            _synth.Overdrive = _synth.SuddenDeath = false;
            _splash.gameObject.SetActive(false);
            _board.gameObject.SetActive(true);
            _board.AutoOrbit = false;
            _board.ResetView();
            _board.Sync(_sim.Players[_me].Grid, true);
            for (int i = 0; i < _me; i++) _board.Rotate(0);

            bool solo = _config.Solo;
            _ui.Show("hud");
            _ui.SetupHud(solo, kind == MatchKind.Campaign || kind == MatchKind.Daily, kind != MatchKind.Tutorial);
            if (kind == MatchKind.Online) _ui.RivalName(_net.RivalName);
            else if (kind == MatchKind.VsAi && _fakeOnline) _ui.RivalName(_botName);
            _ui.Hint(_level != null ? _level.HintKey : "");
            _ui.PulseArrows(kind == MatchKind.Tutorial && _tutStep == 2);
            _screen = Screen2.Playing;
        }

        // =====================================================================
        void Update()
        {
            float pulse = _synth.Pulse;
            _stars.Rotate(0, Time.unscaledDeltaTime * 1.2f, 0);
            bool sudden = _sim != null && _sim.SuddenDeath && _screen == Screen2.Playing;
            _bloom.intensity.value = (sudden ? 1.7f : 1.3f) + pulse * .6f;
            _ca.intensity.value = Mathf.Lerp(_ca.intensity.value, sudden ? .25f : 0f, Time.unscaledDeltaTime * 4f);
            _emoteCooldown -= Time.deltaTime;
            _net.Poll();

            switch (_screen)
            {
                case Screen2.Splash:
                    SplashCamera(1.2f);
                    _ui.Splash(_splash.T, SplashCube.AssembleTime, _splash.Assembled);
                    if (_splash.Assembled && AnyPress())
                    {
                        ToMenu();
                        if (!Settings.TutorialDone) { Settings.TutorialDone = true; _tutStep = 0; StartMatch(MatchKind.Tutorial); }
                    }
                    break;
                case Screen2.Menu:
                    SplashCamera(-.6f);
                    _ui.MenuIdle();
                    if (_net.St == NetClient.State.Playing) { _searchStart = -1; _fakeOnline = false; StartMatch(MatchKind.Online); }
                    else if (_searchStart > 0 && _net.St == NetClient.State.Waiting && Time.time - _searchStart > BotFallbackSeconds) StartBotFallback();
                    else if (_net.St == NetClient.State.Failed) { _ui.OnlineStatus("noServer"); _ui.LbStatus("noServer"); _net.Stop(); }
                    break;
                case Screen2.Playing:
                    GameInput();
                    RunMatch();
                    break;
                case Screen2.Replay:
                    RunReplay();
                    break;
            }
        }

        void SplashCamera(float y)
        {
            _splash.transform.position = Vector3.Lerp(_splash.transform.position, new Vector3(0, y, 0), Time.deltaTime * 3f);
            _cam.transform.position = new Vector3(0, 1.5f, _cam.aspect < 1 ? 16f : 11f);
            _cam.transform.LookAt(new Vector3(0, y, 0));
            _cam.backgroundColor = Neon.Bg;
        }

        static bool AnyPress() =>
            (Pointer.current != null && Pointer.current.press.wasPressedThisFrame) ||
            (Keyboard.current != null && Keyboard.current.anyKey.wasPressedThisFrame);

        void GameInput()
        {
            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.qKey.wasPressedThisFrame || kb.leftArrowKey.wasPressedThisFrame) Push(ActionType.LensLeft);
                if (kb.eKey.wasPressedThisFrame || kb.rightArrowKey.wasPressedThisFrame) Push(ActionType.LensRight);
                if (kb.spaceKey.wasPressedThisFrame) Push(ActionType.Overdrive);
                if (kb.sKey.wasPressedThisFrame) Push(ActionType.Shield);
                if (kb.escapeKey.wasPressedThisFrame) ToMenu();
            }

            var ptr = Pointer.current;
            if (ptr == null) return;
            var pos = ptr.position.ReadValue();
            bool overUi = _ui.IsOverUI(pos);
            _hover = overUi ? null : _board.Pick(pos);

            if (ptr.press.wasPressedThisFrame && !overUi) { _pressing = true; _pressPos = pos; }
            if (ptr.press.wasReleasedThisFrame && _pressing)
            {
                _pressing = false;
                float dx = pos.x - _pressPos.x;
                if (Mathf.Abs(dx) > UnityEngine.Screen.width * .06f) Push(dx > 0 ? ActionType.LensRight : ActionType.LensLeft);
                else
                {
                    // drop where the finger was released (drag-to-aim on touch)
                    var col = _board.Pick(pos) ?? _board.Pick(_pressPos);
                    if (col.HasValue) _inputs.Enqueue(PlayerInput.Place(col.Value.x, col.Value.y));
                }
            }
        }

        // =====================================================================
        void RunMatch()
        {
            double t = _synth.Time - PreRoll;
            if (t < 0)
            {
                if (!_said321 && _kind != MatchKind.Tutorial) { _said321 = true; _ui.Toast(Loc.T("ready"), Neon.Cyan); _voice.Say("go", true); }
                return;
            }
            int clock = (int)(t * Simulation.TickRate);
            int steps = 0;

            if (_kind == MatchKind.Online)
            {
                if (_net.St == NetClient.State.RivalLeft || _net.St == NetClient.State.Failed)
                {
                    _ui.Toast(Loc.T("disconnected"), Neon.Magenta);
                    Finish(win: true);
                    return;
                }
                while (_sentTick < clock + NeonShift.Protocol.Lockstep.InputDelayTicks)
                {
                    _sentTick++;
                    var inp = _inputs.Count > 0 ? _inputs.Dequeue() : default;
                    _localOnline[_sentTick] = inp;
                    _net.SendInput(_sentTick, inp);
                }
                while (steps++ < 8 && !_sim.Over && _sim.Tick < clock)
                {
                    int next = _sim.Tick + 1;
                    if (!_localOnline.TryGetValue(next, out var mine) || !_net.TryTakeRemote(next, out var theirs)) break;
                    _localOnline.Remove(next);
                    Step(_me == 0 ? mine : theirs, _me == 0 ? theirs : mine);
                }
            }
            else
            {
                while (_sim.Tick < clock && !_sim.Over && steps++ < 8)
                {
                    var mine = _inputs.Count > 0 ? _inputs.Dequeue() : default;
                    var other = _bot != null ? _bot.Think(_sim, 1) : default;
                    Step(mine, other);
                    if (_screen != Screen2.Playing) return;
                }
            }
            if (_screen != Screen2.Playing || _sim == null) return;

            var me = _sim.Players[_me];
            _board.Sync(me.Grid);
            _board.ShowGhost(me.Grid, _hover, me.Queue[0]);
            if (_kind == MatchKind.Tutorial) _board.Marker(TutorialMarker(), Neon.Yellow);
            else _board.Marker(Time.time < _hintUntil ? _hintCol : null, Neon.Yellow);

            bool od = me.InOverdrive(_sim.Tick);
            _synth.Overdrive = od;
            _synth.SuddenDeath = _sim.SuddenDeath;
            _adj.hueShift.value = Mathf.Lerp(_adj.hueShift.value, od ? 120f : 0f, Time.deltaTime * 5f);

            if (_board.Danger && !_wasDanger && Time.time > _dangerVoiceAt)
            {
                _voice.Say("danger", true); _ui.Toast(Loc.T("danger"), Color.red); _dangerVoiceAt = Time.time + 5f;
            }
            _wasDanger = _board.Danger;

            if (!_config.Solo)
            {
                ulong h = me.Grid.Hash();
                if (h != _lastPreviewHash || me.Lens != _lastLensForPreview)
                {
                    _lastPreviewHash = h; _lastLensForPreview = me.Lens;
                    _ui.Previews(Projector.Project(me.Grid, (Lens)((me.Lens + 1) & 3)), Projector.Project(me.Grid, (Lens)((me.Lens + 3) & 3)));
                }
            }
            _ui.Hud(_sim, _me);
        }

        void Step(PlayerInput p0, PlayerInput p1)
        {
            _log.Add(new[] { p0, p1 });
            int before = _sim.Players[_me].Score;
            _sim.Step(p0, p1);
            int gained = _sim.Players[_me].Score - before;
            if (gained > _bestGain) { _bestGain = gained; _bestTick = _sim.Tick; }
            foreach (var e in _sim.Events) OnEvent(e, live: true);
        }

        Vector2Int? TutorialMarker()
        {
            switch (_tutStep)
            {
                case 0: return new Vector2Int(2, 2);
                case 1: return new Vector2Int(3, 2);
                case 3: return new Vector2Int(5, 3);
                default: return null;
            }
        }

        // =====================================================================
        // events → feel (VFX, sound, voice, UI)
        void OnEvent(MatchEvent e, bool live)
        {
            bool mine = e.Player == _me;
            var me = _sim.Players[_me];
            switch (e.Kind)
            {
                case EventKind.Placed when mine:
                    _synth.Sfx(300 + e.A * 60, .08f, .12f);
                    _board.Drop(e.Pos, (Chroma)e.B);
                    if (live) Haptics.Play(Haptics.Kind.Light);
                    if (live && _kind == MatchKind.Tutorial && _tutStep == 0) StartCoroutine(NextTutorial());
                    break;

                case EventKind.Clear when mine:
                {
                    bool prism = e.B > 0;
                    int combo = _sim.Players[_me].Combo;
                    string txt = Loc.T(e.Clear.Bombs > 0 ? "boom" : prism ? "prism" : "chroma");
                    if (e.OnBeat) txt += "  ♪ " + Loc.T("onBeat");
                    if (combo > 1) txt += $"  x{combo}";
                    _ui.Toast(txt, prism ? Color.white : Neon.Yellow);
                    _board.Sync(me.Grid);
                    _board.Burst(e.Clear);
                    _board.Shake(prism || e.Clear.Bombs > 0 ? .55f : .3f);
                    _board.Tint(e.Clear.CellColors.Count > 0 ? Neon.Of(e.Clear.CellColors[0]) : Color.white);
                    _ca.intensity.value = prism ? 1f : .6f;
                    // combo notes climb the scale
                    float root = 392f * Mathf.Pow(2f, Mathf.Min(combo - 1, 7) * 2f / 12f);
                    _synth.Sfx(root, .35f, .1f, root * 2, 1); _synth.Sfx(root * 1.26f, .35f, .08f); _synth.Sfx(root * 1.5f, .45f, .08f);
                    if (live)
                    {
                        _voice.Say(e.Clear.Bombs > 0 ? "bomb" : prism ? "prism" : combo >= 3 ? "combo" : e.OnBeat ? "onbeat" : "chroma");
                        if (prism || e.Clear.Bombs > 0) StartCoroutine(HitStop());
                        Haptics.Play(prism || e.Clear.Bombs > 0 || combo >= 3 ? Haptics.Kind.Heavy : Haptics.Kind.Medium);
                    }
                    break;
                }
                case EventKind.Clear when !mine:
                    if (live && _kind == MatchKind.VsAi && e.A >= 2 && UnityEngine.Random.value < .4f) StartCoroutine(BotEmote());
                    break;

                case EventKind.LensShift when mine:
                    _board.Rotate(e.A); _synth.Sfx(200, .4f, .08f, 1200, 2);
                    if (!_config.Solo)
                    {
                        _ui.Toast(Loc.T("shift"), Neon.Magenta);
                        _board.PaintComet(new Vector2(Loc.IsRtl ? .08f : .92f, .72f), true, Neon.Of(Settings.SignatureColor));
                    }
                    if (live && _kind == MatchKind.Tutorial && _tutStep == 2) StartCoroutine(NextTutorial());
                    break;
                case EventKind.LensCooling when mine:
                    _ui.Toast(Loc.T("cooling"), Color.gray); break;
                case EventKind.Incoming when mine:
                    _ui.Warn(); _synth.Sfx(880, .12f, .05f, 440, 1);
                    if (live) Haptics.Play(Haptics.Kind.Medium);
                    if (e.A == (int)EffectKind.Paint) _board.PaintComet(new Vector2(Loc.IsRtl ? .92f : .08f, .72f), false, _rivalColor);
                    break;
                case EventKind.StaticHit when mine:
                    _synth.Sfx(90, .3f, .15f, 0, 1); _board.Shake(.15f); break;
                case EventKind.Fog when mine:
                    _ui.Fog(4f); _ui.Toast(Loc.T("fog"), Neon.Hex("#b9a8ff")); break;
                case EventKind.ForcedShift when mine:
                    _board.Rotate(e.A); _ui.Toast(Loc.T("forced"), Neon.Yellow); break;
                case EventKind.Painted when mine && e.A > 0:
                    _board.Flash(); _ui.Toast($"{Loc.T("painted")} x{e.A}", _rivalColor); if (live) Haptics.Play(Haptics.Kind.Medium); break;
                case EventKind.PaintCombo when mine:
                    _ui.Toast(Loc.F("paintCombo", e.B), Neon.Magenta); if (live) _voice.Say("paint", true);
                    _synth.Sfx(660, .5f, .1f, 1320, 3);
                    break;
                case EventKind.ShieldUp when mine:
                    _ui.Toast(Loc.T("shieldUp"), Neon.Magenta); if (live) _voice.Say("shield"); break;
                case EventKind.ShieldBlocked when mine:
                    _ui.Toast(Loc.T("blocked"), Neon.Magenta); break;
                case EventKind.Overdrive when mine:
                    _ui.Toast(Loc.T("overdrive"), Neon.Yellow); _synth.Sfx(110, .8f, .2f, 880, 2); if (live) _voice.Say("overdrive", true); break;
                case EventKind.SuddenDeath:
                    _ui.SuddenDeath(true); _ui.Toast(Loc.T("sudden"), Color.red); if (live) _voice.Say("sudden", true);
                    _synth.Sfx(70, 1.2f, .25f, 40, 2);
                    break;
                case EventKind.BoardFull when mine:
                    _ui.Toast(Loc.T("full"), Color.red); break;
                case EventKind.GameOver when live:
                    if (_kind == MatchKind.Tutorial) { if (e.A == _me) StartCoroutine(NextTutorial()); }
                    else Finish(e.A == _me);
                    break;
            }
        }

        IEnumerator HitStop()
        {
            Time.timeScale = .05f;
            yield return new WaitForSecondsRealtime(.08f);
            if (_screen == Screen2.Playing || _screen == Screen2.Replay) Time.timeScale = 1f;
        }

        IEnumerator BotEmote()
        {
            yield return new WaitForSeconds(.8f);
            if (_screen == Screen2.Playing) { _ui.SplatScreen(_rivalColor); _synth.Sfx(300, .25f, .12f, 900, 4); }
        }

        void SendEmote()
        {
            if (_emoteCooldown > 0 || _screen != Screen2.Playing) return;
            _emoteCooldown = 2.5f;
            var c = Neon.Of(Settings.SignatureColor);
            _ui.SplatRival(c);
            _board.PaintComet(new Vector2(Loc.IsRtl ? .08f : .92f, .72f), true, c);
            _synth.Sfx(500, .25f, .12f, 1500, 4);
            if (_kind == MatchKind.Online) _net.SendEmote((byte)Settings.Signature);
            else if (_kind == MatchKind.VsAi && UnityEngine.Random.value < .5f) StartCoroutine(BotEmote());
        }

        void ShowHint()
        {
            // first hint per level is free; more hints cost a rewarded ad
            if (_hintsUsed++ > 0 && Ads.I != null) { Ads.I.ShowRewarded(ShowHintNow); return; }
            ShowHintNow();
        }

        void ShowHintNow()
        {
            if (_sim == null || _level == null) return;
            var me = _sim.Players[_me];
            var queue = new List<Chroma>(me.Queue);
            for (int i = me.ScriptIndex; i < _level.Queue.Length; i++) queue.Add(_level.Queue[i]);
            var plan = Solver.Solve(me.Grid, queue, 0, me.Rows, _level.GoalRows, _level.MaxDrops - me.Drops, 60_000);
            if (plan == null || plan.Count == 0) { _ui.Toast(Loc.T("failed"), Color.gray); return; }
            _hintCol = new Vector2Int(plan[0].X, plan[0].Z);
            _hintUntil = Time.time + 3f;
        }

        IEnumerator NextTutorial()
        {
            int step = _tutStep;
            _ui.Toast("✓", Neon.Cyan);
            _synth.Sfx(784, .4f, .1f, 1568, 3);
            yield return new WaitForSeconds(1.2f);
            if (_screen != Screen2.Playing || _kind != MatchKind.Tutorial || _tutStep != step) yield break;
            _tutStep++;
            if (_tutStep > 3)
            {
                Settings.TutorialDone = true;
                _ui.Toast(Loc.T("tut_done"), Neon.Yellow);
                _voice.Say("level", true);
                yield return new WaitForSeconds(1.5f);
                ToMenu();
            }
            else StartMatch(MatchKind.Tutorial);
        }

        // =====================================================================
        /// <param name="afterReplay">true when coming back from the best-moment replay: show the screen again, no rewards/ads/submits.</param>
        void Finish(bool win, bool afterReplay = false)
        {
            _screen = Screen2.Over;
            _synth.Overdrive = _synth.SuddenDeath = false;
            _ui.SuddenDeath(false);
            Time.timeScale = 1;
            var me = _sim.Players[_me]; var rival = _sim.Players[1 - _me];
            if (_kind == MatchKind.Online) _net.LeaveMatch();
            bool online = _kind == MatchKind.Online || _fakeOnline;
            int stars = win && _level != null ? _level.Stars(me.Drops) : 0;

            if (!afterReplay)
            {
                Progress.CountMatch();
                Ads.I?.OnMatchFinished(win);
                if (win) Haptics.Play(Haptics.Kind.Heavy);
                _xpDoubled = false;
                _lastXp = Progress.MatchXp(win, _kind == MatchKind.Online, stars);
                _overXpText = GrantXp(_lastXp);
            }

            var buttons = new List<(string, Action)>();
            string share;
            switch (_kind)
            {
                case MatchKind.Campaign:
                {
                    if (win && !afterReplay) { Settings.SetStars(_level.Id, stars); _voice.Say("level", true); }
                    else if (!afterReplay) _voice.Say("lose", true);
                    bool hasNext = _levelIndex + 1 < Campaign.LevelsPerWorld || _world + 1 < Campaign.Worlds;
                    if (win && hasNext) buttons.Add(("next", () =>
                    {
                        if (++_levelIndex >= Campaign.LevelsPerWorld) { _levelIndex = 0; _world++; }
                        StartMatch(MatchKind.Campaign);
                    }));
                    buttons.Add(("retry", () => StartMatch(MatchKind.Campaign)));
                    if (win) buttons.Add(("replay", StartReplay));
                    share = win ? Loc.F("shareLevel", _level.Id.ToUpperInvariant(), StarsText(stars)) : null;
                    AddRewardButtons(buttons, share);
                    _ui.Over(win ? "levelClear" : "failed", win ? Neon.Cyan : Neon.Magenta,
                             $"{_level.Id.ToUpperInvariant()}   {me.Score:N0}", stars, buttons.ToArray());
                    break;
                }
                case MatchKind.Daily:
                    if (win && !afterReplay)
                    {
                        Settings.DailyWon(Settings.Today, me.Drops); _voice.Say("level", true);
                        var moves = new List<(byte, byte)>();
                        foreach (var step in _log) if (step[0].Action == ActionType.Place) moves.Add((step[0].X, step[0].Z));
                        _net.Request(Settings.ServerAddress, Settings.Me, NeonShift.Protocol.Lockstep.DailySubmit(Settings.Today, moves));
                    }
                    else if (!afterReplay) _voice.Say("lose", true);
                    buttons.Add(("retry", () => StartMatch(MatchKind.Daily)));
                    buttons.Add(("replay", StartReplay));
                    share = win ? Loc.F("shareDaily", DateTime.Now.ToString("yyyy-MM-dd"), StarsText(stars), me.Drops, Settings.Streak) : null;
                    AddRewardButtons(buttons, share);
                    _ui.Over(win ? "levelClear" : "failed", win ? Neon.Cyan : Neon.Magenta,
                             Loc.F("dailyInfo", Settings.DailyBest(Settings.Today), Settings.Streak), stars, buttons.ToArray());
                    break;
                default:
                    if (!afterReplay) _voice.Say(win ? "win" : "lose", true);
                    buttons.Add(("replay", StartReplay));
                    if (online) buttons.Add(("online", () => { ToMenu(); _ui.Show("online"); }));
                    else buttons.Add(("again", () => StartMatch(MatchKind.VsAi)));
                    share = Loc.F("shareMatch", me.Score.ToString("N0"), win ? "🏆" : "");
                    AddRewardButtons(buttons, share);
                    _ui.Over(win ? "win" : "lose", win ? Neon.Cyan : Neon.Magenta, $"{me.Score:N0}  —  {rival.Score:N0}", 0, buttons.ToArray());
                    break;
            }
            _ui.OverXp(_overXpText);
        }

        /// <summary>Share + "watch an ad for double XP" + menu, added to every end screen.</summary>
        void AddRewardButtons(List<(string, Action)> buttons, string share)
        {
            if (share != null) buttons.Add(("share", () => ShareText(share)));
            if (!_xpDoubled && Ads.I != null && Ads.I.RewardedAvailable)
                buttons.Add(("doubleXp", () =>
                {
                    if (_xpDoubled) return;
                    Ads.I.ShowRewarded(() =>
                    {
                        _xpDoubled = true;
                        _overXpText = GrantXp(_lastXp);
                        _ui.OverXp(_overXpText);
                    });
                }));
            buttons.Add(("menu", ToMenu));
        }

        /// <summary>Adds XP and returns the end-screen line ("+80 XP", level up, theme unlocks).</summary>
        string GrantXp(int amount)
        {
            int before = Progress.Level;
            int ups = Progress.AddXp(amount, out int added);
            string text = Loc.F("xpGain", added);
            if (ups > 0)
            {
                text += "   " + Loc.F("levelUp", Progress.Level);
                for (int t = 0; t < Progress.ThemeCount; t++)
                {
                    int at = Progress.ThemeUnlockAt(t);
                    if (at > before && at <= Progress.Level) text += "\n" + Loc.F("unlockedTheme", Loc.T(Neon.ThemeKeys[t]));
                }
                _voice.Say("level", true);
            }
            return text;
        }

        // =====================================================================
        // Best-moment replay: the match is deterministic, so we re-simulate from the seed + input log.
        void StartReplay()
        {
            if (_log.Count == 0) return;
            int best = _bestTick > 0 ? _bestTick : _log.Count;
            int from = Mathf.Max(0, best - 5 * Simulation.TickRate);
            _replayEnd = Mathf.Min(_log.Count, best + 2 * Simulation.TickRate);
            _replay = new Simulation(_seed, _config);
            for (int i = 0; i < from; i++) _replay.Step(_log[i][0], _log[i][1]);
            var keep = _sim;
            _sim = _replay;   // OnEvent reads _sim
            _board.ResetView();
            _board.FollowLens(_replay.Players[_me].Lens);
            _board.Sync(_replay.Players[_me].Grid, true);
            _board.AutoOrbit = true;
            _replayClock = 0; _replayShot = false;
            _ui.Show("replay");
            _ui.Banner("bestMoment");
            _screen = Screen2.Replay;
            _replayKeep = keep;
        }
        Simulation _replayKeep;

        void RunReplay()
        {
            _replayClock += Time.deltaTime;
            int target = Mathf.Min(_replayEnd, _replay.Tick + Mathf.Max(0, (int)(_replayClock * Simulation.TickRate) - 0));
            _replayClock -= (target - _replay.Tick) / (float)Simulation.TickRate;
            while (_replay.Tick < target)
            {
                var inp = _log[_replay.Tick];
                _replay.Step(inp[0], inp[1]);
                foreach (var e in _replay.Events) OnEvent(e, live: false);
                if (_replay.Tick == _bestTick && !_replayShot) { _replayShot = true; StartCoroutine(SaveShot()); }
            }
            _board.Sync(_replay.Players[_me].Grid);
            _board.ShowGhost(_replay.Players[_me].Grid, null, Chroma.None);
            if (_replay.Tick >= _replayEnd)
            {
                _board.AutoOrbit = false;
                _sim = _replayKeep;
                _ui.Banner("");
                Finish(_sim.Winner == _me, afterReplay: true);
            }
        }

        IEnumerator SaveShot()
        {
            yield return new WaitForEndOfFrame();
            string dir = Application.isMobilePlatform ? Application.persistentDataPath
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Neon Shift");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, $"NeonShift_{DateTime.Now:yyyyMMdd_HHmmss}.png");
            ScreenCapture.CaptureScreenshot(path);
            yield return new WaitForSecondsRealtime(.3f);
            _ui.Toast(Loc.F("saved", dir), Neon.Cyan);
        }

        void OnApplicationQuit() => _net.Stop();
    }
}
