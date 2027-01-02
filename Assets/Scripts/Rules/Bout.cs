using System;
using System.Collections.Generic;
using System.Linq;

namespace TableTennis
{
    /// <summary>Somebody who plays matches. weeks: since they started. count: practices so far. skills: by Skill, 0 to 100.</summary>
    [Serializable]
    public sealed class Person
    {
        public string name = "나";
        public double weeks, energy = 100;
        public int count;
        public Rubber rubber;
        public double[] skills = new double[8];

        public double this[Skill s] => skills[(int)s];
        public double Strength => skills.Aggregate(0.0, (a, b) => a + b) / skills.Length;
        public Person Tired(double energy) { var p = (Person)MemberwiseClone(); p.energy = energy; return p; }

        static Person Of(string name, double weeks, int count, Rubber rubber, params double[] skills) => new Person { name = name, weeks = weeks, count = count, rubber = rubber, skills = skills };
        /// <summary>The people of the own club, from the weakest to the strongest.</summary>
        public static readonly Person[] Rivals =
        {
            Of("한걸음", 6, 14, Rubber.Tension, 16, 6, 9, 5, 0, 8, 10, 16),
            Of("송커트", 20, 45, Rubber.Tension, 13, 24, 36, 5, 4, 16, 16, 24),
            Of("문포핸", 44, 90, Rubber.Tension, 48, 26, 20, 28, 6, 24, 30, 32),
            Of("차백핸", 80, 170, Rubber.Tension, 34, 57, 44, 26, 32, 38, 40, 36),
            Of("노체력", 420, 420, Rubber.Tacky, 60, 52, 64, 40, 45, 66, 34, 14),
            Of("구드라", 260, 640, Rubber.Tacky, 78, 62, 48, 62, 44, 60, 66, 66),
            Of("진고수", 620, 1700, Rubber.Tension, 84, 88, 72, 78, 80, 80, 80, 74),
        };
    }

    /// <summary>Where to aim: at the opponent's forehand, backhand, or just behind the net.</summary>
    public enum Target { Fore, Back, Short }

    /// <summary>One player in a bout: a computer player whose level comes from its training.</summary>
    public sealed class Athlete : Cpu
    {
        const double Aimed = .85;
        readonly Bout bout;
        readonly Person person;
        readonly double[] defence;
        public Target target = Target.Fore;
        public double energy;
        public readonly double[] usedTo = new double[3]; // how used to being aimed at there, 0 to 1
        public bool timeout = true; // still has one

        /// <summary>0 for a beginner, towards 1 after many years: how well the spin of a ball is read.</summary>
        public static double Experience(double weeks) => weeks / (weeks + 70);

        static Level LevelOf(Person p)
        {
            double Of(Skill s, double least, double most) => least + (most - least) * p[s] / 100;
            double known = Experience(p.weeks);
            return new Level
            {
                reaction = .3 - .14 * known, speed = Of(Skill.Feet, .68, 1.05), read = 1.15 - .75 * known,
                spin = Of(Skill.Serve, .1, 1), smash = Of(Skill.Smash, .05, .85), cut = Of(Skill.Cut, .08, .3), lob = .12 - .1 * (p[Skill.Fore] / 100),
                bend = Of(Skill.Serve, 0, .14), slip = .03 - .02 * known, plan = 0, corner = 1, latest = .13,
                flick = p[Skill.Flick] > p[Skill.Cut] ? .7 : p[Skill.Flick] / 200,
            };
        }

        public Athlete(int side, Person person, Bout bout, Func<double> random) : base(side, LevelOf(person), random)
        {
            this.bout = bout; this.person = person; energy = person.energy;
            defence = new[] { person[Skill.Fore], person[Skill.Back], Math.Max(person[Skill.Cut], person[Skill.Flick]) };
            double average = (defence[0] + defence[1] + defence[2]) / 3;
            // A weak side falls further behind than in practice, as it is played on.
            for (int k = 0; k < 3; k++) defence[k] = Math.Min(defence[k], average + 1.7 * (defence[k] - average));
        }

        public double Stamina => person[Skill.Stamina];

        /// <summary>What the ball coming now asks for.</summary>
        public Target Facing(Match match)
        {
            var meet = match.players[side].meet;
            return match.isShort || meet?.flick != null ? Target.Short : meet?.hand < 0 ? Target.Back : Target.Fore;
        }

