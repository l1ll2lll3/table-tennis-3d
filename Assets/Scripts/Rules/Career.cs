using System;
using System.Collections.Generic;
using System.Linq;

namespace TableTennis
{
    [Serializable]
    public sealed class LeagueData
    {
        public int start, today;
        public bool over;
        public List<Fixture> mine = new List<Fixture>(), others = new List<Fixture>();
    }

    [Serializable] public sealed class OpenData { public CupPlan plan = new CupPlan(); public bool entered; public CupData cup = new CupData(); }
    [Serializable] public sealed class PastLeague { public int week, place, of, won, lost; }
    [Serializable] public sealed class PastOpen { public int week, entrants; public string outcome; }

    /// <summary>Everything that is saved about the trained player. Only plain fields, so that it can be stored as text.</summary>
    [Serializable]
    public sealed class CareerData
    {
        public int version = 1, week = 1, count, won, lost;
        public double tired;
        public double[] skills = { 10, 8, 8, 5, 2, 8, 10, 12 };
        public int[] records = new int[3]; // best run of each stroke
        public int[] seen = new int[24]; // for each partner and serve: returns to the left and to the right
        public List<string> done = new List<string>(), beaten = new List<string>();
        public LeagueData league = new LeagueData();
        public OpenData open = new OpenData();
        public List<PastLeague> leagues = new List<PastLeague>();
        public List<PastOpen> opens = new List<PastOpen>();

        public bool Usable => skills != null && skills.Length == 8 && skills.All(s => s >= 0 && s <= 100) && records?.Length == 3 && seen?.Length == 24
            && tired >= 0 && tired <= 100 && week >= 1 && league.start >= 1 && league.others.Count == 21 && open.plan.size > 0;
    }

    /// <summary>The league of the own club: for a month everybody plays everybody once, best of five. 0 is the person, 1 to 7 the rivals.</summary>
    public sealed class League
    {
        public const int Weeks = 4, PerDay = 2, BestOf = 5;
        public readonly LeagueData data;
        readonly int day;
        public League(LeagueData data, int day) { this.data = data; this.day = day; }

        public static string Name(int id) => id == 0 ? "나" : Person.Rivals[id - 1].name;

        public static LeagueData Draw(int week, int sessions, Func<double> random)
        {
            var pairs = new List<Fixture>();
            for (int a = 1; a <= 7; a++) for (int b = a + 1; b <= 7; b++) pairs.Add(random() < .5 ? new Fixture { a = a, b = b } : new Fixture { a = b, b = a });
            pairs = Chance.Shuffle(pairs, random);
            for (int n = 0; n < pairs.Count; n++)
            {
                pairs[n].day = n * Weeks * sessions / pairs.Count;
                pairs[n].seed = (int)Math.Floor(random() * 2147483648.0);
            }
            return new LeagueData { start = week, others = pairs };
        }

        /// <summary>Whom I have not played yet, from the weakest to the strongest.</summary>
        public List<int> Left => Enumerable.Range(1, 7).Where(id => !data.mine.Any(m => m.b == id)).ToList();
        public bool CanPlay => !data.over && data.today < PerDay && data.mine.Count < 7;

        /// <summary>Matches of the others whose result is still to be worked out, the next ones first.</summary>
        public List<Fixture> Missing => data.others.Where(m => !m.played).ToList();

        /// <summary>Best first: matches won, then fewer lost, then the difference in games, then in points.</summary>
        public List<Row> Table
        {
            get
            {
                int Lead(int[] s) => s[0] - s[1];
                var played = data.mine.Concat(data.others.Where(m => m.played && (data.over || m.day < day))).ToList();
                return Chance.Sorted(Row.Tally(Enumerable.Range(0, 8), played), (p, q) =>
                    p.won != q.won ? q.won - p.won : p.lost != q.lost ? p.lost - q.lost
                    : Lead(p.games) != Lead(q.games) ? Lead(q.games) - Lead(p.games) : Lead(q.points) - Lead(p.points));
            }
        }
    }

    /// <summary>What a day brought.</summary>
    public sealed class DayResult
    {
        public string kind, rival;
        public double[] before, tired = new double[2];
        public bool record, newWeek, won;
        public int[] games;
        public int hits, best, goods, sets, planned;
    }

