using System;

namespace TableTennis
{
    public sealed class Level
    {
        public string name;
        public double reaction, speed, smash, lob, cut, corner, read, spin, timing, bend, slip, tempo, plan, flick;
        public static readonly Level[] All =
        {
            new Level { name = "쉬움", reaction = 0.32, speed = 0.72, smash = 0.1, lob = 0.35, cut = 0.1, corner = 0.15, read = 1.1, spin = 0.2, timing = 0.1, bend = 0.05, slip = 0.05, tempo = 1.1, plan = 0.2, flick = 0.05 },
            new Level { name = "보통", reaction = 0.25, speed = 0.86, smash = 0.35, lob = 0.18, cut = 0.22, corner = 0.45, read = 0.75, spin = 0.55, timing = 0.072, bend = 0.1, slip = 0.02, tempo = 1.3, plan = 0.55, flick = 0.3 },
            new Level { name = "어려움", reaction = 0.16, speed = 1, smash = 0.75, lob = 0.1, cut = 0.25, corner = 0.8, read = 0.45, spin = 0.9, timing = 0.045, bend = 0.14, slip = 0.01, tempo = 1.45, plan = 0.9, flick = 0.6 },
        };
    }

    /// <summary>Computer opponent, a port of src/cpu.js. It only gives the orders a person could give.</summary>
    public sealed class Cpu
    {
        const double Beat = 0.46;
        readonly int side, dir;
        readonly Level level;
        readonly Func<double> random;
        bool planned, swung;
        double error;
        bool? lean;
        bool serving;
        double serveEnd;
        public double serveTime, thinking; // for showing how it bounces the ball before a serve
        public bool Serving => serving;
        Order serveOrder;
        bool hasIdea, ideaOpen;
        Shot ideaShot;
        int ideaAim;

        public Cpu(int side, Level level, Func<double> random)
        {
            this.side = side; dir = Match.DirOf(side); this.level = level; this.random = random;
        }

        T Any<T>(params T[] list) => list[(int)Math.Floor(random() * list.Length)];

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
            if (match.phase == Phase.Serve) hasIdea = false;
            var meet = match.players[side].meet;
            if (match.phase != Phase.Rally || meet?.flick == null) lean = null;
            else if (lean == null) lean = random() < level.flick;
            if (match.phase != Phase.Rally || match.canReturn != side) { planned = swung = false; return idle; }
            if (!planned)
            {
                double spread = level.timing * (match.ball.pace > 430 ? 1.5 : 1);
                double bell = (random() + random() + random() + random() - 2) * 1.73;
                error = random() < level.slip ? 0.3 : Math.Min(bell * spread, 1);
                planned = true;
            }
            if (swung) return idle;
            if (match.clock < (lean == true ? meet.flickAt : meet.at) + error) return idle;
            return Play(match);
        }

        void PrepareServe(Match match)
        {
            double Between(double least, double most) => least + random() * (most - least);
            serveOrder = PickServe(match);
            hasIdea = false;
            if (random() < level.plan)
            {
                var kind = serveOrder.shot;
                ideaShot = kind == Shot.Cut ? Any(Shot.Drive, Shot.Drive, Shot.Smash)
                    : kind == Shot.Drive ? Any(Shot.Drive, Shot.Smash)
                    : kind == Shot.Lob ? Any(Shot.Smash, Shot.Drive, Shot.Side) : Any(Shot.Smash, Shot.Drive);
                int drawn = kind == Shot.Lob || serveOrder.curve != 0
                    ? Math.Sign(serveOrder.curve != 0 ? serveOrder.curve : serveOrder.x) : Math.Sign(serveOrder.x);
                ideaAim = drawn != 0 ? -drawn : Any(-1, 1);
                hasIdea = ideaOpen = true;
            }
            double bounces = Math.Floor(Between(2, 4) + 0.5);
            bool heavy = match.scores[0] >= Tuning.WinScore - 1 || match.scores[1] >= Tuning.WinScore - 1;
            thinking = bounces * Beat;
            serveEnd = thinking + Between(0.9, 1.4) + (heavy ? 0.5 : 0);
            serveTime = 0;
            serving = true;
        }

        Order PickServe(Match match)
        {
            int Either() => random() < 0.5 ? -1 : 1;
            double power = 0.25 + 0.7 * Math.Min(1, level.spin + random() * 0.4);
            var shot = Any(Shot.Lob, Shot.Drive, Shot.Smash, Shot.Cut);
            int curve = random() < level.bend * 2 ? Either() : 0;
            double x = shot == Shot.Lob ? Either() : PickSide(match);
            return new Order { x = x, curve = curve, y = Either(), shot = shot, power = power };
        }

        Order Play(Match match)
        {
            var b = match.ball;
            double top = Misjudge(b.top), spinSide = Misjudge(b.side);
            bool flick = lean == true && match.CanFlick(side);
            bool idea = false;
            if (!flick && hasIdea && ideaOpen && match.rally == 1)
            {
                idea = ideaShot != Shot.Smash || CanSmash(b, top);
                ideaOpen = false;
            }
            var shot = flick ? Shot.Flick : idea ? ideaShot : PickShot(b, top);
            double wanted = (shot == Shot.Drive || shot == Shot.Side) && top < 0 ? -top : Tuning.PowerBase + random() * Tuning.PowerRange;
            double power = Math.Min(Tuning.PowerBase + Tuning.PowerRange, Math.Max(Tuning.PowerBase - Tuning.PowerRange, wanted));
            double shift = Match.ContactOf(shot, power, top, spinSide).shift;
            double aim = Math.Abs(shift) > 25 ? 0 : idea ? ideaAim : PickSide(match);
            double x = Math.Min(1, Math.Max(-1, aim - shift / Tuning.Steer));
            int curve = 0;
            if (shot == Shot.Side || ((shot == Shot.Drive || shot == Shot.Cut) && random() < level.bend))
                curve = Math.Sign(x) != 0 ? Math.Sign(x) : Any(-1, 1);
            swung = true;
            return new Order { x = x, curve = curve, y = dir * (power - Tuning.PowerBase) / Tuning.PowerRange, shot = shot };
        }

        double Misjudge(double spin)
        {
            if (spin == 0) return 0;
            double off = level.read * Math.Min(1, 0.2 + Math.Abs(spin));
            return spin + (random() + random() - 1) * off;
        }

        int PickSide(Match match)
        {
            if (random() > level.corner) return 0;
            double opponent = match.players[1 - side].x;
            if (Math.Abs(opponent) < 12) return random() < 0.5 ? -1 : 1;
            return opponent > 0 ? -1 : 1;
        }

        static double HeightOf(BallState b) => b.z + b.vz * 0.03 - 0.5 * Flight.Gravity * 0.03 * 0.03 - Flight.TableZ;
        static bool CanSmash(BallState b, double top) => HeightOf(b) > Tuning.SmashHeight + 1 && top > -0.4;

        Shot PickShot(BallState b, double top)
        {
            if (CanSmash(b, top) && random() < level.smash) return Shot.Smash;
            if (top < 0.65 && random() < level.cut * (HeightOf(b) < 8 ? 1.6 : 0.7)) return Shot.Cut;
            if (random() < level.bend) return Shot.Side;
            return random() < level.lob ? Shot.Lob : Shot.Drive;
        }
    }
}
