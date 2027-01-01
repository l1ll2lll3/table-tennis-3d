using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace TableTennis
{
    /// <summary>The league of the own club and the monthly tournament: tables, whom to play next, and results. Port of src/club-screen.js.</summary>
    public sealed class ClubScreen
    {
        static readonly float[] Columns = { -800, -690, -480, -380, -260 }; // place, name, won, lost, games
        const float Top = 290, Step = 46;

        readonly Game game;
        readonly RectTransform all;
        readonly Text title, about, side, middle, result, keys;
        readonly Text[] heads = new Text[5], list = new Text[8], marks = new Text[8];
        readonly Text[,] rows = new Text[8, 5];
        bool league;
        int rival;
        DayResult last;
        public DayResult day; // the day of the tournament, once it is over
        Cup cup; // kept here because a new month may already have begun

        // A match between two others, worked out a little in every frame.
        Bout played;
        Fixture playing;
        CareerData playingFor;

        public bool Open => all.gameObject.activeSelf;
        public bool IsLeague => league;

        public static string Describe(CupPlan p) => $"{p.entrants}명 · 본선 {p.size}강 · {(p.through > 0 ? $"조 {p.through}위까지 본선" : "예선 탈락 없음")}";

        public ClubScreen(Game game, Transform canvas)
        {
            this.game = game;
            all = Ui.Screen(canvas, "Club", .9f);
            title = Ui.Words(all, "", 54, new Vector2(0, 460), Color.white);
            about = Ui.Words(all, "", 27, new Vector2(0, 396), Ui.Soft);
            for (int k = 0; k < 5; k++)
            {
                var anchor = k == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleCenter;
                heads[k] = Ui.Words(all, "", 25, new Vector2(Columns[k] - (k == 1 ? 50 : 0), Top + 50), Ui.Soft, anchor, 220);
                for (int n = 0; n < 8; n++) rows[n, k] = Ui.Words(all, "", 30, new Vector2(Columns[k] - (k == 1 ? 50 : 0), Top - n * Step), Color.white, anchor, 220);
            }
            side = Ui.Words(all, "", 25, new Vector2(0, Top + 50), Ui.Soft, TextAnchor.MiddleLeft, 500);
            for (int n = 0; n < 8; n++)
            {
                list[n] = Ui.Words(all, "", 30, new Vector2(0, Top - n * Step), Color.white, TextAnchor.MiddleLeft, 400);
                marks[n] = Ui.Words(all, "", 30, new Vector2(330, Top - n * Step), Color.white, TextAnchor.MiddleLeft, 400);
            }
            middle = Ui.Words(all, "", 32, new Vector2(0, 90), Color.white, TextAnchor.MiddleCenter, 1500);
            result = Ui.Words(all, "", 30, new Vector2(0, -210), Color.white, TextAnchor.MiddleCenter, 1180);
            keys = Ui.Words(all, "", 32, new Vector2(0, -400), Ui.Gold, TextAnchor.MiddleCenter, 1180);
            Close();
        }

        public void Close() => all.gameObject.SetActive(false);

        /// <summary>result: what the last match brought.</summary>
        public void Show(bool league, DayResult result = null)
        {
            this.league = league;
            last = result;
            if (result == null) { cup = null; day = null; }
            all.gameObject.SetActive(true);
            Draw();
        }

        Cup Tournament
        {
            get
            {
                var open = game.career.data.open;
                if (cup == null && open.entered) cup = new Cup(open.cup, game.random);
                return cup;
            }
        }

        // ---- keys ----

        /// <summary>The match to play, or null. leave: back to the gym.</summary>
        public NextMatch Update(Press k, out bool leave)
        {
            leave = k.back;
            if (leave) return null;
            if (league)
            {
                var l = game.career.League;
                var left = l.Left;
                if (k.Down != 0 && left.Count > 0)
                {
                    rival = left[(left.IndexOf(Chosen(left)) + k.Down + left.Count) % left.Count];
                    Draw();
                }
                if (!k.go) return null;
                if (l.CanPlay) return new NextMatch { opponent = Person.Rivals[Chosen(left) - 1], bestOf = League.BestOf, stage = "탁구장 리그전" };
                leave = true;
                return null;
            }
            if (!k.go) return null;
            if (Tournament == null)
            {
                game.career.EnterOpen();
                Page.Save(game.career);
                Draw();
                return null;
            }
            var next = Tournament.Next;
            if (next == null) { leave = true; return null; }
            // The others get tired over the day as well.
            var d = Tournament.data;
            var r = Row.Tally(new[] { d.players.IndexOf(next.opponent) }, d.group.Concat(d.rounds.SelectMany(x => x.matches).Where(m => m.played)))[0];
            double tired = (r.games[0] + r.games[1]) * Career.GameTires * (1.15 - .6 * (next.opponent[Skill.Stamina] / 100));
            next.opponent = next.opponent.Tired(100 - .4 * Math.Min(100, tired));
            return next;
        }

        int Chosen(List<int> left) => left.Contains(rival) ? rival : left[0];

        // ---- results ----

        /// <summary>Counts a match that was played to the end.</summary>
        public DayResult Finish(Bout bout)
        {
            var t = league ? null : Tournament;
            var r = game.career.FinishMatch(league, bout.rival, bout.games, bout.Points);
            if (t != null)
            {
                t.Report(bout.games, bout.Points);
                if (t.Out) day = game.career.FinishOpen();
            }
            Page.Save(game.career);
            return r;
        }

        /// <summary>Plays the league matches of the others, for a few milliseconds. True when something changed.</summary>
        public bool Work()
        {
            var career = game.career;
            if (playing == null || playingFor != career.data)
            {
                playing = career.data.league.others.Find(m => !m.played);
                if (playing == null) return false;
                playingFor = career.data;
                played = new Bout(Person.Rivals[playing.a - 1], Person.Rivals[playing.b - 1], Chance.Seeded((uint)playing.seed), League.BestOf);
            }
            float until = Time.realtimeSinceStartup + .005f;
            while (Time.realtimeSinceStartup < until)
            {
                if (!played.PlayOn(20)) continue;
                career.EnterOthers(playing, played.games, played.Points);
                playing = null;
                Page.Save(career);
                return true;
            }
            return false;
        }

        // ---- drawing ----

        public void Draw()
        {
            foreach (var t in heads.Concat(rows.Cast<Text>()).Concat(list).Concat(marks)) { t.text = ""; t.color = Color.white; }
            foreach (var t in heads) t.color = Ui.Soft;
            side.text = middle.text = result.text = "";
            if (league) DrawLeague(); else DrawOpen();
        }

        void DrawTable(List<Row> table, Func<int, string> name, string lead)
        {
            var words = new[] { "", "이름", "승", "패", lead };
            for (int k = 0; k < 5; k++) heads[k].text = words[k];
            for (int n = 0; n < table.Count; n++)
            {
                var r = table[n];
                int games = r.games[0] - r.games[1];
                var cells = new[] { $"{n + 1}", name(r.id), $"{r.won}", $"{r.lost}", lead == "게임" ? $"{r.games[0]}-{r.games[1]}" : games > 0 ? $"+{games}" : $"{games}" };
                for (int k = 0; k < 5; k++) { rows[n, k].text = cells[k]; rows[n, k].color = r.id == 0 ? Ui.Gold : Color.white; }
            }
        }

        /// <summary>What the last match brought.</summary>
        string MatchLine => last == null ? "" : $"{last.rival}에게 {(last.won ? "이겼습니다!" : "졌습니다.")} ({Ui.Games(last.games)})  피로 {last.tired[0]:F0} → {last.tired[1]:F0}\n";

        void DrawLeague()
        {
            var career = game.career;
            var l = career.League;
            var data = l.data;
            var left = l.Left;
            var past = career.data.leagues;
            title.text = "탁구장 리그전";
            about.text = $"한 달 동안 모두와 한 번씩 · 5판 3선승 · {Math.Min(League.Weeks, career.data.week - data.start + 1)} / {League.Weeks}주째"
                + (past.Count > 0 ? $" · 지난 리그 {past.Last().place}위 · 최고 {past.Min(p => p.place)}위" : "");
            DrawTable(l.Table, League.Name, "게임 차");
            side.text = $"내 경기 {data.mine.Count} / 7";
            int pick = l.CanPlay ? Chosen(left) : -1;
            for (int id = 1; id <= 7; id++)
            {
                var m = data.mine.Find(x => x.b == id);
                var color = id == pick ? Ui.Gold : m != null ? Ui.Dim : Color.white;
                list[id - 1].text = $"{(id == pick ? "▶ " : "")}{League.Name(id)}";
                marks[id - 1].text = m != null ? $"{Ui.Games(m.games)} {(m.games[0] > m.games[1] ? "승" : "패")}" : "아직";
                list[id - 1].color = marks[id - 1].color = color;
            }
            string today = data.over ? "한 달이 끝났습니다. 다른 사람들의 마지막 경기를 기다리는 중입니다."
                : left.Count == 0 ? "이번 달 경기를 모두 했습니다. 한 달이 끝나면 순위가 정해집니다."
                : !l.CanPlay ? $"오늘은 {League.PerDay}경기를 다 했습니다. 연습하거나 쉬면 다음 날이 됩니다."
                : career.data.tired > 60 ? "지금 많이 지쳤습니다. 오늘은 안 하고 쉬어도 됩니다."
                : past.Count == 0 && data.mine.Count == 0 && career.data.skills[0] < 20 ? "아직 초보라 이기기 어렵습니다. 몇 주 연습한 뒤에 해도 됩니다."
                : $"오늘 {League.PerDay - data.today}경기 더 할 수 있습니다. 안 해도 됩니다.\n월말까지 못 한 경기는 승도 패도 아닙니다.";
            result.text = MatchLine + today;
            keys.text = l.CanPlay ? $"↑ ↓ 상대 · {Ui.Go} 경기하기 · {Ui.Back} 연습으로" : $"{Ui.Go} 연습으로";
        }

        void DrawOpen()
        {
            var t = Tournament;
            title.text = "이달의 대회";
            if (t == null)
            {
                var plan = game.career.data.open.plan;
                about.text = Describe(plan);
                middle.text = "하루에 모두 치르는 대회입니다. 이번 달에 한 번 나갈 수 있고, 하루를 씁니다.\n\n"
                    + "예선: 3~4명이 한 조. 모두와 3판씩 다 하고, 이긴 판 수로 순위를 정합니다.\n"
                    + (plan.through > 0 ? $"조 {plan.through}위까지 본선에 갑니다.\n" : "예선에서 떨어지는 사람은 없습니다. 예선 성적으로 본선 대진표를 만듭니다.\n")
                    + $"본선: {plan.size}강부터 5판 3선승, 지면 끝입니다.{(plan.through > 0 ? "" : "\n빈자리는 예선 성적이 좋은 사람의 부전승이 됩니다.")}\n\n경기를 할수록 지칩니다. 푹 쉬고 나가면 좋습니다.";
                keys.text = $"{Ui.Go} 참가하기 · {Ui.Back} 연습으로";
                return;
            }
            var d = t.data;
            string Name(int id) => id < 0 ? "-" : id == 0 ? "나" : d.players[id].name;
            about.text = Describe(d.plan);
            DrawTable(t.Standings(t.MyGroup), Name, "게임");
            heads[1].text = $"예선 {Cup.GroupName(t.MyGroup)}";
            side.text = d.rounds.Count > 0 ? "본선" : "다음 경기";
            // My way through the knockout, then how it ended for the others.
            var lines = new List<(string, string)>();
            foreach (var round in d.rounds)
            {
                var m = round.matches.Find(x => x.a == 0 || x.b == 0);
                if (m == null) continue;
                bool mine = m.a == 0;
                var games = mine ? m.games : new[] { m.games[1], m.games[0] };
                lines.Add(($"{Cup.RoundName(round.matches.Count)}  {Name(mine ? m.b : m.a)}", m.b < 0 ? "부전승" : m.played ? $"{Ui.Games(games)} {(games[0] > games[1] ? "승" : "패")}" : "다음 경기"));
            }
            if (d.rounds.Count == 0) lines.Add((t.Next.opponent.name, $"{d.step + 1}번째 예선 경기"));
            else if (d.outcome.StartsWith("예선")) lines.Add(("본선에 오르지 못했습니다", ""));
            for (int n = 0; n < lines.Count; n++)
            {
                (list[n].text, marks[n].text) = lines[n];
                list[n].color = marks[n].color = !t.Out && n == lines.Count - 1 ? Ui.Gold : Color.white;
            }
            result.text = MatchLine + (t.Out ? $"결과: {d.outcome}{(d.outcome == "우승!" ? " 축하합니다!" : $" · 우승 {t.Champion.name}")}" : "");
            keys.text = t.Out ? $"{Ui.Go} 연습으로" : $"{Ui.Go} 경기하기 · {Ui.Back} 연습으로 (대회는 그대로 있습니다)";
        }
    }
}
