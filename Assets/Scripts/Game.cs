using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TableTennis
{
    /// <summary>Runs a match and shows it: reads the keys, moves ball, players and camera, and answers what happens.</summary>
    public sealed class Game : MonoBehaviour
    {
        public static readonly Color TopColor = new Color(1, .63f, .30f), CutColor = new Color(.49f, .94f, 1), SideColor = new Color(.84f, .61f, 1), PlainColor = new Color(1, .97f, .88f);
        static readonly int[] Formats = { 1, 3, 5 };
        static readonly string[] FormatNames = { "단판", "3판 2선승", "5판 3선승" };

        public Figure near, far;
        public Transform ball, net;
        public TrailRenderer trail;
        public ParticleSystem spark, dust;
        public Camera view;
        public Hud hud;
        public Sounds sounds;

        [Tooltip("Both sides are played by the computer.")] public bool watch;
        [Range(0, 2)] public int level;
        [Range(0, 2)] public int format;

        public Match Current => match;
        Match match;
        Cpu cpu, stand;
        readonly Charge charge = new Charge();
        readonly Order[] orders = new Order[2];
        float tempo = 1, freeze, shake, netSway, zoom;
        bool started, paused;
        Vector3 eye;
        const float Fov = 38;

        void Start()
        {
#if !UNITY_WEBGL
            Application.targetFrameRate = 60; // a browser sets its own pace
#endif
            if (Application.isMobilePlatform) Lighten();
            hud.Build();
            OpenMenu();
        }

        /// <summary>A phone draws the same hall with fewer and coarser shadows.</summary>
        void Lighten()
        {
            if (GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset p)
            {
                p.mainLightShadowmapResolution = 1024;
                p.msaaSampleCount = 2;
            }
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type != LightType.Directional) l.shadows = LightShadows.None;
            view.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.None;
        }

        void OpenMenu()
        {
            started = paused = false;
            NewMatch(Level.All[1]);
            hud.Say("", "", -1);
            hud.Hint("");
            ShowMenu();
        }

        void ShowMenu() => hud.Menu(true, "1인 · " + Level.All[level].name, FormatNames[format]);

        void NewMatch(Level mine)
        {
            var theirs = Level.All[level];
            var random = new System.Random();
            bool alone = watch || !started;
            match = new Match(random.NextDouble, new[] { alone ? mine.speed : 1, theirs.speed }, new[] { alone ? mine.reaction : .12, theirs.reaction }, Formats[format]);
            cpu = new Cpu(1, theirs, random.NextDouble);
            stand = new Cpu(0, mine, random.NextDouble);
            tempo = (float)theirs.tempo;
            near.Place(match.players[0]);
            far.Place(match.players[1]);
            trail.Clear();
            freeze = 0;
        }

        public void Begin()
        {
            started = true;
            paused = false;
            NewMatch(Level.All[level]);
            hud.Menu(false, "", "");
            hud.Say("", "", -1);
        }

        void Update()
        {
            var k = Keyboard.current;
            if (k != null) Commands(k);
            float dt = Mathf.Min(Time.deltaTime, .1f) * tempo;
            if (paused) dt = 0;
            else if (freeze > 0) { freeze -= Time.deltaTime; dt = 0; }
            bool person = started && !watch;
            if (dt > 0)
            {
                orders[0] = person ? charge.Read(match, ReadKeys(k)) : stand.Think(match, dt);
                orders[1] = cpu.Think(match, dt);
                foreach (var e in match.Update(dt, orders)) Handle(e);
                if (!started && match.phase == Phase.Over) NewMatch(Level.All[1]);
                var loading = !person || !charge.Loading ? Shot.None : charge.wayY > 0 ? Shot.Drive : charge.wayY < 0 ? Shot.Cut : Shot.Side;
                near.Follow(match, dt, loading);
                far.Follow(match, dt, Shot.None);
                DrawBall(dt);
            }
            MoveCamera();
            hud.Draw(started ? match : null, charge, person, view, near.pelvis.position - Vector3.up * .8f);
            if (started && !paused) hud.Hint(match.phase == Phase.Over ? "Space 다시 하기 · Esc 메뉴" : person && match.phase == Phase.Serve && match.Server == 0 ? "내 서브 · 화살표를 눌렀다 떼세요 (C를 함께 누르면 긴 서브)" : match.rally >= 5 && match.phase == Phase.Rally ? $"랠리 {match.rally}" : "");
        }

        static Keys ReadKeys(Keyboard k)
        {
            if (k == null) return new Keys();
            bool On(UnityEngine.InputSystem.Controls.KeyControl a, UnityEngine.InputSystem.Controls.KeyControl b) => a.isPressed || b.isPressed || a.wasPressedThisFrame || b.wasPressedThisFrame;
            return new Keys
            {
                left = On(k.leftArrowKey, k.aKey), right = On(k.rightArrowKey, k.dKey), up = On(k.upArrowKey, k.wKey), down = On(k.downArrowKey, k.sKey),
                smash = k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame, lobPressed = k.cKey.wasPressedThisFrame, lobHeld = k.cKey.isPressed,
            };
        }

        void Commands(Keyboard k)
        {
            if (k.mKey.wasPressedThisFrame) AudioListener.volume = AudioListener.volume > 0 ? 0 : 1;
            bool go = k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame;
            if (!started)
            {
                int across = (k.rightArrowKey.wasPressedThisFrame ? 1 : 0) - (k.leftArrowKey.wasPressedThisFrame ? 1 : 0);
                int down = (k.downArrowKey.wasPressedThisFrame ? 1 : 0) - (k.upArrowKey.wasPressedThisFrame ? 1 : 0);
                level = (level + across + 3) % 3;
                format = (format + down + 3) % 3;
                if (across != 0 || down != 0) ShowMenu();
                if (go) Begin();
            }
            else if (k.escapeKey.wasPressedThisFrame) OpenMenu();
            else if (match.phase == Phase.Over) { if (go) Begin(); }
            else if (k.pKey.wasPressedThisFrame)
            {
                paused = !paused;
                hud.Say(paused ? "일시정지" : "", "", -1);
            }
        }

        void Handle(MatchEvent e)
        {
            var at = Court.At(e.x, e.y, e.z);
            switch (e.type)
            {
                case EventType.Hit:
                    (e.side == 0 ? near : far).Hit(e, at);
                    bool clean = e.timing == "perfect", smash = e.shot == Shot.Smash && !e.serve;
                    sounds.Hit(e, at);
                    if (clean) freeze = smash ? .09f : .035f;
                    spark.transform.position = at;
                    spark.Emit(smash ? 26 : clean ? 14 : 4);
                    if (smash)
                    {
                        shake = clean ? 1 : .6f;
                        zoom = clean ? 1 : .5f;
                        if (clean && started) hud.Flash(.16f);
                    }
                    if (!started) break;
                    hud.Say("", "", -1);
                    hud.ShowShot(e.side, ShotName(e), clean, at, near.pelvis.position.x, view);
                    break;
                case EventType.Bounce:
                    sounds.Bounce(at);
                    dust.transform.position = new Vector3(at.x, Court.Height + .004f, at.z);
                    dust.Emit(3);
                    break;
                case EventType.Net:
                    sounds.Net();
                    netSway = 1;
                    break;
                case EventType.Point:
                    if (!started) break;
                    hud.Say($"{Reason(e.reason)} {(e.side == 0 ? "내" : "상대")} 득점", Why(e.reason), e.side);
                    sounds.Point(e.side == 0);
                    if (e.rally >= 5) sounds.Applause(Mathf.Min(.5f, .15f + e.rally * .025f));
                    if (e.rally >= 3) (e.side == 0 ? near : far).Cheer();
                    break;
                case EventType.Game:
                    if (!started) break;
                    var s = match.history[match.history.Count - 1];
                    hud.Say($"{(e.side == 0 ? "내가" : "상대가")} {match.history.Count}게임을 땄어요  {s[0]} : {s[1]}", "", e.side);
                    sounds.Applause(.5f);
                    break;
                case EventType.Over:
                    if (!started) break;
                    hud.Say(e.side == 0 ? "승리!" : "졌어요", $"{match.games[0]} : {match.games[1]}", e.side);
                    (e.side == 0 ? near : far).Cheer();
                    sounds.Win();
                    sounds.Applause(.6f);
                    break;
            }
        }

        static string Reason(string reason) => reason == "net" ? "네트!" : reason == "out" ? "아웃!" : reason == "double" ? "투 바운드!" : reason == "missed" ? "받지 못했어요!" : "서브 실수!";

        /// <summary>Why the last return went wrong, when spin was the cause.</summary>
        string Why(string reason)
        {
            if (!(match.lastContact is Contact was)) return "";
            if (reason == "net") return was.dip > 0 ? "커트 회전에 눌려 걸렸어요 · 더 강하게" : "";
            if (reason != "out") return "";
            if (Mathf.Abs((float)was.shift) > 45) return "횡회전에 옆으로 밀렸어요 · 휜 쪽을 누르고 치기";
            if (was.pop == 0) return "";
            if (was.top < 0) return "약한 커트를 너무 세게 걸었어요 · 더 약하게";
            return was.top > .1 ? "탑회전에 공이 떴어요 · 드라이브로 눌러 치기" : "횡회전에 공이 떴어요 · 드라이브로 치기";
        }

        static string ShotName(MatchEvent e)
        {
            string arrow = e.curve < 0 ? " ←" : e.curve > 0 ? " →" : "";
            if (e.serve)
            {
                string kind = e.shot == Shot.Drive ? (e.curve != 0 ? "횡상회전" : "탑스핀") : e.shot == Shot.Cut ? (e.curve != 0 ? "횡하회전" : "커트") : e.shot == Shot.Lob ? "횡회전" : "무회전";
                return $"{(e.isLong ? "긴" : "짧은")} {kind} 서브{arrow}";
            }
            string name = e.shot == Shot.Side ? "횡회전" : e.shot == Shot.Drive ? "드라이브" : e.shot == Shot.Cut ? "커트" : e.shot == Shot.Lob ? "로브" : e.shot == Shot.Smash ? "스매시!" : "치키타";
            string bent = e.curve != 0 && (e.shot == Shot.Drive || e.shot == Shot.Cut) ? "휘는 " : "";
            string force = e.shot == Shot.Smash ? "" : e.power > .75 ? "강한 " : e.power < .45 ? "약한 " : "";
            string time = e.timing == "perfect" ? "정타! " : e.timing == "early" ? "빠름 · " : e.timing == "late" ? "늦음 · " : e.timing == "stretch" ? "뻗어서 · " : "";
            return time + force + bent + name + arrow;
        }

        void DrawBall(float dt)
        {
            var b = match.ball;
            ball.position = Court.At(b.x, b.y, b.z);
            bool flying = match.phase == Phase.Rally;
            // Real spin is a blur on screen. It is shown at a twelfth, so that its direction can be read.
            var spin = Court.Spin(b);
            if (flying && spin.sqrMagnitude > 1) ball.rotation = Quaternion.AngleAxis(spin.magnitude * Mathf.Rad2Deg * dt / 12, spin.normalized) * ball.rotation;
            trail.emitting = flying;
            float top = Mathf.Abs((float)b.top), side = Mathf.Abs((float)b.side), much = Mathf.Clamp01(Mathf.Max(top, side));
            var color = much < .12f ? PlainColor : side > top ? SideColor : b.top > 0 ? TopColor : CutColor;
            if (side > .15f && top > .15f) color = Color.Lerp(b.top > 0 ? TopColor : CutColor, SideColor, .45f);
            trail.startColor = new Color(color.r, color.g, color.b, .30f + .45f * much);
            trail.endColor = new Color(color.r, color.g, color.b, 0);
            trail.widthMultiplier = Court.BallRadius * (1 + 1.1f * much);
        }

        void LateUpdate()
        {
            netSway = Mathf.MoveTowards(netSway, 0, Time.deltaTime * 2);
            net.localRotation = Quaternion.Euler(Mathf.Sin(Time.time * 42) * netSway * 5, 0, 0);
        }

        void MoveCamera()
        {
            shake = Mathf.MoveTowards(shake, 0, Time.deltaTime * 5);
            zoom = Mathf.MoveTowards(zoom, 0, Time.deltaTime * 2.5f);
            float x = near.pelvis.position.x;
            Vector3 want, look;
            if (started)
            {
                want = new Vector3(x * .45f, 3.0f, -4.75f);
                look = new Vector3(x * .15f, .72f, .1f);
            }
            else
            {
                float a = Time.time * .09f;
                want = new Vector3(Mathf.Sin(a) * 4.9f, 1.9f, -Mathf.Cos(a) * 4.9f);
                look = new Vector3(0, .95f, 0);
            }
            eye = eye == Vector3.zero || (eye - want).magnitude > 3 ? want : Vector3.Lerp(eye, want, 1 - Mathf.Exp(-5 * Time.deltaTime));
            var jolt = new Vector3(Mathf.PerlinNoise(Time.time * 32, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 32) - .5f, 0) * (shake * shake * .07f);
            view.transform.position = eye + jolt;
            view.transform.LookAt(look + jolt * .5f);
            view.fieldOfView = Fov - 2.2f * Mathf.SmoothStep(0, 1, zoom);
        }
    }
}
