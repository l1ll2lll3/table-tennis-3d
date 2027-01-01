using System;
using System.Collections.Generic;
using System.Linq;

namespace TableTennis
{
    public sealed class Level
    {
        public string name;
        public double reaction, speed, smash, lob, cut, corner, read, spin, timing, bend, slip, tempo, plan, flick;
        public double latest = 1; // it swings at least this late instead of not at all
        public bool variety; // every kind of stroke gets its turn
        public static readonly Level[] All =
        {
            new Level { name = "쉬움", reaction = 0.32, speed = 0.72, smash = 0.1, lob = 0.35, cut = 0.1, corner = 0.15, read = 1.1, spin = 0.2, timing = 0.1, bend = 0.05, slip = 0.05, tempo = 1.1, plan = 0.2, flick = 0.05 },
            new Level { name = "보통", reaction = 0.25, speed = 0.86, smash = 0.35, lob = 0.18, cut = 0.22, corner = 0.45, read = 0.75, spin = 0.55, timing = 0.072, bend = 0.1, slip = 0.02, tempo = 1.3, plan = 0.55, flick = 0.3 },
            new Level { name = "어려움", reaction = 0.16, speed = 1, smash = 0.75, lob = 0.1, cut = 0.25, corner = 0.8, read = 0.45, spin = 0.9, timing = 0.045, bend = 0.14, slip = 0.01, tempo = 1.45, plan = 0.9, flick = 0.6 },
        };
        /// <summary>For watching two computers play: few mistakes, and every kind of shot gets its turn.</summary>
        public static readonly Level Showcase = new Level { name = "자동", reaction = 0.16, speed = 1, smash = 0.8, cut = 0.3, corner = 0.5, read = 0.5, spin = 0.7, timing = 0.06, bend = 0.25, slip = 0.01, tempo = 1.3, plan = 1, flick = 0.6, variety = true };
    }

    /// <summary>Whoever gives the orders for one side.</summary>
    public interface IMind { Order Think(Match match, double dt); }

    /// <summary>A serve and the attack it should set up.</summary>
    public sealed class Idea
    {
        public enum State { Planned, Kept, Changed }
        public Order serve;
        public bool isLong;
        public Shot shot;
        public int aim;
        public State state;
    }

    /// <summary>Computer opponent, a port of src/cpu.js. It only gives the orders a person could give.</summary>
    public class Cpu : IMind
    {
        const double Beat = 0.46;
        protected readonly int side, dir;
        protected readonly Level level;
        protected readonly Func<double> random;
        readonly Dictionary<string, int> used; // for variety; two players can share it
        bool planned, swung, serving;
        double error, serveEnd, serveTime;
        bool? lean;
        Order serveOrder;
        public Idea idea;

        public Cpu(int side, Level level, Func<double> random, Dictionary<string, int> used = null)
        {
            this.side = side; dir = Match.DirOf(side); this.level = level; this.random = random;
            this.used = used ?? new Dictionary<string, int>();
        }

        protected T Any<T>(params T[] list) => list[(int)Math.Floor(random() * list.Length)];
        int Either() => random() < 0.5 ? -1 : 1;