    /// <summary>A beginner trains three times a week, gets tired, and slowly gets better. Port of src/career.js and src/league.js.</summary>
    public sealed class Career
    {
        public const int Sessions = 3;
        public const double GameTires = 5;
        static readonly double[] Again = { 1, .65, .4 }; // learned from the same thing for the second and third time
        static readonly double[] BoutTeaches = { .2, .2, .15, .08, .05, .2, .2, .35 }; // by Skill
        public static readonly string[] SkillNames = { "포핸드", "백핸드", "커트", "스매시", "치키타", "서브", "스텝", "체력" };

        readonly Func<double> random;
        public readonly CareerData data;

        public Career(Func<double> random, CareerData saved = null)
        {
            this.random = random;
            data = saved ?? new CareerData();
            if (saved == null) NewMonth();
        }

        public static string TimeOf(double weeks)
        {
            int months = (int)Math.Floor((weeks - 1) / 4.35), y = months / 12, m = months % 12;
            return months <= 0 ? "1개월 미만" : ((y > 0 ? $"{y}년 " : "") + (m > 0 ? $"{m}개월" : "")).Trim();
        }

        /// <summary>0 while fresh, 1 when worn out.</summary>
        public static double Wear(double tired) => Chance.Clamp((tired - 45) / 55, 0, 1);

        public double Average => data.skills.Aggregate(0.0, (a, b) => a + b) / 8;
        public string Rank => Average >= 75 ? "고수" : Average >= 55 ? "상급" : Average >= 35 ? "중급" : Average >= 20 ? "초급" : "입문";

        void NewMonth()
        {
            data.league = League.Draw(data.week, Sessions, random);
            data.open = new OpenData { plan = Cup.Announce(random) };
        }

        public League League => new League(data.league, (data.week - data.league.start) * Sessions + data.done.Count);

        /// <summary>The tournament is on: that day has to be finished first.</summary>
        public bool Away => data.open.entered && data.open.cup.outcome == "";

        public void EnterOpen()
        {
            data.open.cup = Cup.Enter(Entrant, data.open.plan, random);
            data.open.entered = true;
        }

        /// <summary>The result of a league match between two others.</summary>
        public void EnterOthers(Fixture m, int[] games, int[] points)
        {
            m.Enter(games, points);
            CloseMonth();
        }

        /// <summary>Once the month is over and all results are in, the league goes into the records and a new one starts.</summary>
        void CloseMonth()
        {
            var league = League;
            if (!data.league.over || league.Missing.Count > 0) return;
            var table = league.Table;
            int place = table.FindIndex(r => r.id == 0);
            data.leagues.Add(new PastLeague { week = data.week, place = place + 1, of = table.Count, won = table[place].won, lost = table[place].lost });
            NewMonth();
        }

        /// <summary>The player as an entrant of a match. Tiredness from practice is carried into it.</summary>
        public Person Entrant => new Person { weeks = data.week, count = data.count, skills = (double[])data.skills.Clone(), energy = 100 - .4 * data.tired };

        /// <summary>For each skill, how forgiving its timing is for the person at the keys.</summary>
        public double[] Ease => data.skills.Select(v => .9 + .6 * (v / 100) - .2 * Wear(data.tired)).ToArray();
        public double Speed => .4 + .5 * (data.skills[(int)Skill.Feet] / 100) - .08 * Wear(data.tired);

        void Learn(Skill skill, double part, double effect)
        {
            double now = data.skills[(int)skill];
            data.skills[(int)skill] = Math.Min(100, now + 2.8 * part * effect * Math.Pow(1 - now / 105, 2.4));
        }

        void Tire(double cost, double stamina) => data.tired = Chance.Clamp(data.tired + (cost > 0 ? cost * (1.15 - .6 * (stamina / 100)) : cost), 0, 100);

        DayResult Begin(string kind)
        {
            var r = new DayResult { kind = kind, before = (double[])data.skills.Clone() };
            r.tired[0] = data.tired;
            return r;
        }

        /// <summary>A match in the league or the tournament. It does not use up the day. games and points as [mine, theirs].</summary>
        public DayResult FinishMatch(bool league, Person rival, int[] games, int[] points)
        {
            var r = Begin(league ? "league" : "open");
            int nth = league ? data.league.today : data.open.cup.step + data.open.cup.rounds.Count;
            LearnFromBout(r, rival, games, (1 - .6 * Wear(data.tired)) * Again[Math.Min(nth, 2)]);
            Tire(GameTires * (games[0] + games[1]), r.before[(int)Skill.Stamina]);
            if (league)
            {
                data.league.today++;
                var m = new Fixture { a = 0, b = Array.FindIndex(Person.Rivals, p => p.name == rival.name) + 1 };
                m.Enter(games, points);
                data.league.mine.Add(m);
            }
            r.tired[1] = data.tired;
            return r;
        }