        /// <summary>Skill against such a ball as things stand, 0 to 100.</summary>
        public double Ready(Target t) =>
            Chance.Clamp(defence[(int)t] + -10 + 34 * usedTo[(int)t] + bout.Lift(side) + -26 * (1 - energy / 100), 0, 100);

        protected override double TimingOf(Match match)
        {
            var facing = Facing(match);
            return (.105 - .06 * Ready(facing) / 100) * (facing == Target.Short ? .6 : 1); // a short ball leaves no time to be late
        }

        protected override int PickSide(Match match)
        {
            int hand = target == Target.Fore ? 1 : target == Target.Back ? -1 : 0;
            int way = hand != 0 ? hand * match.ForehandOf(1 - side) : Any(-1, 1);
            return random() < Aimed ? way : -way;
        }

        protected override Order PickServe(Match match)
        {
            var serve = base.PickServe(match);
            int way = PickSide(match);
            bool isShort = target == Target.Short ? random() < Aimed + .1 : random() < .35;
            serve.x = way;
            if (serve.curve != 0) serve.curve = way;
            serve.y = isShort ? -dir : dir;
            return serve;
        }

        /// <summary>Playing short means stopping the ball just behind the net, which only works on a ball without much topspin.</summary>
        protected override Shot PickShot(BallState b, double top) =>
            target == Target.Short && top < .3 && random() < Aimed ? Shot.Cut : base.PickShot(b, top);

        protected override Shot Choose(Match match, double top, double spinSide, Shot picked) =>
            Stops && picked == Shot.Cut ? picked : base.Choose(match, top, spinSide, picked);
        protected override bool Stops => target == Target.Short;

        protected override Order Play(Match match)
        {
            var order = base.Play(match);
            order.x *= Chance.Between(.42, .75, person[match.players[side].meet?.hand < 0 ? Skill.Back : Skill.Fore] / 100);
            order.stop = target == Target.Short && order.shot == Shot.Cut;
            return order;
        }
    }

    /// <summary>
    /// A match of the trained player, who plays by itself, as well as it was trained; the person picks where to aim.
    /// The winner is not rolled in advance: the points follow from how well each ball is timed and read. Port of src/bout.js.
    /// </summary>
    public sealed class Bout : Match
    {
        public const double Frame = 1 / 60.0;
        public static readonly string[] TargetArrows = { "←", "→", "↓" }, TargetNames = { "포핸드 쪽", "백핸드 쪽", "네트 앞" };
        static readonly string[] Mine = { "포핸드", "백핸드", "짧은 공 처리" };
        const int Enough = 4; // after this many points in a row against it, the opponent takes its timeout

        public readonly Person rival;
        public readonly Athlete[] athletes;
        public int runSide, runCount; // points in a row
        public readonly int[,] notes = new int[3, 2]; // my points won and lost with each target
        public bool choosing; // waiting for the person to pick a target
        public string notice = "상대의 약한 곳을 찾아보세요";
        int? asked;
        double played;

        static double[] Each(Person a, Person b, Func<Person, double> of) => new[] { of(a), of(b) };

        public Bout(Person me, Person rival, Func<double> random, int bestOf = 3, bool every = false)
            : base(random, Each(me, rival, p => .68 + .37 * (p[Skill.Feet] / 100)), Each(me, rival, p => .3 - .14 * Athlete.Experience(p.weeks)), bestOf, every, new[] { me.rubber, rival.rubber })
        {
            this.rival = rival;
            athletes = new[] { new Athlete(0, me, this, random), new Athlete(1, rival, this, random) };
            choosing = true;
            Plot();
        }

        /// <summary>A run of points gives confidence.</summary>
        public double Lift(int side) => runSide == side && runCount > 1 ? Math.Min(8, (runCount - 1) * 2.5) : 0;

        protected override void StartPoint()
        {
            base.StartPoint();
            if (athletes == null) return; // called by the constructor of Match
            bool fresh = scores[0] + scores[1] == 0;
            if (fresh) NextGame();
            if (!fresh && Server == asked) return;
            choosing = true;
            notice = Report(fresh);
            Plot();
        }

        /// <summary>What the last points showed, for the person.</summary>
        string Report(bool fresh)
        {
            Athlete me = athletes[0], other = athletes[1];
            if (runSide == 0 && runCount >= Enough && other.timeout)
            {
                PauseFor(1);
                return $"{rival.name}의 작전 시간! 내 연속 득점 기세가 끊겼습니다";
            }
            if (fresh) return "새 게임입니다. 서로 조금 쉬었고, 익숙해진 것도 조금 잊었습니다";
            if (other.usedTo[(int)me.target] > .6) return $"상대가 {TargetNames[(int)me.target]} 공에 익숙해졌습니다. 바꿔 볼까요?";
            if (runSide == 1 && runCount >= 3 && me.timeout) return $"{runCount}점을 내리 잃었습니다. T로 작전 시간을 쓸 수 있습니다";
            return $"상대는 내 {Mine[(int)other.target]}를 노렸습니다";
        }