        public Order Think(Match match, double dt)
        {
            var idle = new Order();
            if (match.phase == Phase.Serve && match.Server == side)
            {
                if (!serving) PrepareServe(match);
                serveTime += dt;
                if (serveTime < serveEnd) return idle;
                serving = false;
                return serveOrder;
            }
            if (match.phase == Phase.Serve) idea = null;
            var meet = match.players[side].meet;
            if (match.phase != Phase.Rally || meet?.flick == null) lean = null;
            else if (lean == null) lean = random() < level.flick * (Tuning.Flow ? 0.45 : 1);
            if (match.phase != Phase.Rally || match.canReturn != side) { planned = swung = false; return idle; }
            if (!planned)
            {
                double spread = TimingOf(match) * (match.ball.pace > 430 ? 1.5 : 1);
                if (Tuning.Flow)
                {
                    // Measured from two matches of good players: few points end at once, half of them after 6 to 8 strokes, long ones are rare.
                    bool skilled = level.timing > 0 && level.timing < 0.07;
                    int drives = Math.Max(0, match.rally - 1);
                    spread *= skilled ? 1 + 1.4 * Math.Min(4, Math.Max(0, drives - 3)) : 1 + 0.12 * Math.Min(8, drives);
                    // The first hard attack can decide the point.
                    if (level.timing > 0 && level.timing < 0.09) spread *= 1 + (skilled ? 0.3 : 1) * Math.Min(1, Math.Max(0, (match.ball.pace - 320) / 130));
                }
                double bell = (random() + random() + random() + random() - 2) * 1.73;
                error = random() < level.slip ? 0.3 : Math.Min(bell * spread, level.latest);
                // A good player who is that late mostly loses the ball instead of floating it: a high ball comes up in about one point in four.
                if (Tuning.Flow && level.timing > 0 && level.timing < 0.07 && Math.Abs(error) > Tuning.Good && Math.Abs(error) <= Tuning.FloatLate && random() < 0.6)
                    error = Math.Sign(error) * (Tuning.FloatLate + 0.015);
                planned = true;
            }
            if (swung) return idle;
            if (match.clock < (lean == true ? meet.flickAt : meet.at) + error) return idle;
            return Play(match);
        }

        /// <summary>How far off the timing of the next stroke can be, in seconds.</summary>
        protected virtual double TimingOf(Match match) => level.timing;

        void PrepareServe(Match match)
        {
            double Between(double least, double most) => least + random() * (most - least);
            serveOrder = PickServe(match);
            idea = null;
            if (random() < level.plan)
            {
                var kind = serveOrder.shot;
                var shot = kind == Shot.Cut ? Any(Shot.Drive, Shot.Drive, Shot.Smash)
                    : kind == Shot.Drive ? Any(Shot.Drive, Shot.Smash)
                    : kind == Shot.Lob ? Any(Shot.Smash, Shot.Drive, Shot.Side) : Any(Shot.Smash, Shot.Drive);
                if (Tuning.Flow) shot = Shot.Drive; // the third ball is where the drives begin
                int drawn = Math.Sign(serveOrder.curve != 0 ? serveOrder.curve : serveOrder.x);
                idea = new Idea { serve = serveOrder, isLong = serveOrder.y * dir > 0, shot = shot, aim = drawn != 0 ? -drawn : Any(-1, 1) };
            }
            double bounces = Math.Floor(Between(2, 4) + 0.5);
            bool heavy = match.scores[0] >= Tuning.WinScore - 1 || match.scores[1] >= Tuning.WinScore - 1;
            serveEnd = bounces * Beat + Between(0.9, 1.4) + (heavy ? 0.5 : 0);
            serveTime = 0;
            serving = true;
        }

        protected virtual Order PickServe(Match match)
        {
            double power = 0.25 + 0.7 * Math.Min(1, level.spin + random() * 0.4);
            if (level.variety && (!Tuning.Flow || random() < 0.3)) return NextServe(match, power);
            if (Tuning.Flow) return UsualServe(match, power);
            var shot = Any(Shot.Lob, Shot.Drive, Shot.Smash, Shot.Cut);
            int curve = random() < level.bend * 2 ? Either() : 0;
            double x = shot == Shot.Lob ? Either() : PickSide(match);
            return new Order { x = x, curve = curve, y = Either(), shot = shot, power = power };
        }

        /// <summary>Mostly cut and sidespin, and mostly short. Now and then a fast long one as a surprise.</summary>
        Order UsualServe(Match match, double power)
        {
            double roll = random();
            int way = Either();
            if (roll < 0.45) return new Order { x = PickSide(match), y = random() < 0.9 ? -dir : dir, shot = Shot.Cut, power = power };
            if (roll < 0.9)
            {
                bool mixed = random() < level.bend * 2; // sidespin with backspin
                return new Order { x = way, curve = mixed ? way : 0, y = random() < 0.8 ? -dir : dir, shot = mixed ? Shot.Cut : Shot.Lob, power = power };
            }
            return new Order { x = PickSide(match), y = dir, shot = random() < 0.7 ? Shot.Drive : Shot.Smash, power = power };
        }

