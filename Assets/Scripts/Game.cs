using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TableTennis
{
    /// <summary>Runs a match and shows it: reads the keys, moves ball, players and camera, and answers what happens.</summary>
    public sealed class Game : MonoBehaviour
    {
        public static readonly Color TopColor = new Color(1, .63f, .30f), CutColor = new Color(.49f, .94f, 1), SideColor = new Color(.84f, .61f, 1), PlainColor = new Color(1, .97f, .88f);
        static readonly int[] Formats = { 1, 3, 5 };
        enum Kind { Solo, Gym, Watch, Drill, Learn }
        sealed class Mode { public string name, about; public Kind kind; public int level; }
        const string Strokes = "↑를 누르고 있다가, 고리가 공만큼 작아질 때 떼면 칩니다.\n↓ 커트  ·  ← → 횡회전  ·  Space 스매시, 치키타  ·  C 로브";
        static readonly Mode[] Modes =
        {
            new Mode { name = "처음이에요 · 따라 하기", kind = Kind.Learn, about = "공이 멈춰서 기다려 줍니다. 화면에 나오는 대로만 하면 돼요.\n다섯 번 넘기면 끝나요." },
            new Mode { name = "1인 · 쉬움", level = 0, about = Strokes + "\n언제 누르고 떼는지 화면에서 알려 줍니다." },
            new Mode { name = "1인 · 보통", level = 1, about = Strokes + "\n서브도 같은 키예요. C를 누른 채 서브하면 길게 갑니다." },
            new Mode { name = "1인 · 어려움", level = 2, about = Strokes + "\n서브도 같은 키예요. C를 누른 채 서브하면 길게 갑니다." },
            new Mode { name = "육성 · 평소 연습", kind = Kind.Gym, about = "초보 선수를 키워서 시합, 리그전, 대회에 내보냅니다.\nSpace를 누르고 있다가, 고리가 공만큼 작아질 때 떼면 칩니다.\n실력은 이 브라우저에 저장됩니다." },
            new Mode { name = "자동 (관전)", kind = Kind.Watch, about = "커트·회전 서브에서 드라이브 싸움까지, 컴퓨터끼리 겨룹니다.\n5점마다 러버를 바꿉니다. C를 누르면 카메라가 바뀝니다." },
            new Mode { name = "스핀 연습", kind = Kind.Drill, about = "고른 서브만 계속 들어옵니다. 숫자 1~9로 고르고, 0은 섞어서 줍니다.\n" + Strokes },
        };
        const int LearnTimes = 5, Guided = 2; // returns to finish the first lesson, and how many of them the ball waits for

        /// <summary>What the automatic match shows, ticked off as it happens.</summary>
        static readonly (string name, Func<MatchEvent, bool> test)[][] Features =
        {
            new (string, Func<MatchEvent, bool>)[]
            {
                ("드라이브", e => !e.serve && e.shot == Shot.Drive && !e.lifted && !e.floated), ("커트 드라이브", e => e.lifted),
                ("커트", e => !e.serve && e.shot == Shot.Cut && !e.pushed && !e.stopped && !e.chopped), ("결대로 푸시", e => e.pushed),
                ("쑛커트", e => e.stopped), ("쵸크", e => e.chopped), ("치키타", e => e.shot == Shot.Flick), ("스매시", e => !e.serve && e.shot == Shot.Smash),
                ("로브", e => !e.serve && (e.shot == Shot.Lob || e.floated)), ("횡회전", e => e.shot == Shot.Side),
                ("휘는 드라이브", e => !e.serve && e.shot == Shot.Drive && e.curve != 0), ("백핸드", e => e.hand < 0),
            },
            new (string, Func<MatchEvent, bool>)[]
            {
                ("짧은 탑스핀", e => Served(e, Shot.Drive, 0, false)), ("긴 탑스핀", e => Served(e, Shot.Drive, 0, true)),
                ("짧은 커트", e => Served(e, Shot.Cut, 0, false)), ("긴 커트", e => Served(e, Shot.Cut, 0, true)),
                ("짧은 횡회전 ←", e => Served(e, Shot.Lob, -1, false)), ("긴 횡회전 ←", e => Served(e, Shot.Lob, -1, true)),
                ("짧은 횡회전 →", e => Served(e, Shot.Lob, 1, false)), ("긴 횡회전 →", e => Served(e, Shot.Lob, 1, true)),
                ("짧은 무회전", e => Served(e, Shot.Smash, 0, false)), ("긴 무회전", e => Served(e, Shot.Smash, 0, true)),
                ("횡상회전", e => e.serve && e.shot == Shot.Drive && e.curve != 0), ("횡하회전", e => e.serve && e.shot == Shot.Cut && e.curve != 0),
            },
        };
        static bool Served(MatchEvent e, Shot shot, int curve, bool isLong) => e.serve && e.shot == shot && e.curve == curve && e.isLong == isLong;

        /// <summary>Where the automatic match is seen from, what it looks at, and how wide.</summary>
        static readonly (Vector3 from, Vector3 to, float fov)[] Views =
        {
            (new Vector3(.9f, 2.5f, -4.9f), new Vector3(0, .78f, .1f), 38),
            (new Vector3(3.5f, 1.7f, 0), new Vector3(0, 1.22f, 0), 64),
            (new Vector3(-3.1f, 1.25f, -3.9f), new Vector3(0, .9f, .3f), 40),
            (new Vector3(-.9f, 2.6f, 4.9f), new Vector3(0, .78f, -.1f), 38),
            (new Vector3(3.2f, 3.3f, -3.4f), new Vector3(0, .7f, .1f), 42),
        };

        public Figure near, farShakehand, farPenhold;
        public Figure far => match?.styles[1] == Style.LeftPenhold ? farPenhold : farShakehand;
        public Transform ball, net;
        public TrailRenderer trail;
        public ParticleSystem spark, dust;
        public Camera view;
        public Hud hud;
        public Sounds sounds;

        [Range(0, 6)] public int mode;
        [Range(0, 2)] public int format;
        public Style rival; // who stands on the other side in a match against the computer, and when watching

        public Match Current => match;
        public Career career;
        public readonly Func<double> random = new System.Random().NextDouble;
        public GymScreen gym;
        public ClubScreen club;
        public BoutScreen plan;

        Match match;
        IMind nearMind, farMind;
        readonly Charge charge = new Charge();
        readonly Order[] orders = new Order[2];
        readonly HashSet<string> shown = new HashSet<string>();
        float tempo = 1, freeze, shake, netSway, zoom, overTime;
        bool started, paused, fast, tooSoon;
        int returned, served; // by the person in this match: after a few the coaching stops
        int seat, seatPoints;
        string nearName = "나", farName = "상대";
        Vector3 eye;
        const float Fov = 38;

        Kind Playing => Modes[mode].kind;
        bool Learning => started && Playing == Kind.Learn;
        bool Learned => Learning && match.scores[0] >= LearnTimes;
        bool Watching => started && nearMind != null;
        Practice Training => started ? match as Practice : null;
        Bout Bout => started ? match as Bout : null;

        void Start()
        {
#if !UNITY_WEBGL
            Application.targetFrameRate = 60; // a browser sets its own pace
#endif
            if (Application.isMobilePlatform) Lighten();
            hud.Build();
            career = Page.Load(random);
            mode = Page.Learned ? 1 : 0;
            plan = new BoutScreen(hud.Canvas);
            gym = new GymScreen(this, hud.Canvas);
            club = new ClubScreen(this, hud.Canvas);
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

        /// <summary>Behind every menu two computers play on.</summary>
        void ToHall()
        {
            started = paused = fast = false;
            gym.Close();
            club.Close();
            plan.Close();
            hud.Clear(false);
            hud.Say("", "", -1);
            hud.Hint("");
            hud.Notes(0, "", "");
            hud.Notes(1, "", "");
            Page.Keys("", "");
            Demo();
        }

        void Demo()
        {
            var l = Level.All[1];
            Use(new Match(random, new[] { l.speed, l.speed }, new[] { l.reaction, l.reaction }), new Cpu(0, l, random), new Cpu(1, l, random), 1.3);
        }

        void Use(Match m, IMind a, IMind b, double speed)
        {
            match = m; nearMind = a; farMind = b; tempo = (float)speed;
            farShakehand.gameObject.SetActive(far == farShakehand);
            farPenhold.gameObject.SetActive(far == farPenhold);
            near.Place(match.players[0]);
            far.Place(match.players[1]);
            near.sink = 0;
            trail.Clear();
            freeze = overTime = 0;
        }

        public void OpenMenu()
        {
            ToHall();
            ShowMenu();
        }

        void ShowMenu()
        {
            var m = Modes[mode];
            hud.Menu(Modes.Select(x => x.name).ToArray(), mode, HasFormat ? Ui.Format(Formats[format], false) : "", HasFormat ? RivalNames[(int)rival] : "", m.about);
        }

        static readonly string[] RivalNames = { "쉐이크핸드 · 오른손", "중펜 · 왼손" };
        bool HasFormat => Modes[mode].kind == Kind.Solo || Modes[mode].kind == Kind.Watch;

        public void OpenGym(DayResult result = null)
        {
            ToHall();
            gym.Show(result);
            Page.Keys("···", "KeyN=N 새 선수");
        }

        public void OpenClub(bool league, DayResult result = null)
        {
            ToHall();
            club.Show(league, result);
        }

        void OpenPlan(NextMatch next)
        {
            ToHall();
            plan.Show(career, next);
        }

        public void NewCareer()
        {
            career = new Career(random);
            Page.Save(career);
        }

        void Play(Match m, IMind a, IMind b, double speed, string left, string right)
        {
            gym.Close();
            club.Close();
            plan.Close();
            charge.Reset();
            tooSoon = false;
            returned = served = 0;
            Use(m, a, b, speed);
            started = true;
            paused = fast = false;
            nearName = left; farName = right;
            hud.Names(left, right);
            hud.Lower(m is Bout);
            Page.Keys("", "");
            hud.Clear(true);
            hud.Say("", "", -1);
        }

        public void Begin()
        {
            var m = Modes[mode];
            if (m.kind == Kind.Gym) { OpenGym(); return; }
            if (m.kind == Kind.Learn)
            {
                var easy = new Drill(random);
                Play(easy, null, new Feeder(), .6, "성공", "실패");
                easy.Choose(5); // long topspin: comes by itself, and any drive returns it
                return;
            }
            if (m.kind == Kind.Drill)
            {
                Play(new Drill(random), null, new Feeder(), 1.1, "성공", "실패");
                Page.Keys("받을 공", string.Join("|", Lesson.All.Select((l, n) => $"Digit{n + 1}={n + 1} {l.name}")) + "|Digit0=0 섞어서");
                return;
            }
            bool watch = m.kind == Kind.Watch;
            var theirs = watch ? Level.Showcase : Level.All[m.level];
            var used = new Dictionary<string, int>(); // the two automatic players take turns through the same list
            // The automatic match has to show all three rubbers, so the two never start with the same one.
            var made = new Match(random, new[] { watch ? theirs.speed : 1, theirs.speed }, new[] { watch ? theirs.reaction : .12, theirs.reaction }, Formats[format], false,
                new[] { Rubber.Tension, watch ? Rubber.Tacky : Rubber.Tension }, new[] { Style.Shakehand, rival });
            Play(made, watch ? new Cpu(0, theirs, random, used) : null, new Cpu(1, theirs, random, used), m.kind == Kind.Solo && m.level == 0 ? .85 : theirs.tempo, watch ? "빨강" : "나", watch ? "파랑" : rival == Style.LeftPenhold ? "중펜" : "상대");
            shown.Clear();
            seat = seatPoints = 0;
        }

        public void StartPractice()
        {
            Play(career.NewPractice(gym.PickedStroke, gym.PickedPartner), null, null, 1, "성공", "실패");
        }

        void StartBout()
        {
            var b = plan.Start(random);
            Play(b, null, null, 1.35, "나", b.rival.name);
            Page.Keys("작전", "KeyT=작전 시간|KeyR=끝까지 맡기기");
        }

        /// <summary>A match of the trained player is over, and counts.</summary>
        void FinishBout()
        {
            var b = Bout;
            if (plan.fixedMatch != null) { OpenClub(club.IsLeague, club.Finish(b)); return; }
            var day = career.Finish(b);
            Page.Save(career);
            OpenGym(day);
        }

        void LeaveBout()
        {
            if (plan.fixedMatch != null) OpenClub(club.IsLeague);
            else OpenGym();
        }

        void Update()
        {
            var k = Keyboard.current;
            bool moved = k != null && Commands(k, ReadPress(k)); // the key that opens a screen means nothing on it yet
            if ((gym.Open || club.Open) && club.Work())
            {
                if (club.Open && club.IsLeague) club.Draw();
                if (gym.Open) gym.Draw();
            }
            float dt = Mathf.Min(Time.deltaTime, .1f) * tempo;
            if (paused || moved) dt = 0;
            else if (freeze > 0) { freeze -= Time.deltaTime; dt = 0; }
            bool person = started && !Watching && Bout == null;
            if (dt > 0) Advance(k, dt, person);
            MoveCamera();
            Show(person);
        }

        void Advance(Keyboard k, float dt, bool person)
        {
            var loading = Shot.None;
            if (Training is Practice p)
            {
                dt *= (float)p.Tempo;
                orders[0] = p.Read(ReadTaps(k, true), ReadTaps(k, false));
                orders[1] = new Order();
                foreach (var e in p.Update(dt, orders)) Handle(e);
                near.sink = Mathf.MoveTowards(near.sink, p.ready ? (float)p.Strength : 0, dt * 6);
                if (p.ready && p.stage == Practice.Stage.Rally) loading = p.stroke.shot;
                if (p.phase == Phase.Over)
                {
                    var day = career.Finish(p);
                    Page.Save(career);
                    OpenGym(day);
                    return;
                }
            }
            else if (Bout is Bout b)
            {
                foreach (var e in b.Play(dt)) Handle(e);
            }
            else
            {
                orders[0] = nearMind != null ? nearMind.Think(match, dt) : charge.Read(match, ReadKeys(k));
                if (Learning)
                {
                    tempo = match.scores[0] < Guided ? .6f : match.scores[0] < LearnTimes - 1 ? .7f : .85f;
                    if (Learned || (match.scores[0] < Guided && Wait())) return;
                }
                orders[1] = farMind.Think(match, dt);
                foreach (var e in match.Update(dt, orders)) Handle(e);
                if (!started && match.phase == Phase.Over) Demo();
                if (person && charge.Loading) loading = charge.wayY > 0 ? Shot.Drive : charge.wayY < 0 ? Shot.Cut : Shot.Side;
            }
            near.Follow(match, dt, loading);
            far.Follow(match, dt, Shot.None);
            DrawBall(dt);
        }

        bool Coming => match.phase == Phase.Rally && match.lastHitter == 1 && match.players[0].meet != null && match.players[0].pressedAt == null;

        /// <summary>First lesson: the ball stands still until the key is down, and again until it is let go. True while it stands.</summary>
        bool Wait()
        {
            if (!Coming) { orders[0] = match.phase == Phase.Rally ? new Order() : orders[0]; return false; }
            double left = match.players[0].meet.at - match.clock;
            if (orders[0].shot != Shot.None)
            {
                bool now = left <= .03 && !AtOnce(orders[0]);
                tooSoon = !now;
                orders[0] = now ? new Order { shot = Shot.Drive, power = .7 } : new Order();
                return false;
            }
            if (match.canReturn != 0) return false;
            return charge.Loading ? left <= .01 : left < .25;
        }

        static bool AtOnce(Order o) => o.shot == Shot.Smash || o.shot == Shot.Flick || o.shot == Shot.Lob; // those hit at once, and are for later

        /// <summary>Tells a beginner what to do at this moment.</summary>
        void Coach()
        {
            if (Learned)
            {
                hud.Say("잘했어요!", "이제 진짜 경기를 해 봐요", 0);
                return;
            }
            if (match.phase == Phase.Serve && match.Server == 0 && served < 3)
            {
                hud.Say(charge.Loading ? "떼면 서브!" : "내 서브예요", charge.Loading ? "" : "↑를 눌렀다 떼세요", -1);
                return;
            }
            if (!Coming || (!Learning && returned >= 5)) return;
            double left = match.players[0].meet.at - match.clock;
            if (!Learning && !charge.Loading && match.IsHigh(match.players[0].meet) && match.ball.top > -.4)
            {
                hud.Say(left < .1 ? "지금 Space!" : "뜬 공이에요", left < .1 ? "" : "고리가 공만 해질 때 Space로 스매시", 0);
                return;
            }
            bool grain = !Learning && match.rally == 0 && Match.HasGrain(match.ball), cut = !Learning && match.ball.cut;
            if (!charge.Loading) hud.Say(grain ? "↓를 누르고 계세요" : "↑를 누르고 계세요", grain ? "회전 서브는 결대로 푸시" : cut ? "커트는 길게 모아서 커트 드라이브" : tooSoon ? "조금 빨랐어요. 고리가 공만 해질 때까지 누르고 있어요" : "", -1);
            else if (left > (Learning && match.scores[0] < Guided ? .02 : .1)) hud.Say("고리가 작아질 때까지…", "", -1);
            else hud.Say("지금 떼세요!", "", 0);
        }

        /// <summary>Everything that is written over the picture.</summary>
        void Show(bool person)
        {
            var p = Training;
            float load = -1;
            var color = Ui.Gold;
            if (p != null) { if (p.ready) load = (float)p.Strength; }
            else if (person && charge.Loading)
            {
                load = (float)charge.LevelAt(match.clock);
                color = charge.wayY > 0 ? TopColor : charge.wayY < 0 ? CutColor : SideColor;
            }
            hud.Draw(started ? match : null, person, load, color, p != null && p.stage == Practice.Stage.Rally ? p.streak : -1, view, near.pelvis.position - Vector3.up * .8f);
            plan.Draw(Bout, hud, view);
            if (!started) return;
            if (p != null) PracticeNotes(p);
            if (Bout is Bout b)
            {
                hud.Notes(0, b.choosing || b.phase == Phase.Over ? "" : "노리는 곳", plan.Aim);
                if (b.choosing) hud.Say("", "", -1);
            }
            if (Learning || (Playing == Kind.Solo && Modes[mode].level == 0 && match.phase != Phase.Over && !paused)) Coach();
            else if (match is Drill d) DrillNotes(d);
            if (Watching) WatchNotes();
            if (paused) return;
            hud.Hint(match.phase == Phase.Over ? (Bout != null ? $"{Ui.Go} 계속" : $"{Ui.Go} 다시 하기 · {Ui.Back} 메뉴")
                : Bout is Bout run ? (run.choosing ? "" : $"{Ui.Go}를 누르고 있으면 빨리 보기 · {Ui.Back} 그만두기")
                : p != null ? (p.stage == Practice.Stage.Rally ? $"{p.stroke.name} 이어 치기" : $"서브 후 공격 {Mathf.Min(Practice.Sets, p.results.Count + 1)} / {Practice.Sets}") + $" · {Ui.Back} 그만두기"
                : Learned ? $"{Ui.Go} 1인 · 쉬움 시작 · {Ui.Back} 메뉴"
                : Learning ? $"{match.scores[0]} / {LearnTimes}번 성공 · {Ui.Back} 메뉴"
                : match is Drill drill ? $"{drill.lesson.name} · {drill.lesson.tip}"
                : Watching ? IdeaLine()
                : match.phase == Phase.Serve && match.Server == 0 ? "내 서브 · 화살표를 눌렀다 떼세요 (C를 함께 누르면 긴 서브)"
                : match.rally >= 5 && match.phase == Phase.Rally ? $"랠리 {match.rally}" : "");
        }

        void PracticeNotes(Practice p)
        {
            if (p.stage == Practice.Stage.Rally)
            {
                hud.Notes(0, "이어 치기", $"{Ui.Go} 또는 {(p.stroke.shot == Shot.Cut ? "↓" : "↑")}를\n누르고 있으면 무릎을\n굽히고 힘을 모아요.\n\n고리가 공만큼\n작아질 때 떼세요!");
                hud.Notes(1, p.partner.name, $"남은 시간  {Mathf.Max(0, Mathf.CeilToInt((float)p.left))}초\n오늘 최고  {p.best}번\n모두  {p.hits}번");
                return;
            }
            string Mark(int way) => p.expect == way ? "  ◀" : "";
            if (p.phase == Phase.Serve || p.phase == Phase.Toss) hud.Notes(0, "① 서브 고르기", string.Join("\n", Practice.ServeArrows.Select((a, n) => $"{a}  {Practice.ServeNames[n].Split(' ')[0]}")) + "\n\n동료가 어디로 받을지\n생각하고 고르세요.");
            else hud.Notes(0, p.comes != 0 ? "③ 공격!" : "② 어디로 올까?", $"←  왼쪽{Mark(-1)}\n→  오른쪽{Mark(1)}\n{Ui.Go}  공격\n\n미리 옮긴 뒤 {Ui.Go}를\n누르고 기다렸다가\n떼세요. 틀리면 바로\n반대쪽!");
            hud.Notes(1, $"{p.partner.name}의 버릇", string.Join("\n", Practice.ServeArrows.Select((a, n) => p.seen[n * 2] + p.seen[n * 2 + 1] > 0 ? $"{a}  왼쪽 {p.seen[n * 2]} · 오른쪽 {p.seen[n * 2 + 1]}" : $"{a}  모름")) + "\n\n서브마다 공이\n돌아온 쪽");
        }

        void DrillNotes(Drill d)
        {
            string Line(int key, string name, bool on) => on ? Ui.Hex(Ui.Gold, $"{key}  {name}") : $"{key}  {name}";
            hud.Notes(1, "받을 공", string.Join("\n", Lesson.All.Select((l, n) => Line(n + 1, l.name, d.choice == n))) + "\n" + Line(0, "섞어서", d.choice == null));
        }

        void WatchNotes()
        {
            for (int side = 0; side < 2; side++)
                hud.Notes(side, side == 0 ? "타법" : "서브", string.Join("\n", Features[side].Select(f => shown.Contains(f.name) ? Ui.Hex(Ui.Gold, f.name) : Ui.Hex(new Color(.62f, .65f, .72f), f.name))));
        }

        /// <summary>What the server has in mind, for those watching.</summary>
        string IdeaLine()
        {
            string rubbers = $"빨강 {RubberKind.Of(match.rubbers[0]).name} · 파랑 {RubberKind.Of(match.rubbers[1]).name}";
            var idea = (match.Server == 0 ? nearMind : farMind) is Cpu c ? c.idea : null;
            if (idea == null || match.phase == Phase.Point) return $"{rubbers} · C 카메라";
            string attack = $"{(idea.aim < 0 ? "왼쪽" : "오른쪽")}으로 {(idea.shot == Shot.Drive ? "드라이브" : idea.shot == Shot.Smash ? "스매시" : "횡회전")}", name = match.Server == 0 ? "빨강" : "파랑";
            if (idea.state == Idea.State.Kept) return $"{name}: 구상대로 {attack}!";
            if (idea.state == Idea.State.Changed) return $"{name}: 공이 낮아 스매시 대신 다른 공격";
            var s = idea.serve;
            return $"{name}의 구상: {ShotName(new MatchEvent { serve = true, shot = s.shot, isLong = idea.isLong, curve = s.shot == Shot.Lob ? Math.Sign(s.x) : s.curve })}, 이어서 {attack}";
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

        static Press ReadPress(Keyboard k)
        {
            var p = new Press
            {
                left = k.leftArrowKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame, right = k.rightArrowKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame,
                up = k.upArrowKey.wasPressedThisFrame || k.wKey.wasPressedThisFrame, down = k.downArrowKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame,
                go = k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame, back = k.escapeKey.wasPressedThisFrame,
                fresh = k.nKey.wasPressedThisFrame, pause = k.tKey.wasPressedThisFrame, leave = k.rKey.wasPressedThisFrame, view = k.cKey.wasPressedThisFrame, digit = -1,
            };
            var digits = new[] { k.digit0Key, k.digit1Key, k.digit2Key, k.digit3Key, k.digit4Key, k.digit5Key, k.digit6Key, k.digit7Key, k.digit8Key, k.digit9Key };
            for (int n = 0; n < 10; n++) if (digits[n].wasPressedThisFrame) p.digit = n;
            return p;
        }

        static Taps ReadTaps(Keyboard k, bool pressed)
        {
            if (k == null) return new Taps();
            bool On(ButtonControl a, ButtonControl b) => pressed ? a.wasPressedThisFrame || b.wasPressedThisFrame : a.isPressed || b.isPressed;
            return new Taps { left = On(k.leftArrowKey, k.aKey), right = On(k.rightArrowKey, k.dKey), up = On(k.upArrowKey, k.wKey), down = On(k.downArrowKey, k.sKey), hit = On(k.spaceKey, k.enterKey) };
        }

        /// <summary>True when another screen or match has begun.</summary>
        bool Commands(Keyboard k, Press p)
        {
            if (k.mKey.wasPressedThisFrame) AudioListener.volume = AudioListener.volume > 0 ? 0 : 1;
            if (gym.Open)
            {
                switch (gym.Update(p))
                {
                    case GymScreen.Choice.Leave: OpenMenu(); return true;
                    case GymScreen.Choice.Practise: StartPractice(); return true;
                    case GymScreen.Choice.Bout: OpenPlan(null); return true;
                    case GymScreen.Choice.League: OpenClub(true); return true;
                    case GymScreen.Choice.Open: OpenClub(false); return true;
                }
                return false;
            }
            if (plan.Open)
            {
                if (p.back) LeaveBout();
                else if (plan.Update(p)) StartBout();
                else return false;
                return true;
            }
            if (club.Open)
            {
                var next = club.Update(p, out bool leave);
                if (leave) OpenGym(club.day);
                else if (next != null) OpenPlan(next);
                else return false;
                return true;
            }
            if (!started)
            {
                int row = -1, turn = p.Across;
                bool swap = p.view;
                var spot = hud.Pointed(Modes.Length, ref row, ref turn, ref swap);
                mode = row >= 0 ? row : (mode + p.Down + Modes.Length) % Modes.Length;
                if (HasFormat) format = (format + turn + 3) % 3;
                if (swap && HasFormat && row < 0) rival = rival == Style.Shakehand ? Style.LeftPenhold : Style.Shakehand;
                if (row >= 0 || p.Down != 0 || turn != 0 || swap) ShowMenu();
                p.go |= spot;
                if (p.go) Begin();
                return p.go;
            }
            if (Learned)
            {
                Page.Learned = true;
                if (p.go || Hud.Tapped(out _)) { mode = 1; Begin(); return true; }
            }
            bool over = match.phase == Phase.Over;
            if (over && Hud.Tapped(out _)) p.go = true;
            if (p.back || (over && p.go))
            {
                // Given up, a match does not count. A finished one does.
                if (Bout != null) { if (over) FinishBout(); else LeaveBout(); }
                else if (Training != null) OpenGym();
                else if (p.back) OpenMenu();
                else Begin();
                return true;
            }
            if (over)
            {
                overTime += Time.deltaTime;
                if (Watching && overTime > 5) { Begin(); return true; }
                return false;
            }
            if (k.pKey.wasPressedThisFrame)
            {
                paused = !paused;
                hud.Say(paused ? "일시정지" : "", "", -1);
            }
            if (paused) return false;
            if (match is Drill d && p.digit >= 0) d.Choose(p.digit == 0 ? (int?)null : p.digit - 1);
            if (Watching)
            {
                int points = (match.scores[0] + match.scores[1]) / 2 + match.history.Count * 50;
                if (p.view || (points != seatPoints && match.phase == Phase.Serve)) { seat = (seat + 1) % Views.Length; seatPoints = points; }
            }
            if (Bout is Bout b)
            {
                if (b.choosing)
                {
                    fast = false;
                    if (plan.Choose(b, p)) hud.Say("", "", -1);
                    if (b.phase == Phase.Over) Handle(new MatchEvent { type = EventType.Over, side = b.winner.Value }); // left to the player
                }
                else
                {
                    // The press that picked the target does not count: it has to be let go first.
                    if (p.go) fast = true;
                    if (!k.spaceKey.isPressed && !k.enterKey.isPressed) fast = false;
                }
                tempo = fast ? 3.4f : 1.35f;
            }
            return false;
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
                    if (e.side == 0) { if (e.serve) served++; else returned++; tooSoon = false; }
                    if (Watching) foreach (var f in Features[0].Concat(Features[1])) if (f.test(e)) shown.Add(f.name);
                    hud.ShowShot(e.side, ShotName(e), clean, at, near.pelvis.position.x, view, Watching);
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
                case EventType.Early:
                    hud.Float("너무 일찍 뗐어요", near.head.position + Vector3.up * .2f, view);
                    break;
                case EventType.Stage:
                    hud.Say("좋아요, 이제 서브 후 공격!", "", -1);
                    break;
                case EventType.Point:
                    if (!started) break;
                    if (Training is Practice p) hud.Say(Reason(e.reason) + (p.stage == Practice.Stage.Rally ? $" {p.broke}번 이었어요" : ""), Why(e.reason), e.side);
                    else if (Learning && e.side == 1) hud.Say("괜찮아요, 다시!", "누르고 있다가, 고리가 공만 해질 때 떼세요", -1);
                    else if (match is Drill) hud.Say(Reason(e.reason), Why(e.reason), e.side);
                    else hud.Say($"{Reason(e.reason)} {Whose(e.side)} 득점", Why(e.reason), e.side);
                    if (Watching && (match.scores[0] + match.scores[1]) % 5 == 0 && match.winner == null)
                    {
                        match.rubbers = match.rubbers.Select(r => (Rubber)(((int)r + 1) % 3)).ToArray();
                        hud.Say($"{Reason(e.reason)} {Whose(e.side)} 득점", "두 선수가 러버를 바꿉니다", e.side);
                    }
                    sounds.Point(e.side == 0);
                    if (e.rally >= 5) sounds.Applause(Mathf.Min(.5f, .15f + e.rally * .025f));
                    if (e.rally >= 3) (e.side == 0 ? near : far).Cheer();
                    break;
                case EventType.Game:
                    if (!started) break;
                    var s = match.history[match.history.Count - 1];
                    hud.Say($"{(nearName != "나" ? Whose(e.side) + "이" : e.side == 0 ? "내가" : farName == "상대" ? "상대가" : farName + "님이")} {match.history.Count}게임을 땄어요  {s[0]} : {s[1]}", "", e.side);
                    sounds.Applause(.5f);
                    break;
                case EventType.Over:
                    if (!started) break;
                    hud.Say(Watching ? $"{Whose(e.side)} 승리!" : e.side == 0 ? "승리!" : "졌어요", string.Join(" · ", match.history.Select(Ui.Games)), e.side);
                    (e.side == 0 ? near : far).Cheer();
                    sounds.Win();
                    sounds.Applause(.6f);
                    break;
            }
        }

        string Whose(int side) => side == 1 ? farName : nearName == "나" ? "내" : nearName;

        static string Reason(string reason) => reason == "good" ? "성공!" : reason == "high" ? "공이 떴어요!" : reason == "weak" ? "넘어갔지만 약해요" : reason == "partner" ? "동료가 놓쳤어요"
            : reason == "held" ? "떼지 않았어요!" : reason == "net" ? "네트!" : reason == "out" ? "아웃!" : reason == "double" ? "투 바운드!" : reason == "missed" ? "받지 못했어요!" : "서브 실수!";

        /// <summary>Why the last return went wrong, when spin was the cause.</summary>
        string Why(string reason)
        {
            if (!(match.lastContact is Contact was)) return "";
            if (reason == "net") return was.dip > 0 ? "커트 회전에 눌려 걸렸어요 · 더 강하게" : "";
            if (reason != "out" && reason != "high") return "";
            if (reason == "out" && Mathf.Abs((float)was.shift) > 45) return "횡회전에 옆으로 밀렸어요 · 휜 쪽을 누르고 치기";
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
            if (e.floated) return "타이밍이 안 맞아 떴어요!";
            if (e.pushed || e.stopped || e.chopped) return (e.timing == "perfect" ? "정타! " : "") + (e.pushed ? "결대로 푸시" : e.stopped ? "쑛커트" : "쵸크");
            string name = e.lifted ? "커트 드라이브" : e.shot == Shot.Side ? "횡회전" : e.shot == Shot.Drive ? "드라이브" : e.shot == Shot.Cut ? "커트" : e.shot == Shot.Lob ? "로브" : e.shot == Shot.Smash ? "스매시!" : "치키타";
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
            float x = near.pelvis.position.x, fov = Fov;
            Vector3 want, look;
            if (Watching)
            {
                (want, look, fov) = Views[seat];
                float sway = Time.time * .25f;
                want += new Vector3(Mathf.Sin(sway) * .12f, Mathf.Sin(sway * .7f) * .05f, 0);
            }
            else if (started)
            {
                want = new Vector3(x * .45f, 3.15f, -5.05f);
                look = new Vector3(x * .15f, .66f, 0);
            }
            else
            {
                float a = Time.time * .09f;
                want = new Vector3(Mathf.Sin(a) * 4.9f, 1.9f, -Mathf.Cos(a) * 4.9f);
                look = new Vector3(0, .95f, 0);
            }
            bool cut = eye == Vector3.zero || (eye - want).magnitude > (Watching ? .6f : 3);
            eye = cut ? want : Vector3.Lerp(eye, want, 1 - Mathf.Exp(-5 * Time.deltaTime));
            var jolt = new Vector3(Mathf.PerlinNoise(Time.time * 32, 0) - .5f, Mathf.PerlinNoise(0, Time.time * 32) - .5f, 0) * (shake * shake * .07f);
            view.transform.position = eye + jolt;
            view.transform.LookAt(look + jolt * .5f);
            view.fieldOfView = fov - 2.2f * Mathf.SmoothStep(0, 1, zoom);
        }
    }
}
