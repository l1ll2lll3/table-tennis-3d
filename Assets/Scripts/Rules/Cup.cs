using System;
using System.Collections.Generic;
using System.Linq;

namespace TableTennis
{
    /// <summary>A match between two entrants, by their numbers. b = -1: no opponent. Saved as it is, so it has only plain fields.</summary>
    [Serializable]
    public sealed class Fixture
    {
        public int a, b, day, seed;
        public bool played;
        public int[] games = { 0, 0 }, points = { 0, 0 };
        public int Winner => b < 0 || games[0] > games[1] ? a : b;
        public void Enter(int[] games, int[] points) { this.games = (int[])games.Clone(); this.points = (int[])points.Clone(); played = true; }
    }

    /// <summary>One line of a table.</summary>
    public sealed class Row
    {
        public int id, won, lost, group, place;
        public int[] games = { 0, 0 }, points = { 0, 0 };

        static double Share(int[] s) => s[0] + s[1] > 0 ? s[0] / (double)(s[0] + s[1]) : 0;
        public double PointShare => Share(points);

        /// <summary>Adds up matches: one row for each of the ids, in the same order.</summary>
        public static List<Row> Tally(IEnumerable<int> ids, IEnumerable<Fixture> matches) => ids.Select(id =>
        {
            var r = new Row { id = id };
            foreach (var m in matches)
            {
                if (m.a != id && m.b != id) continue;
                int me = m.a == id ? 0 : 1;
                if (m.games[me] > m.games[1 - me]) r.won++; else r.lost++;
                r.games[0] += m.games[me]; r.games[1] += m.games[1 - me];
                r.points[0] += m.points[me]; r.points[1] += m.points[1 - me];
            }
            return r;
        }).ToList();
    }

    /// <summary>size: places in the knockout. through: from each group, or 0 for everybody. groups: how many, 0 = as many as fit.</summary>
    [Serializable] public sealed class CupPlan { public int entrants, size, through, groups; }
    [Serializable] public sealed class Group { public List<int> ids = new List<int>(); }
    [Serializable] public sealed class Round { public List<Fixture> matches = new List<Fixture>(); }

    [Serializable]
    public sealed class CupData
    {
        public List<Person> players = new List<Person>(); // the person first
        public CupPlan plan = new CupPlan();
        public List<Group> groups = new List<Group>();
        public double[] lots = new double[0]; // settles a tie that nothing else can
        public List<Fixture> group = new List<Fixture>();
        public List<Round> rounds = new List<Round>();
        public int step;
        public string outcome = ""; // how it ended, empty while the person still has a match to play
    }

    public sealed class NextMatch { public string stage; public Person opponent; public int bestOf; public bool every; }

    /// <summary>
    /// An amateur tournament, all in one day: groups in which everybody plays all three games against everybody, then a
    /// knockout, best of five. Only the person's matches are really played. Port of src/tournament.js and src/open.js.
    /// </summary>
    public sealed class Cup
    {
        static readonly int[][][] TurnsOf3 = { new[] { new[] { 0, 1 } }, new[] { new[] { 0, 2 } }, new[] { new[] { 1, 2 } } };
        static readonly int[][][] TurnsOf4 = { new[] { new[] { 0, 1 }, new[] { 2, 3 } }, new[] { new[] { 0, 2 }, new[] { 1, 3 } }, new[] { new[] { 0, 3 }, new[] { 1, 2 } } };

        readonly Func<double> random;
        public readonly CupData data;
        public Cup(CupData data, Func<double> random) { this.data = data; this.random = random; }

        public static string RoundName(int matches) => matches == 1 ? "결승" : $"{matches * 2}강";
        public static string GroupName(int n) => $"{(char)('A' + n)}조";

        public int MyGroup => data.groups.FindIndex(g => g.ids.Contains(0));
        public bool Out => data.outcome != "";