        /// <summary>What a player in a hall would do with this ball.</summary>
        Shot UsualShot(Match match, double top, double spinSide)
        {
            var b = match.ball;
            // Nobody cuts a ball that is up: it is hit, smashed when high enough.
            if (match.lofted) return CanSmash(b, top) && random() < 0.5 + 0.5 * level.smash ? Shot.Smash : Shot.Drive;
            if (match.players[1 - side].shot == Shot.Smash && match.rally > 1) return random() < 0.7 ? Shot.Lob : Shot.Drive; // only getting it back counts
            if (match.rally == 0 && Match.HasGrain(b)) return random() < 0.8 ? Shot.Cut : Shot.Drive; // along the spin
            if (top < -0.15)
            {
                bool near = match.isShort;
                double cut = (near ? 0.45 : 0.15) + level.cut - 0.15 * Math.Max(0, match.rally - 1); // cut against cut ends soon
                return random() < cut ? Shot.Cut : Shot.Drive;
            }
            if (top > 0.25 && match.rally > 0 && random() < level.cut * 0.5) return Shot.Cut; // takes the pace out of a drive
            return random() < level.bend * 0.6 ? Shot.Side : Shot.Drive;
        }

        sealed class Kind { public string group; public Shot shot; public int curve; public bool isLong; }

        /// <summary>Every kind of serve in turn: the ones used least so far come first.</summary>
        Order NextServe(Match match, double power)
        {
            int drive = Either(), cut = Either();
            var kinds = new List<Kind>();
            void Both(Shot shot, int curve)
            {
                foreach (bool isLong in new[] { true, false }) kinds.Add(new Kind { group = $"{shot} {curve}/{isLong}", shot = shot, curve = curve, isLong = isLong });
            }
            Both(Shot.Drive, 0); Both(Shot.Cut, 0); Both(Shot.Smash, 0); Both(Shot.Lob, -1); Both(Shot.Lob, 1);
            kinds.Add(new Kind { group = "mixed drive", shot = Shot.Drive, curve = drive, isLong = Any(true, false) });
            kinds.Add(new Kind { group = "mixed cut", shot = Shot.Cut, curve = cut, isLong = Any(true, false) });
            var k = LeastUsed(kinds, o => o.group);
            return new Order { x = k.curve != 0 ? k.curve : PickSide(match), curve = k.curve, y = k.isLong ? dir : -dir, shot = k.shot, power = power };
        }

        T LeastUsed<T>(List<T> options, Func<T, string> group)
        {
            int Count(T o) => used.TryGetValue(group(o), out int n) ? n : 0;
            int least = options.Min(Count);
            var pick = Any(options.Where(o => Count(o) == least).ToArray());
            used[group(pick)] = least + 1;
            return pick;
        }