        void NextGame()
        {
            runSide = runCount = 0;
            foreach (var a in athletes)
            {
                a.energy = Math.Min(100, a.energy + 12);
                for (int k = 0; k < 3; k++) a.usedTo[k] *= .6;
            }
        }

        /// <summary>The opponent aims where I look weakest. With little experience it often misjudges that.</summary>
        void Plot()
        {
            double doubt = 45 * (1 - Athlete.Experience(rival.weeks)) + 8, least = double.PositiveInfinity;
            for (int k = 0; k < 3; k++)
            {
                double seen = athletes[0].Ready((Target)k) + (random() - .5) * 2 * doubt;
                if (seen < least) { least = seen; athletes[1].target = (Target)k; }
            }
        }

        public void Choose(Target target)
        {
            athletes[0].target = target;
            asked = Server;
            choosing = false;
        }

        public bool CanPause => choosing && athletes[0].timeout;

        /// <summary>This side takes its timeout.</summary>
        public void PauseFor(int side)
        {
            Athlete taker = athletes[side], other = athletes[1 - side];
            taker.timeout = false;
            taker.energy = Math.Min(100, taker.energy + 18);
            other.energy = Math.Min(100, other.energy + 8);
            if (runSide != side) { runSide = side; runCount = 0; }
        }

        public List<MatchEvent> Play(double dt) =>
            choosing ? new List<MatchEvent>() : Update(dt, new[] { athletes[0].Think(this, dt), athletes[1].Think(this, dt) });

        /// <summary>Where someone would aim who knows only what the screen shows.</summary>
        public Target Suggest()
        {
            double best = double.NegativeInfinity;
            var pick = Target.Fore;
            for (int k = 0; k < 3; k++)
            {
                int won = notes[k, 0], lost = notes[k, 1];
                double worth = (won + 1.5) / (won + lost + 3) - .35 * athletes[1].usedTo[k] + random() * .05;
                if (worth > best) { best = worth; pick = (Target)k; }
            }
            return pick;
        }

        /// <summary>Plays on with nobody at the keys, at most this many frames. True once it is over.</summary>
        public bool PlayOn(int frames = int.MaxValue, Func<Target> aim = null)
        {
            for (; phase != Phase.Over && frames > 0; frames--, played += Frame)
            {
                if (played > 6000) throw new Exception("시합이 끝나지 않습니다");
                if (choosing)
                {
                    if (CanPause && runSide == 1 && runCount >= 4) PauseFor(0);
                    Choose(aim == null ? Suggest() : aim());
                }
                Play(Frame);
            }
            return phase == Phase.Over;
        }

        /// <summary>Points of all games together: [mine, theirs].</summary>
        public int[] Points => new[] { history.Sum(s => s[0]), history.Sum(s => s[1]) };

        /// <summary>Even a ball that was reached can go wrong, the more so the less skill there is for it.</summary>
        protected override void Strike(Player p, Order input, Timed timed, List<MatchEvent> events)
        {
            var a = athletes[p.side];
            double chance = Chance.Between(.2, .005, a.Ready(a.Facing(this)) / 100) + (timed.grade == "off" ? .06 : 0) + (input.stop ? .09 : 0);
            base.Strike(p, input, timed, events);
            if (random() >= chance) return;
            if (random() < .55) Flight.AimAtNet(ball, Flight.TableZ + 6);
            else ball.vy *= 1.35;
        }

        protected override void Score(int side, string reason, List<MatchEvent> events)
        {
            runCount = runSide == side ? runCount + 1 : 1;
            runSide = side;
            for (int n = 0; n < 2; n++)
            {
                var a = athletes[n];
                a.energy = Math.Max(0, a.energy - (.7 + .22 * rally) * (1.25 - a.Stamina / 100));
                for (int k = 0; k < 3; k++) a.usedTo[k] = Clamp(a.usedTo[k] + (k == (int)athletes[1 - n].target ? .13 : -.09), 0, 1);
            }
            notes[(int)athletes[0].target, side]++;
            base.Score(side, reason, events);
        }
    }
}