        public NextMatch Next
        {
            get
            {
                if (Out) return null;
                if (data.rounds.Count == 0) return new NextMatch { stage = $"예선 {GroupName(MyGroup)}", opponent = data.players[data.groups[MyGroup].ids[data.step + 1]], bestOf = 3, every = true };
                var round = data.rounds.Last().matches;
                var m = round.Find(x => x.a == 0 || x.b == 0);
                return new NextMatch { stage = RoundName(round.Count), opponent = data.players[m.a == 0 ? m.b : m.a], bestOf = 5 };
            }
        }

        /// <summary>Enters the person's result, as [mine, theirs], and plays the other matches of that turn.</summary>
        public void Report(int[] games, int[] points)
        {
            if (Out) return;
            if (data.rounds.Count == 0)
            {
                PlayTurn(games, points);
                if (data.step < data.groups[MyGroup].ids.Count - 1) return;
                while (data.step < 3) PlayTurn(null, null);
                int place = Standings(MyGroup).FindIndex(r => r.id == 0) + 1;
                data.rounds.Add(DrawKnockout());
                if (data.plan.through > 0 && place > data.plan.through) Finish($"예선 탈락 · 조 {place}위");
                else if (data.rounds[0].matches.Any(m => m.a == 0 && m.b < 0)) PlayRound(); // waits for the second round
                return;
            }
            var round = data.rounds.Last().matches;
            foreach (var m in round)
            {
                if (m.a == 0) m.Enter(games, points);
                else if (m.b == 0) m.Enter(new[] { games[1], games[0] }, new[] { points[1], points[0] });
            }
            string name = RoundName(round.Count);
            if (games[0] < games[1]) Finish(round.Count == 1 ? "준우승" : $"{name} 탈락");
            else if (round.Count == 1) data.outcome = "우승!";
            else PlayRound();
        }

        /// <summary>One match in every group, two in those of four.</summary>
        void PlayTurn(int[] games, int[] points)
        {
            foreach (var g in data.groups)
                foreach (var pair in (g.ids.Count == 3 ? TurnsOf3 : TurnsOf4)[data.step])
                {
                    var m = new Fixture { a = g.ids[pair[0]], b = g.ids[pair[1]] };
                    if (m.a == 0) m.Enter(games, points); else Roll(m, 3, true);
                    data.group.Add(m);
                }
            data.step++;
        }

        static int LeadingZeros(int v) { int n = 32; for (uint u = (uint)v; u != 0; u >>= 1) n--; return n; }