        public DayResult Rest() => Finish("rest", null, null);
        public DayResult Run() => Finish("run", null, null);
        public DayResult FinishOpen() => Finish("open", null, null);
        public DayResult Finish(Practice played) => Finish(played.stroke.key, played, null);
        public DayResult Finish(Bout played) => Finish("bout", null, played);

        DayResult Finish(string kind, Practice practice, Bout bout)
        {
            var r = Begin(kind);
            double effect = (1 - .6 * Wear(data.tired)) * (.9 + .2 * random());
            if (kind == "run") Learn(Skill.Stamina, 1, effect);
            if (practice != null) LearnFrom(r, practice, effect);
            if (bout != null) LearnFromBout(r, bout.rival, bout.games, effect);
            if (kind == "open") data.opens.Add(new PastOpen { week = data.week, entrants = data.open.cup.players.Count, outcome = data.open.cup.outcome });
            else if (kind != "rest") data.count++;
            Tire(practice != null ? 27 : kind == "run" ? 24 : kind == "bout" ? 30 : kind == "rest" ? -36 : 0, r.before[(int)Skill.Stamina]);
            data.done.Add(kind);
            data.league.today = 0;
            r.newWeek = data.done.Count >= Sessions;
            r.tired[1] = data.tired;
            if (!r.newWeek) return r;
            data.week++;
            data.done.Clear();
            data.tired = Math.Max(0, data.tired - 38 - 24 * (data.skills[(int)Skill.Stamina] / 100));
            if (data.week >= data.league.start + League.Weeks)
            {
                data.league.over = true;
                CloseMonth();
            }
            return r;
        }

        /// <summary>A match teaches a little of everything, more so when it was close or lost.</summary>
        void LearnFromBout(DayResult r, Person rival, int[] games, double effect)
        {
            r.won = games[0] > games[1];
            r.games = (int[])games.Clone();
            r.rival = rival.name;
            if (r.won) data.won++; else data.lost++;
            if (r.won && Person.Rivals.Any(p => p.name == rival.name) && !data.beaten.Contains(rival.name)) data.beaten.Add(rival.name);
            double share = games[1] == 0 ? .6 : 1; // an easy win
            for (int k = 0; k < 8; k++) Learn((Skill)k, BoutTeaches[k] * share, effect);
        }

        void LearnFrom(DayResult r, Practice p, double effect)
        {
            int stroke = Array.IndexOf(Stroke.All, p.stroke), partner = Array.IndexOf(Partner.All, p.partner);
            effect = effect * p.partner.gain * Again[Math.Min(data.done.Count(k => k == p.stroke.key), 2)];
            double kept = .6 * Math.Min(1, p.hits / 26.0) + .4 * Math.Min(1, p.best / 20.0);
            Learn(p.stroke.skill, .3 + .9 * kept, effect);
            Learn(Skill.Stamina, .45 * Math.Min(1, p.hits / 26.0), effect);
            var good = p.results.Where(x => x.good).ToList();
            if (p.results.Count > 0)
            {
                double share = good.Count / (double)p.results.Count;
                Learn(Skill.Serve, .35 + .45 * share, effect);
                Learn(Skill.Feet, .3 + .6 * share, effect);
                // No shot when the partner made a mistake before I attacked: a point, but nothing learned.
                foreach (var x in good)
                    if (x.shot == Shot.Drive) Learn(x.hand > 0 ? Skill.Fore : Skill.Back, .07, effect);
                    else if (x.shot == Shot.Smash) Learn(Skill.Smash, .16, effect);
                    else if (x.shot == Shot.Flick) Learn(Skill.Flick, .6, effect);
            }
            r.record = p.best > data.records[stroke] && data.records[stroke] > 0;
            data.records[stroke] = Math.Max(data.records[stroke], p.best);
            Array.Copy(p.seen, 0, data.seen, partner * 8, 8);
            r.hits = p.hits; r.best = p.best; r.goods = good.Count; r.sets = p.results.Count; r.planned = good.Count(x => x.planned);
        }

        /// <summary>A practice as this player would do it.</summary>
        public Practice NewPractice(Stroke stroke, Partner partner)
        {
            var seen = new int[8];
            Array.Copy(data.seen, Array.IndexOf(Partner.All, partner) * 8, seen, 0, 8);
            return new Practice(stroke, partner, Ease, Speed, seen, random);
        }
    }
}