        protected virtual Order Play(Match match)
        {
            var b = match.ball;
            double top = Misjudge(b.top, b.odd), spinSide = Misjudge(b.side, b.odd);
            var rubber = match.rubbers[side];
            bool flick = lean == true && match.CanFlick(side);
            bool follow = false;
            if (!flick && idea != null && idea.state == Idea.State.Planned && match.rally == 1)
            {
                follow = Tuning.Flow ? !match.lofted : idea.shot != Shot.Smash || CanSmash(b, top);
                idea.state = follow ? Idea.State.Kept : Idea.State.Changed;
                if (follow && level.variety) used[idea.shot.ToString()] = (used.TryGetValue(idea.shot.ToString(), out int n) ? n : 0) + 1;
            }
            var shot = flick ? Shot.Flick : follow ? idea.shot : PickShot(b, top);
            if (Tuning.Flow && !flick && !follow && !(level.variety && random() < (match.lofted ? 0.03 : 0.1))) shot = Choose(match, top, spinSide, shot);
            double wanted = (shot == Shot.Drive || shot == Shot.Side) && top < 0 ? -top : Tuning.PowerBase + random() * Tuning.PowerRange;
            double power = Math.Min(Tuning.PowerBase + Tuning.PowerRange, Math.Max(Tuning.PowerBase - Tuning.PowerRange, wanted));
            if (level.variety && !follow && !flick && random() < 0.35)
            {
                var soft = Match.ContactOf(shot, 0.3, top, spinSide, rubber); // now and then a soft touch, where the spin allows it
                if (soft.pop == 0 && soft.dip == 0) power = 0.3;
            }
            if (Tuning.Flow && shot == Shot.Cut && b.top > 0.25) power = Math.Abs(match.players[side].y) < 158 || random() < 0.3 ? 0.35 : 0.9; // near the table short, farther back a chop
            if (Tuning.Flow && shot == Shot.Cut && Match.HasGrain(b) && !Stops)
            {
                swung = true;
                return new Order { x = -0.5 * Math.Sign(b.side), y = dir * (power - Tuning.PowerBase) / Tuning.PowerRange, shot = shot };
            }
            double shift = Match.ContactOf(shot, power, top, spinSide, rubber).shift;
            double aim = Math.Abs(shift) > 25 ? 0 : follow ? idea.aim : PickSide(match);
            double x = Math.Min(1, Math.Max(-1, aim - shift / Tuning.Steer));
            int curve = 0;
            if (shot == Shot.Side || ((shot == Shot.Drive || shot == Shot.Cut) && random() < level.bend))
                curve = Math.Sign(x) != 0 ? Math.Sign(x) : Any(-1, 1);
            swung = true;
            return new Order { x = x, curve = curve, y = dir * (power - Tuning.PowerBase) / Tuning.PowerRange, shot = shot };
        }

        /// <summary>picked: what would be played without the usual order of things.</summary>
        protected virtual Shot Choose(Match match, double top, double spinSide, Shot picked) => UsualShot(match, top, spinSide);
        protected virtual bool Stops => false; // cuts are meant to stay just behind the net

        double Misjudge(double spin, bool odd)
        {
            if (spin == 0) return 0;
            double off = level.read * Math.Min(1, 0.2 + Math.Abs(spin)) * (odd ? 1.6 : 1);
            return spin + (random() + random() - 1) * off;
        }

        protected virtual int PickSide(Match match)
        {
            if (random() > level.corner) return 0;
            double opponent = match.players[1 - side].x;
            if (Math.Abs(opponent) < 12) return Either();
            return opponent > 0 ? -1 : 1;
        }

        static double HeightOf(BallState b) => b.z + b.vz * 0.03 - 0.5 * Flight.Gravity * 0.03 * 0.03 - Flight.TableZ;
        static bool CanSmash(BallState b, double top) => HeightOf(b) > Tuning.SmashHeight + 1 && top > -0.4;

        protected virtual Shot PickShot(BallState b, double top)
        {
            bool smash = CanSmash(b, top);
            if (level.variety)
            {
                var shots = new List<Shot> { Shot.Drive, Shot.Lob, Shot.Side };
                if (top < 0.65) shots.Add(Shot.Cut);
                if (smash) shots.Add(Shot.Smash);
                return random() < 0.3 ? Any(shots.ToArray()) : LeastUsed(shots, s => s.ToString());
            }
            if (smash && random() < level.smash) return Shot.Smash;
            if (top < 0.65 && random() < level.cut * (HeightOf(b) < 8 ? 1.6 : 0.7)) return Shot.Cut;
            if (random() < level.bend) return Shot.Side;
            return random() < level.lob ? Shot.Lob : Shot.Drive;
        }
    }
}