        /// <summary>The first round of the knockout: better results from the groups meet worse ones, and one group stays apart.</summary>
        Round DrawKnockout()
        {
            var plan = data.plan;
            var entries = new List<Row>();
            for (int g = 0; g < data.groups.Count; g++)
            {
                var rows = Standings(g);
                for (int place = 0; place < rows.Count && (plan.through == 0 || place < plan.through); place++)
                {
                    rows[place].group = g;
                    rows[place].place = place;
                    entries.Add(rows[place]);
                }
            }
            double PerMatch(Row r) => r.games[0] / (double)(r.won + r.lost); // groups of four have played more
            entries = Chance.Sorted(entries, (p, q) =>
                p.place != q.place ? p.place.CompareTo(q.place) : PerMatch(p) != PerMatch(q) ? PerMatch(q).CompareTo(PerMatch(p))
                : p.PointShare != q.PointShare ? q.PointShare.CompareTo(p.PointShare) : data.lots[q.id].CompareTo(data.lots[p.id]));
            // The usual order of places: the first meets the last, and the best two can only meet in the final.
            var order = new List<int> { 0 };
            while (order.Count < plan.size) { int top = order.Count * 2 - 1; order = order.SelectMany(s => new[] { s, top - s }).ToList(); }
            var slot = new int[plan.size]; // where each rank stands in the draw
            for (int n = 0; n < order.Count; n++) slot[order[n]] = n;
            int free = plan.size - entries.Count; // that many of the best have no opponent in the first round
            var tiers = new List<List<int>>();
            var names = new List<int>();
            for (int n = 0; n < entries.Count; n++)
            {
                int name = entries[n].place * 2 + (n < free ? 1 : 0), at = names.IndexOf(name);
                if (at < 0) { at = names.Count; names.Add(name); tiers.Add(new List<int>()); }
                tiers[at].Add(n);
            }
            // Entries of one group should meet late. Within a tier they may change places, so swap for as long as it helps.
            double Cost()
            {
                double sum = 0;
                for (int n = 0; n < entries.Count; n++)
                    for (int k = n + 1; k < entries.Count; k++)
                        if (entries[k].group == entries[n].group) sum += Math.Pow(4, LeadingZeros(slot[n] ^ slot[k]) - 32);
                return sum;
            }
            double now = Cost();
            for (int n = 0; n < 1500; n++)
            {
                var from = tiers[random.Below(tiers.Count)];
                int i = from[random.Below(from.Count)], k = from[random.Below(from.Count)];
                (entries[i], entries[k]) = (entries[k], entries[i]);
                double then = Cost();
                if (then <= now) now = then;
                else (entries[i], entries[k]) = (entries[k], entries[i]);
            }
            int At(int n) => order[n] < entries.Count ? entries[order[n]].id : -1;
            var round = new Round();
            for (int n = 0; n < order.Count; n += 2) round.matches.Add(new Fixture { a = At(n), b = At(n + 1) });
            return round;
        }

        /// <summary>Rolls what is left of this round and draws up the next one.</summary>
        bool PlayRound()
        {
            var round = data.rounds.Last().matches;
            foreach (var m in round) if (!m.played && m.b >= 0) Roll(m, 5, false);
            if (round.Count == 1) return false;
            var next = new Round();
            for (int n = 0; n < round.Count; n += 2) next.matches.Add(new Fixture { a = round[n].Winner, b = round[n + 1].Winner });
            data.rounds.Add(next);
            return true;
        }

        void Finish(string text)
        {
            data.outcome = text;
            while (PlayRound()) { }
        }

        /// <summary>The winner of the whole thing, or null while it is on.</summary>
        public Person Champion
        {
            get
            {
                var last = data.rounds.LastOrDefault()?.matches;
                return last != null && last.Count == 1 && last[0].played ? data.players[last[0].Winner] : null;
            }
        }

        /// <summary>One group's table, best first: games won, then matches won, then share of points won, then lots.</summary>
        public List<Row> Standings(int n) => Chance.Sorted(Row.Tally(data.groups[n].ids, data.group), (p, q) =>
            p.games[0] != q.games[0] ? q.games[0].CompareTo(p.games[0]) : p.won != q.won ? q.won.CompareTo(p.won)
            : p.PointShare != q.PointShare ? q.PointShare.CompareTo(p.PointShare) : data.lots[q.id].CompareTo(data.lots[p.id]));

        /// <summary>A match between two others, rolled point by point.</summary>
        void Roll(Fixture m, int bestOf, bool every)
        {
            // Fitted to 685 played matches: how much one point more of strength adds to the chance of a point.
            double chance = Chance.Clamp(.5 + .0041 * (data.players[m.a].Strength - data.players[m.b].Strength), .02, .98);
            RollMatch(chance, bestOf, every, random, out var games, out var points);
            m.Enter(games, points);
        }

        public static void RollMatch(double chance, int bestOf, bool every, Func<double> random, out int[] games, out int[] points)
        {
            games = new[] { 0, 0 };
            points = new[] { 0, 0 };
            while (every ? games[0] + games[1] < bestOf : Math.Max(games[0], games[1]) <= bestOf / 2.0)
            {
                var s = new[] { 0, 0 };
                while (Math.Max(s[0], s[1]) < Tuning.WinScore || Math.Abs(s[0] - s[1]) < 2) s[random() < chance ? 0 : 1]++;
                games[s[0] > s[1] ? 0 : 1]++;
                points[0] += s[0];
                points[1] += s[1];
            }
        }

