using System;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace TableTennis
{
    /// <summary>
    /// A match of the trained player: both side by side before it, then where to aim, and how tired and how used to it
    /// everybody is. Port of src/bout-screen.js.
    /// </summary>
    public sealed class BoutScreen
    {
        static readonly string[] Heads = { "구력", "연습", "체력", "러버", "잘하는 것" };
        static readonly float[] Columns = { -370, 370, 0 }; // by Target, in the order of the arrows
        const float NetZone = 62; // how deep the part behind the net is

        readonly RectTransform intro, panel, strength;
        readonly Text title, about, keys, notice, help;
        readonly Text[] names = new Text[2];
        readonly Text[,] rows = new Text[5, 2];
        readonly Text[] options = new Text[3];
        readonly Image[] frames = new Image[3], used = new Image[3], energy = new Image[2];
        readonly Text[] runs = new Text[2];
        readonly Zone[] zones = new Zone[3];
        readonly Vector2[] corners = new Vector2[4];
        int pick = -1;
        Target target;
        public NextMatch fixedMatch; // a match of the league or the tournament, or null
        Person me;
        string[] beaten;

        public bool Open => intro.gameObject.activeSelf;
        public Person Rival => fixedMatch?.opponent ?? Person.Rivals[pick];

        public BoutScreen(Transform canvas)
        {
            for (int k = 0; k < 3; k++)
            {
                var z = new GameObject("Zone", typeof(RectTransform), typeof(CanvasRenderer));
                z.transform.SetParent(canvas, false);
                zones[k] = z.AddComponent<Zone>();
                zones[k].raycastTarget = false;
            }
            strength = Ui.Place(canvas, "Strength", new Vector2(0, -134), .5f, 1);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -250 : 30;
                Ui.Words(strength, "체력", 22, new Vector2(x, 0), Color.white, TextAnchor.MiddleLeft, 80);
                Ui.Box(strength, new Vector2(x + 54, 0), new Vector2(166, 18), Ui.Dark, 0);
                energy[side] = Ui.Box(strength, new Vector2(x + 57, 0), new Vector2(160, 12), Ui.Green, 0);
                runs[side] = Ui.Words(strength, "", 20, new Vector2(x + 54, -22), Ui.Gold, TextAnchor.MiddleLeft, 200);
            }

            panel = Ui.Place(canvas, "Aim", new Vector2(0, 132), .5f, 0);
            Ui.Box(panel, new Vector2(0, 0), new Vector2(1160, 250), new Color(.04f, .05f, .09f, .88f));
            notice = Ui.Words(panel, "", 28, new Vector2(0, 92), Ui.Gold, TextAnchor.MiddleCenter, 1120);
            for (int k = 0; k < 3; k++)
            {
                frames[k] = Ui.Box(panel, new Vector2(Columns[k], -8), new Vector2(350, 126), Ui.Slate);
                options[k] = Ui.Words(panel, "", 32, new Vector2(Columns[k], 8), Color.white, TextAnchor.MiddleCenter, 350);
                Ui.Words(panel, "적응", 20, new Vector2(Columns[k] - 150, -54), Ui.Soft, TextAnchor.MiddleLeft, 60);
                Ui.Box(panel, new Vector2(Columns[k] - 100, -54), new Vector2(240, 12), Ui.Dark, 0);
                used[k] = Ui.Box(panel, new Vector2(Columns[k] - 100, -54), new Vector2(0, 12), Ui.Red, 0);
            }
            help = Ui.Words(panel, "", 26, new Vector2(0, -98), Ui.Gold, TextAnchor.MiddleCenter, 1120);

            intro = Ui.Screen(canvas, "Bout", .9f);
            title = Ui.Words(intro, "", 54, new Vector2(0, 430), Color.white);
            for (int side = 0; side < 2; side++)
            {
                float x = side == 0 ? -400 : 400;
                names[side] = Ui.Words(intro, "나", 44, new Vector2(x, 320), side == 0 ? Ui.Red : Ui.Blue, TextAnchor.MiddleCenter, 600);
                for (int n = 0; n < 5; n++) rows[n, side] = Ui.Words(intro, "", 32, new Vector2(x, 232 - n * 58), Color.white, TextAnchor.MiddleCenter, 600);
            }
            for (int n = 0; n < 5; n++) Ui.Words(intro, Heads[n], 28, new Vector2(0, 232 - n * 58), Ui.Soft, TextAnchor.MiddleCenter, 300);
            about = Ui.Words(intro, "", 30, new Vector2(0, -160), Ui.Soft, TextAnchor.MiddleCenter, 1180);
            keys = Ui.Words(intro, "", 34, new Vector2(0, -330), Ui.Gold, TextAnchor.MiddleCenter, 1180);
            Close();
        }

        public void Close()
        {
            intro.gameObject.SetActive(false);
            Draw(null, null, null);
        }

        // ---- before the match ----

        public void Show(Career career, NextMatch next)
        {
            me = career.Entrant;
            beaten = career.data.beaten.ToArray();
            fixedMatch = next;
            if (pick < 0) pick = Math.Max(0, Array.FindIndex(Person.Rivals, r => !beaten.Contains(r.name)));
            intro.gameObject.SetActive(true);
            DrawIntro();
        }

        /// <summary>True when the match should begin.</summary>
        public bool Update(Press k)
        {
            if (k.Across != 0 && fixedMatch == null)
            {
                pick = (pick + k.Across + Person.Rivals.Length) % Person.Rivals.Length;
                DrawIntro();
            }
            return k.go;
        }

        public Bout Start(Func<double> random)
        {
            target = Target.Fore;
            return new Bout(me, Rival, random, fixedMatch?.bestOf ?? 3, fixedMatch?.every ?? false);
        }

        /// <summary>The two strokes a player is best at.</summary>
        static string Strong(Person p)
        {
            var best = Enumerable.Range(0, 6).OrderByDescending(k => p.skills[k]).Take(2).ToArray();
            return $"{Career.SkillNames[best[0]]}, {Career.SkillNames[best[1]]}";
        }

        void DrawIntro()
        {
            var rival = Rival;
            title.text = fixedMatch?.stage ?? "연습 시합";
            names[1].text = fixedMatch != null ? rival.name : $"◀ {rival.name} ▶";
            for (int side = 0; side < 2; side++)
            {
                var p = side == 0 ? me : rival;
                var words = new[] { Career.TimeOf(p.weeks), $"{p.count}번", $"{p[Skill.Stamina]:F0}", RubberKind.Of(p.rubber).name, Strong(p) };
                for (int n = 0; n < 5; n++) rows[n, side].text = words[n];
            }
            string what = fixedMatch != null ? Ui.Format(fixedMatch.bestOf, fixedMatch.every) : $"{pick + 1} / {Person.Rivals.Length}번째 상대 · 3판 2선승";
            about.text = $"{what}{(beaten.Contains(rival.name) ? " · 이긴 적 있음" : "")}\n"
                + (me.energy < 88 ? "지금 피로가 쌓여서 지친 채로 시작합니다. 쉬고 나가면 낫습니다." : "선수는 스스로 치고, 두 점마다 어디를 노릴지 고릅니다.");
            keys.text = $"{(fixedMatch != null ? "" : "← → 상대 · ")}{Ui.Go} 시합 시작 · {Ui.Back} 돌아가기";
        }

        // ---- during the match ----

        /// <summary>Reacts to the keys while the match waits for a choice. True once it goes on.</summary>
        public bool Choose(Bout match, Press k)
        {
            if (k.left) target = Target.Fore;
            else if (k.right) target = Target.Back;
            else if (k.down) target = Target.Short;
            if (k.pause && match.CanPause)
            {
                match.PauseFor(0);
                match.notice = "작전 시간! 체력을 조금 되찾고 상대의 기세를 끊었습니다";
            }
            if (k.leave) { match.PlayOn(); return true; }
            if (k.go) match.Choose(target);
            return k.go;
        }

        /// <summary>match: the one to draw, or null to clear everything.</summary>
        public void Draw(Bout match, Hud hud, Camera cam)
        {
            bool choosing = match != null && match.choosing && match.phase != Phase.Over;
            strength.gameObject.SetActive(match != null);
            panel.gameObject.SetActive(choosing);
            foreach (var z in zones) z.enabled = choosing;
            if (match == null) return;
            for (int side = 0; side < 2; side++)
            {
                float left = (float)match.athletes[side].energy;
                energy[side].rectTransform.sizeDelta = new Vector2(1.6f * left, 12);
                energy[side].color = left > 50 ? Ui.Green : left > 25 ? new Color(1, .63f, .3f) : Ui.Red;
                runs[side].text = match.runSide == side && match.runCount > 1 ? $"{match.runCount}연속 득점" : "";
            }
            if (!choosing) return;
            notice.text = match.notice;
            help.text = $"화살표로 노릴 곳을 고르고 {Ui.Go}{(match.CanPause ? " · T 작전 시간 (한 번)" : "")} · R 끝까지 맡기기";
            for (int k = 0; k < 3; k++)
            {
                bool picked = k == (int)target;
                int won = match.notes[k, 0], lost = match.notes[k, 1];
                options[k].text = $"{Bout.TargetArrows[k]} {Bout.TargetNames[k]}\n<size=24>{(won + lost > 0 ? $"딴 점 {won} · 잃은 점 {lost}" : "아직 모름")}</size>";
                options[k].color = picked ? Ui.Gold : Color.white;
                frames[k].color = picked ? new Color(.42f, .38f, .18f) : new Color(.13f, .16f, .26f);
                used[k].rectTransform.sizeDelta = new Vector2(240 * (float)match.athletes[1].usedTo[k], 12);
                float x0 = k == 1 ? 0 : -(float)Flight.TableX, x1 = k == 0 ? 0 : (float)Flight.TableX;
                float y0 = k == 2 ? 3 : NetZone, y1 = k == 2 ? NetZone : (float)Flight.TableY;
                corners[0] = hud.Screen(Court.At(x0, y0, Flight.TableZ), cam);
                corners[1] = hud.Screen(Court.At(x1, y0, Flight.TableZ), cam);
                corners[2] = hud.Screen(Court.At(x1, y1, Flight.TableZ), cam);
                corners[3] = hud.Screen(Court.At(x0, y1, Flight.TableZ), cam);
                zones[k].Set(corners, picked ? new Color(1, .89f, .47f, .6f) : new Color(1, 1, 1, .14f));
            }
        }

        public string Aim => $"{Bout.TargetArrows[(int)target]} {Bout.TargetNames[(int)target]}";
    }
}