        // ---- who comes ----

        static readonly (int least, int most, int size, int through, int groups)[] Kinds = { (20, 32, 32, 0, 0), (48, 64, 32, 2, 16), (40, 64, 64, 0, 0) };
        const int Mates = 3; // members of the own club who come along
        const string Surnames = "김이박최정강조윤장임한오서신권황안송류전홍고문양손배백허유남심노하곽성차주우구민";
        static readonly string[] Given = { "민수", "영호", "성진", "재훈", "상우", "동현", "태영", "준호", "기철", "용석", "병철", "현우", "미경", "은정", "수진", "지영", "혜숙", "정아", "선희", "보람", "가영", "다은", "유나", "소라", "한솔", "진서", "도윤", "하람", "새봄", "인철" };
        static readonly double[] Parts = { 1.05, 1.05, 1.05, .85, .6, 1.05, 1.05, 1.05 }; // by Skill

        /// <summary>Someone who comes to an amateur tournament: anything from a few weeks to many years of practice.</summary>
        public static Person Stranger(Func<double> random, string name)
        {
            double level = 8 + 70 * Math.Pow(random(), 1.6);
            var skills = new double[8];
            for (int k = 0; k < 8; k++) skills[k] = Chance.Round(Chance.Clamp(level * Parts[k] * (.6 + .8 * random()), 0, 95));
            double weeks = Chance.Round(5 * Math.Exp(level / 16.5) * (.7 + .6 * random())), r = random();
            return new Person { name = name, weeks = weeks, count = (int)Chance.Round(weeks * 2.2), rubber = r < .6 ? Rubber.Tension : r < .9 ? Rubber.Tacky : Rubber.Anti, skills = skills };
        }

        /// <summary>This month's tournament, before anybody has entered.</summary>
        public static CupPlan Announce(Func<double> random)
        {
            var k = Kinds[random.Below(Kinds.Length)];
            return new CupPlan { size = k.size, through = k.through, groups = k.groups, entrants = k.least + random.Below(k.most - k.least + 1) };
        }

        public static CupData Enter(Person me, CupPlan plan, Func<double> random)
        {
            var names = Chance.Shuffle(Surnames.SelectMany(s => Given.Select(g => s + g)), random);
            var players = new List<Person> { new Person { name = me.name } };
            players.AddRange(Chance.Shuffle(Person.Rivals, random).Take(Mates));
            foreach (string name in names.Take(plan.entrants - 1 - Mates)) players.Add(Stranger(random, name));
            // Good and weak players are spread evenly over the groups.
            int count = plan.groups > 0 ? plan.groups : plan.entrants / 3;
            var order = Chance.Sorted(players, (a, b) => (b == players[0] ? me : b).Strength.CompareTo((a == players[0] ? me : a).Strength)).Select(p => players.IndexOf(p)).ToList();
            var lists = Enumerable.Range(0, count).Select(_ => new List<int>()).ToList();
            for (int from = 0; from < order.Count; from += count)
            {
                var free = Chance.Shuffle(Enumerable.Range(0, count), random);
                for (int n = 0; n < count && from + n < order.Count; n++) lists[free[n]].Add(order[from + n]); // the last ones may be fewer
            }
            var groups = new List<Group>();
            foreach (var g in lists)
            {
                var ids = Chance.Shuffle(g.Where(id => id != 0), random);
                if (g.Contains(0)) ids.Insert(0, 0);
                groups.Add(new Group { ids = ids });
            }
            groups = Chance.Shuffle(groups, random);
            return new CupData { players = players, plan = plan, groups = groups, lots = players.Select(_ => random()).ToArray() };
        }
    }
}
