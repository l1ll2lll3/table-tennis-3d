using System;
using System.Collections.Generic;

namespace TableTennis
{
    public enum Shot { None, Drive, Lob, Smash, Cut, Side, Flick }
    public enum Phase { Serve, Toss, Rally, Point, Over }
    public enum EventType { Swing, Hit, Bounce, Net, Point, Game, Over, Stage, Early }
    /// <summary>Right-handed shakehand, or left-handed penhold, which hits the backhand with the back of the blade and covers more of the table with the forehand.</summary>
    public enum Style { Shakehand, LeftPenhold }
    public enum Rubber { Tension, Tacky, Anti }

    public struct Order
    {
        public double x, y, power; // power 0 = worked out from y
        public int curve;
        public Shot shot;
        public bool stop; // a cut that stays just behind the net
    }

    public sealed class MatchEvent
    {
        public EventType type;
        public int side, hand, curve, rally;
        public Shot shot; // on a serve: its kind
        public bool serve, isLong, cut;
        public bool lifted, pushed, floated, stopped, chopped; // a drive off backspin, a push along the sidespin, a mistimed ball that went up, a drive cut short or chopped
        public double power, x, y, z;
        public string timing, reason;
    }

    public class Spot { public double x, y, z, time; }

    public sealed class Meet : Spot
    {
        public int hand;
        public Spot flick; // where a chiquita is possible, or null
        public double flickAt, at, from, standX, standY;
        public bool handOnly; // nothing but the hand is known yet
        public bool gone; // the partner in a practice lets it go by
    }

    public sealed class Player
    {
        public int side;
        public double x, y;
        public bool moving, hasHit;
        public double? swingTime, pressedAt;
        public Shot shot = Shot.Drive;
        public Meet meet;
        public Order order;
    }

    public struct Contact { public double pop, dip, shift, top, side; public Shot shot; }
    public struct Timed { public string grade, label; public double error; }

    sealed class Quality
    {
        public double time, steer, scatter, spin, forgive, pull, shorter;
        public static Quality Of(string grade) => grade == "perfect" ? Perfect : grade == "good" ? Good : Off;
        static readonly Quality Perfect = new Quality { time = 0.88, steer = 62, scatter = 0.05, spin = 1.1, forgive = 0.1 };
        static readonly Quality Good = new Quality { time = 1, steer = 48, scatter = 0.1, spin = 1 };
        static readonly Quality Off = new Quality { time = 1.25, steer = 34, scatter = 0.56, spin = 0.6, pull = 30, shorter = 0.06 };
    }

    /// <summary>What a rubber does. grab: how much the incoming spin acts on it. keep: share of it that stays on the ball.</summary>
    public sealed class RubberKind
    {
        public string name;
        public double hardness, speed, spin, grab, keep;
        static readonly RubberKind[] all =
        {
            new RubberKind { name = "텐션", hardness = 36, speed = 1, spin = 1, grab = 1, keep = 0 },
            new RubberKind { name = "점착", hardness = 44, speed = .98, spin = 1.2, grab = 1.15, keep = 0 },
            new RubberKind { name = "안티스핀", hardness = 25, speed = .8, spin = .28, grab = .2, keep = .45 },
        };
        public static RubberKind Of(Rubber r) => all[(int)r];

        double Gain(double power) => 1 + .4 * ((hardness - 36) / 8) * (power - Tuning.PowerBase);
        public double SpeedAt(double power) => speed * (1 + (Gain(power) - 1) / 2);
        public double SpinAt(double power) => spin * Gain(power);
    }

    public static class Tuning
    {
        /// <summary>
        /// Rallies go the way they do in a hall: cut and sidespin serves, a cut or a drive off the cut, a push along the
        /// sidespin, then drives, until one is mistimed, goes up, and is smashed. Off = exactly the rules of the 2D game.
        /// </summary>
        public static bool Flow = true;
        public const double FloatLate = 0.165; // mistimed by more than this, the ball is simply lost
        public const int WinScore = 11;
        public const double AreaX = 150, AreaNear = 138, AreaFar = 200;
        public const double ServeX = 58, ServeNear = 146, ServeFar = 165, Home = 160;
        public const double SwingLength = 0.3;
        public const double TossTime = 0.62, TossFrom = 27, TossStrike = 40;
        public const double FeetSpeed = 150, Stand = 22, Reach = 47, Stretch = 32, ReachForward = 16;
        public const double Perfect = 0.05, Good = 0.115, Late = 0.19, Lead = 0.03, Hold = 0.12, FlickShare = 0.8;
        public const double LeanNear = 50, LeanFar = 108, LeanRise = 0.7, LeanAcross = 40;
        public const double PowerBase = 0.6, PowerRange = 0.35, ServePower = 0.85;
        public const double MaxTop = 1.1, MaxBack = 1, MaxSide = 0.95;
        public const double SmashHeight = 14, Steer = 50, LiftTime = 1.15;
    }

    /// <summary>
    /// Table tennis rules and strokes: a port of src/match.js with automatic feet.
    /// Side 0 is the near player, side 1 the far one. Knows nothing about Unity, so it can be tested on its own.
    /// </summary>
    public class Match
    {
        public readonly int bestOf;
        public readonly bool every; // all games are played, even when it is already decided
        public Rubber[] rubbers;
        public readonly Style[] styles;
        protected readonly Func<double> random;
        readonly double[] speed, reaction;
        public double clock;
        double carry;
        public int[] scores = { 0, 0 }, games = { 0, 0 };
        public List<int[]> history = new List<int[]>();
        public int? gameWinner, winner, lastHitter, canReturn;
        int firstServer;
        public Player[] players;
        public Phase phase;
        protected double pause;
        public double tossTime;
        Order tossOrder;
        public int rally;
        public bool isServe, serveBounced;
        public bool isShort; // the ball that may be hit now is short enough for a chiquita
        public BallState ball;
        public Contact? lastContact;
        public bool lofted; // the last stroke sent the ball up: a lob, a mistimed drive, a cut that popped up

        public Match(Func<double> random, double[] speed, double[] reaction, int bestOf = 1, bool every = false, Rubber[] rubbers = null, Style[] styles = null)
        {
            this.styles = styles ?? new[] { Style.Shakehand, Style.Shakehand };
            this.random = random; this.speed = speed; this.reaction = reaction; this.bestOf = bestOf; this.every = every;
            this.rubbers = rubbers ?? new[] { Rubber.Tension, Rubber.Tension };
            firstServer = random() < 0.5 ? 0 : 1;
            players = new[] { new Player { side = 0, y = HomeY(0) }, new Player { side = 1, y = HomeY(1) } };
            StartPoint();
        }

        public static int DirOf(int side) => side == 0 ? 1 : -1;
        /// <summary>The way across the table in which this player's forehand lies.</summary>
        public int ForehandOf(int side) => styles[side] == Style.LeftPenhold ? -DirOf(side) : DirOf(side);
        protected static double Clamp(double v, double lo, double hi) => Math.Min(hi, Math.Max(lo, v));
        protected static double HomeY(int side) => -DirOf(side) * Tuning.Home;

        /// <summary>Two serves each, then one each from 10-10 on.</summary>
        public virtual int Server
        {
            get
            {
                int total = scores[0] + scores[1];
                return (firstServer + (total >= (Tuning.WinScore - 1) * 2 ? total : total / 2)) % 2;
            }
        }

        protected virtual void StartPoint()
        {
            phase = Phase.Serve;
            pause = 0; tossTime = 0; rally = 0;
            lastHitter = null; canReturn = null;
            isServe = serveBounced = isShort = false;
            ball = new BallState();
            lastContact = null;
            lofted = false;
            foreach (var p in players) { p.meet = null; p.pressedAt = null; }
            HoldBall();
        }

        void HoldBall()
        {
            var p = players[Server];
            int dir = DirOf(Server);
            double t = tossTime, time = Tuning.TossTime;
            double up = (Tuning.TossStrike - Tuning.TossFrom) / time + 0.5 * Flight.Gravity * time;
            ball.x = p.x + ForehandOf(p.side) * (9 + 3 * t / time);
            ball.y = p.y + dir * 14;
            ball.z = Tuning.TossFrom + up * t - 0.5 * Flight.Gravity * t * t;
        }

        public virtual List<MatchEvent> Update(double dt, Order[] inputs)
        {
            var events = new List<MatchEvent>();
            if (phase == Phase.Over) return events;
            foreach (var p in players)
                if (inputs[p.side].shot != Shot.None) PressSwing(p, inputs[p.side], events);
            carry += Math.Min(dt, 0.1);
            while (carry >= Flight.Step) { carry -= Flight.Step; StepOnce(events); }
            return events;
        }

        void PressSwing(Player p, Order input, List<MatchEvent> events)
        {
            if (p.swingTime != null || phase == Phase.Point || phase == Phase.Toss) return;
            if (phase == Phase.Serve && p.side != Server) return;
            if (phase == Phase.Rally)
            {
                if (canReturn != p.side || p.pressedAt != null) return;
                p.pressedAt = clock;
                p.order = input;
            }
            p.shot = input.shot;
            if (phase == Phase.Serve)
            {
                phase = Phase.Toss;
                tossTime = 0;
                tossOrder = input;
                return;
            }
            p.swingTime = 0;
            p.hasHit = false;
            events.Add(new MatchEvent { type = EventType.Swing, side = p.side, shot = p.shot });
        }

        protected virtual void StepOnce(List<MatchEvent> events)
        {
            clock += Flight.Step;
            foreach (var p in players) MovePlayer(p);
            if (phase == Phase.Serve) { HoldBall(); return; }
            if (phase == Phase.Toss)
            {
                tossTime = Math.Min(Tuning.TossTime, tossTime + Flight.Step);
                HoldBall();
                if (tossTime >= Tuning.TossTime) Serve(players[Server], tossOrder, events);
                return;
            }
            if (phase == Phase.Rally)
                foreach (var p in players) TryHit(p, events);
            MoveBall(events);
            if (phase != Phase.Point) return;
            pause -= Flight.Step;
            if (pause > 0) return;
            if (winner != null)
            {
                phase = Phase.Over;
                events.Add(new MatchEvent { type = EventType.Over, side = winner.Value });
                return;
            }
            if (gameWinner != null)
            {
                gameWinner = null;
                scores = new[] { 0, 0 };
                firstServer = 1 - firstServer;
            }
            StartPoint();
        }

        protected virtual void TryHit(Player p, List<MatchEvent> events)
        {
            if (TimingOf(p) is Timed timed) Strike(p, p.order, timed, events);
        }

        void MovePlayer(Player p)
        {
            if (p.swingTime != null)
            {
                p.swingTime += Flight.Step;
                if (p.swingTime >= Tuning.SwingLength) p.swingTime = null;
            }
            double x = 0, y = 0;
            if (phase == Phase.Point)
            {
                if (winner == null && pause < 1.2)
                {
                    x = Clamp(-p.x / 4, -1, 1);
                    y = Clamp((HomeY(p.side) - p.y) / 4, -1, 1);
                }
            }
            else if (!(phase == Phase.Toss && p.side == Server)) Feet(p, out x, out y);
            double length = Math.Max(1, Flight.Hypot(x, y));
            p.moving = Flight.Hypot(x, y) > 0.1;
            bool serving = (phase == Phase.Serve || phase == Phase.Toss) && p.side == Server;
            double ax = serving ? Tuning.ServeX : Tuning.AreaX;
            double near = serving ? Tuning.ServeNear : Tuning.AreaNear, far = serving ? Tuning.ServeFar : Tuning.AreaFar;
            int back = -DirOf(p.side);
            double travel = Tuning.FeetSpeed * speed[p.side] * Flight.Step / length;
            p.x = Clamp(p.x + x * travel, -ax, ax);
            p.y = back * Clamp((p.y + y * travel) * back, near, far);
        }

        protected virtual void Feet(Player p, out double x, out double y)
        {
            double toX = 0, toY = HomeY(p.side);
            x = y = 0;
            if (phase == Phase.Rally && lastHitter != p.side)
            {
                if (p.meet == null || clock < p.meet.from) return;
                toX = p.meet.standX;
                toY = p.meet.standY;
            }
            x = Clamp((toX - p.x) / 6, -1, 1);
            y = Clamp((toY - p.y) / 6, -1, 1);
        }

        /// <summary>Works out where this side will meet the ball and from which side it is struck.</summary>
        protected virtual void Prepare(int side)
        {
            var p = players[side];
            int dir = DirOf(side), fore = ForehandOf(side);
            double more = styles[side] == Style.LeftPenhold ? ForehandMore : 0;
            bool bounced = canReturn == side;
            var spot = Intercept(ball, side, bounced, isServe);
            double across = (spot.x - p.x) * fore;
            bool high = IsHigh(spot);
            var shortBall = high ? null : FlickSpot(side, bounced);
            // A slow ball on the backhand side leaves time to step around it and attack with the forehand, which opens the other side.
            bool around = Natural && shortBall == null && Slow;
            int hand = p.meet?.hand ?? (across > (shortBall != null ? Tuning.LeanAcross : (high ? -35 : around ? -StepAround : -8) - more) ? 1 : -1);
            var flick = shortBall != null && hand < 0 ? shortBall : null;
            p.meet = new Meet
            {
                x = spot.x, y = spot.y, z = spot.z, time = spot.time, hand = hand,
                flick = flick, flickAt = flick != null ? clock + flick.time : 0,
                at = clock + spot.time,
                from = p.meet != null && !p.meet.handOnly ? p.meet.from : clock + reaction[side],
                standX = spot.x - hand * fore * Tuning.Stand,
                standY = spot.y - dir * Tuning.ReachForward,
            };
        }

        static Spot Intercept(BallState b, int side, bool landed, bool isServe)
        {
            var at = b.Copy();
            double least = Flight.TableY - (b.cut || isServe ? 20 : 4);
            double Wanted() => Math.Min(Tuning.AreaFar + 10, Math.Max(least, Math.Abs(at.y) + Math.Abs(at.vy) * 0.24));
            double depth = landed ? Wanted() : double.PositiveInfinity;
            int n = 0;
            for (; n < 3 / Flight.Step && Math.Abs(at.y) < depth; n++)
            {
                bool above = at.z >= Flight.Contact;
                Flight.Fly(at);
                if (above && at.z < Flight.Contact && Flight.OverTable(at))
                {
                    if (landed) break;
                    landed = true;
                    Flight.Bounce(at);
                    depth = Wanted();
                }
                else if (at.z < 8) break;
            }
            return new Spot
            {
                x = at.x,
                y = -DirOf(side) * Math.Max(95, Math.Abs(at.y) - (Math.Abs(at.y) < depth ? 8 : 0)),
                z = at.z,
                time = n * Flight.Step,
            };
        }

        protected virtual Spot FlickSpot(int side, bool bounced) => rally == 0 || ball.cut ? ShortSpot(ball, side, bounced) : null;

        static Spot ShortSpot(BallState b, int side, bool bounced)
        {
            var at = b.Copy();
            double up = bounced ? at.vz : 0;
            Spot spot = null;
            for (int n = 0; n < 3 / Flight.Step; n++)
            {
                if (up != 0 && spot == null && at.vz <= up * (1 - Tuning.LeanRise) && Math.Abs(at.y) >= Tuning.LeanNear)
                    spot = new Spot { x = at.x, y = at.y, z = at.z, time = n * Flight.Step };
                if (up != 0 && at.vz <= 0)
                    return spot != null && Flight.OverTable(at) && Math.Abs(at.y) <= Tuning.LeanFar ? spot : null;
                bool above = at.z >= Flight.Contact;
                Flight.Fly(at);
                if (above && at.z < Flight.Contact)
                {
                    if (!Flight.OverTable(at) || at.y * DirOf(side) > 0) return null;
                    Flight.Bounce(at);
                    up = at.vz;
                }
            }
            return null;
        }

        public virtual bool IsHigh(Spot meet) => meet.z - Flight.TableZ > Tuning.SmashHeight + 2;

        public bool CanFlick(int side) => canReturn == side && players[side].meet?.flick != null
            && clock <= players[side].meet.flickAt + Tuning.Late * Tuning.FlickShare * EaseOf(players[side], Shot.Flick);

        /// <summary>How much more time than usual this player has to hit the ball well. Practice changes it.</summary>
        protected virtual double EaseOf(Player p, Shot shot) => 1;

        /// <summary>Once the swing meets the ball, how well was it timed? null = no contact now.</summary>
        Timed? TimingOf(Player p)
        {
            if (canReturn != p.side || p.pressedAt == null || p.hasHit) return null;
            bool flick = p.shot == Shot.Flick;
            double ease = EaseOf(p, p.shot) * (flick ? Tuning.FlickShare : 1);
            double at = flick ? p.meet.flickAt : p.meet.at;
            if (clock < Math.Max(p.pressedAt.Value + Tuning.Lead, at - Tuning.Hold)) return null;
            double error = p.pressedAt.Value - at;
            double gap = Math.Abs(ball.x - p.x);
            if (error > Tuning.Late * ease || gap > Tuning.Reach) return null;
            double size = Math.Abs(error) / ease;
            string grade = size <= Tuning.Perfect ? "perfect" : size <= Tuning.Good ? "good" : "off";
            bool stretched = gap > Tuning.Stretch;
            if (stretched) grade = grade == "perfect" ? "good" : "off";
            string label = grade != "off" ? grade : stretched && size <= Tuning.Good ? "stretch" : error < 0 ? "early" : "late";
            return new Timed { grade = grade, error = error, label = label };
        }

        /// <summary>What the incoming spin does to a stroke. All 0 when the stroke suits the spin.</summary>
        public static Contact ContactOf(Shot shot, double power, double top, double side, Rubber rubber = Rubber.Tension, double forgive = 0)
        {
            double back = Math.Max(0, -top), over = Math.Max(0, top), up;
            double Brush() => back > 0 ? power - back : Math.Max(0, over - power);
            switch (shot)
            {
                case Shot.Drive: up = Brush(); break;
                case Shot.Side: up = Brush() * 0.6; break;
                case Shot.Flick: up = Brush() * 0.35; break;
                case Shot.Cut: up = back > 0 ? Math.Min(0, power - back) * 0.5 : Math.Max(0, over * 1.6 - power * 0.4); break;
                case Shot.Lob: up = over * 0.5 - back * 0.4; break;
                default: up = -back * 0.7; break;
            }
            bool passive = shot == Shot.Cut || shot == Shot.Lob;
            if (passive) up += Math.Abs(side) * 0.4;
            double grab = RubberKind.Of(rubber).grab, free = 0.15 + forgive;
            up *= grab;
            return new Contact
            {
                pop = Math.Max(0, up - free),
                dip = Math.Max(0, -up - free),
                shift = -side * grab * 120 * (passive ? 1 : shot == Shot.Flick ? 0.35 : 1 - power * 0.4),
                shot = shot, top = top, side = side,
            };
        }

        static (double least, double added) SpinOf(Shot shot, bool serve)
        {
            if (serve) return shot == Shot.Drive ? (0.35, 0.6) : shot == Shot.Cut ? (0, -1) : (0, 0);
            switch (shot)
            {
                case Shot.Drive: return (0.25, 0.45);
                case Shot.Lob: return (0.05, 0);
                case Shot.Smash: return (0.2, 0);
                case Shot.Cut: return (0, -1);
                case Shot.Side: return (0.1, 0.1);
                default: return (0.25, 0.4);
            }
        }

        static (double time, double depth) FlightOf(Shot shot)
        {
            switch (shot)
            {
                case Shot.Lob: return (1.02, 0.76);
                case Shot.Drive: return (0.62, 0.72);
                case Shot.Smash: return (0.32, 0.8);
                case Shot.Cut: return (0.8, 0.64);
                case Shot.Side: return (0.76, 0.7);
                default: return (0.44, 0.76);
            }
        }

        void SetSpin(Shot shot, bool serve, double power, RubberKind rubber)
        {
            var (least, added) = SpinOf(shot, serve);
            ball.top = Clamp((least + added * power) * rubber.SpinAt(power) - ball.top * rubber.keep, -Tuning.MaxBack, Tuning.MaxTop);
            ball.cut = shot == Shot.Cut && ball.top < 0;
            ball.odd = rubber.keep > 0; // the spin does not match the stroke, so it is hard to read
            ball.side = 0;
        }

        void Serve(Player p, Order input, List<MatchEvent> events)
        {
            var b = ball;
            int dir = DirOf(p.side);
            bool isLong = input.y * dir > 0;
            double depth = isLong ? (p.shot == Shot.Cut ? 0.86 : 0.84)
                : p.shot == Shot.Drive ? 0.31 : p.shot == Shot.Cut ? 0.42 : 0.36;
            depth += (random() - 0.5) * 0.06;
            double power = input.power > 0 ? input.power : Tuning.ServePower;
            var rubber = RubberKind.Of(rubbers[p.side]);
            SetSpin(p.shot, true, power, rubber);
            if (p.shot == Shot.Lob) b.side = (input.x != 0 ? Math.Sign(input.x) : ForehandOf(p.side)) * Math.Min(Tuning.MaxSide, power * rubber.SpinAt(power));
            else if (input.curve != 0 && (p.shot == Shot.Drive || p.shot == Shot.Cut)) b.side = input.curve * 0.6 * power * rubber.SpinAt(power);
            Flight.SetSpinVector(b, dir);
            double x = input.x * Tuning.Steer * (b.side != 0 ? 0 : 1) + (random() - 0.5) * 12;
            b.pace = 0;
            for (int n = 0; n < 8 && !Flight.AimServe(b, x, dir * depth * Flight.TableY); n++)
            {
                b.side *= 0.85;
                Flight.SetSpinVector(b, dir);
            }
            p.swingTime = 0;
            p.hasHit = true;
            phase = Phase.Rally;
            isServe = true;
            lastHitter = p.side;
            events.Add(new MatchEvent { type = EventType.Hit, serve = true, side = p.side, shot = p.shot, power = power, isLong = isLong, hand = 1, curve = Math.Sign(b.side), cut = b.cut, x = b.x, y = b.y, z = b.z });
        }

        protected virtual bool Natural => Tuning.Flow;
        /// <summary>A cut, a push or a ball that went up is on its way, not a drive.</summary>
        bool Slow => rally > 0 && (ball.cut || lofted || ball.top < 0.15);
        const double StepAround = 58, ForehandMore = 14, Opening = 0.8;

        /// <summary>Sidespin without much else: a soft push that goes where the spin takes it stays low.</summary>
        public static bool HasGrain(BallState b) => Math.Abs(b.side) > 0.25 && Math.Abs(b.top) < 0.35;

        protected virtual void Strike(Player p, Order input, Timed timed, List<MatchEvent> events)
        {
            var b = ball;
            int dir = DirOf(p.side), fore = ForehandOf(p.side);
            var q = Quality.Of(timed.grade);
            bool flick = p.shot == Shot.Flick, smash = p.shot == Shot.Smash;
            bool passive = p.shot == Shot.Cut || p.shot == Shot.Lob;
            int hand = flick || (b.x - p.x) * fore < 0 ? -1 : 1;
            var (shotTime, shotDepth) = p.shot == Shot.Cut && input.stop ? (0.72, 0.38) : FlightOf(p.shot);
            var rubber = RubberKind.Of(rubbers[p.side]);
            bool tooLow = smash && b.z - Flight.TableZ < Tuning.SmashHeight;
            double power = input.power > 0 ? input.power : Tuning.PowerBase + Tuning.PowerRange * Clamp(input.y * dir, -1, 1);
            var was = ContactOf(p.shot, power, b.top, b.side, rubbers[p.side], q.forgive);
            bool lifted = b.cut && p.shot == Shot.Drive;
            bool pushed = Natural && p.shot == Shot.Cut && !input.stop && HasGrain(b) && (input.x == 0 || Math.Sign(input.x) == -Math.Sign(b.side));
            bool floated = Natural && timed.grade == "off" && Math.Abs(timed.error) <= Tuning.FloatLate && (p.shot == Shot.Drive || p.shot == Shot.Side) && b.top > 0.2;
            // Well timed, a cut takes the spin and the speed out of a drive: with little power short behind the net, with much from farther back.
            bool killed = Natural && p.shot == Shot.Cut && timed.grade != "off" && b.top > 0.25;
            bool stopped = killed && power < Tuning.PowerBase, chopped = killed && !stopped;
            if (killed) { was.pop *= timed.grade == "perfect" ? 0 : 0.2; (shotTime, shotDepth) = stopped ? (0.7, 0.42) : (0.92, 0.72); }
            if (pushed) { was.pop = was.dip = 0; was.shift *= 0.3; (shotTime, shotDepth) = (0.62, 0.76); }
            if (floated) { was.pop = was.dip = 0; was.shift *= 0.5; }
            lastContact = was;
            bool opening = Natural && p.shot == Shot.Drive && hand > 0 && power >= Tuning.PowerBase && timed.grade != "off" && Slow; // the first hard ball often decides the point
            double lift = b.cut && (p.shot == Shot.Drive || p.shot == Shot.Side) ? Tuning.LiftTime : 1;
            double bent = input.curve != 0 && p.shot != Shot.Side && !flick ? 1.12 : 1;
            double time = shotTime * bent * lift * Math.Max(0.85, 1 - rally * 0.01)
                * (opening ? Opening : 1) * (p.shot == Shot.Drive ? 1.12 - 0.2 * power : 1) * (1 + was.pop * (passive ? 0.5 : 0)) / rubber.SpeedAt(power) * q.time;
            SetSpin(p.shot, false, power, rubber);
            b.top *= q.spin;
            if (flick) b.side = -fore * 0.6 * power * rubber.SpinAt(power) * q.spin;
            else if (input.curve != 0) b.side = input.curve * (p.shot == Shot.Side ? 0.5 : 0.3) * power * rubber.SpinAt(power) * q.spin;
            if (killed) b.top = stopped ? -0.3 : Math.Min(b.top, -0.65);
            if (pushed) { b.top = 0.1; b.side = 0; b.cut = false; }
            if (floated) { b.top = 0.1; b.side = 0; time = 1.0; }
            Flight.SetSpinVector(b, dir);
            double depth = shotDepth + (random() - 0.5) * q.scatter - q.shorter + was.pop * (passive ? 0.45 : 0.9);
            double targetX = input.x * q.steer + (1 - Math.Abs(input.x)) * b.x * 0.25
                + (random() - 0.5) * 12 + was.shift + Math.Sign(timed.error) * q.pull * hand * fore;
            if (pushed) targetX = Clamp(targetX, -60, 60);
            if (floated) { targetX = Clamp(targetX, -58, 58); depth = 0.66 + (random() - 0.5) * 0.34; }
            double targetY = dir * depth * Flight.TableY;
            Flight.Aim(b, targetX, targetY, time);
            double flight = time;
            while ((flick || (smash && !tooLow)) && flight < (flick ? 0.8 : 0.6) && Flight.HeightAtNet(b) < Flight.NetTop + 4)
            {
                flight *= 1.06;
                Flight.Aim(b, targetX, targetY, flight);
            }
            lofted = floated || p.shot == Shot.Lob || was.pop > 0.1;
            b.pace = Math.Abs(targetY - b.y) / flight;
            if (was.dip > 0) b.vz -= Math.Min(38, was.dip * 170) * b.vy / -b.y;
            if (tooLow) Flight.AimAtNet(b, Flight.TableZ + 5);
            p.hasHit = true;
            lastHitter = p.side;
            canReturn = null;
            rally++;
            p.meet = null;
            p.pressedAt = null;
            players[1 - p.side].pressedAt = null;
            Prepare(1 - p.side);
            events.Add(new MatchEvent { type = EventType.Hit, side = p.side, shot = p.shot, power = power, hand = hand, curve = Math.Sign(b.side), timing = timed.label, lifted = lifted, pushed = pushed, floated = floated, stopped = stopped, chopped = chopped, cut = b.cut, x = b.x, y = b.y, z = b.z });
        }

        void MoveBall(List<MatchEvent> events)
        {
            const double r = 2.5;
            var b = ball;
            double y0 = b.y, z0 = b.z;
            Flight.Fly(b);
            if (y0 * b.y <= 0 && y0 != b.y && Math.Abs(b.x) < Flight.NetX && b.z - r < Flight.NetTop && b.z > Flight.TableZ)
            {
                int from = y0 != 0 ? Math.Sign(y0) : -Math.Sign(b.vy);
                if (b.z > Flight.NetTop)
                {
                    b.vy = -from * Math.Min(70, Math.Abs(b.vy) * 0.6); // clipped the tape and drops over
                    b.vz = 35;
                    b.y = -from;
                }
                else
                {
                    b.vy = from * Math.Abs(b.vy) * 0.12;
                    b.vx *= 0.3;
                    b.y = from * (r + 1);
                }
                b.wx *= 0.3; b.wy *= 0.3; b.wz *= 0.3;
                events.Add(new MatchEvent { type = EventType.Net, x = b.x, y = b.y, z = b.z });
            }
            if (z0 >= Flight.Contact && b.z < Flight.Contact && Flight.OverTable(b))
            {
                Flight.Bounce(b);
                events.Add(new MatchEvent { type = EventType.Bounce, x = b.x, y = b.y, z = Flight.TableZ });
                if (phase == Phase.Rally) JudgeBounce(b.y < 0 ? 0 : 1, events);
            }
            else if (b.z < r && b.vz < 0)
            {
                b.z = r;
                b.vz = -b.vz * 0.6;
                b.vx *= 0.7; b.vy *= 0.7;
                if (phase == Phase.Rally) JudgeMiss(events);
            }
            if (phase == Phase.Rally && (Math.Abs(b.y) > 270 || Math.Abs(b.x) > 260)) JudgeMiss(events);
            if (Math.Abs(b.y) > 300) b.vy = 0;
        }

        protected virtual void JudgeBounce(int side, List<MatchEvent> events)
        {
            int hitter = lastHitter.Value, other = 1 - hitter;
            if (isServe && !serveBounced)
            {
                if (side == hitter) { serveBounced = true; Prepare(other); }
                else Score(other, "serve", events);
            }
            else if (side == hitter) Score(other, isServe ? "serve" : "net", events);
            else if (canReturn == other) Score(hitter, "double", events);
            else
            {
                canReturn = other;
                isShort = FlickSpot(other, true) != null;
                Prepare(other); // a net cord may have changed the path
                isServe = false;
            }
        }

        void JudgeMiss(List<MatchEvent> events)
        {
            if (canReturn != null) Score(lastHitter.Value, "missed", events);
            else Score(1 - lastHitter.Value, isServe ? "serve" : "out", events);
        }

        protected virtual void Score(int side, string reason, List<MatchEvent> events)
        {
            scores[side]++;
            canReturn = null;
            phase = Phase.Point;
            pause = 1.5;
            events.Add(new MatchEvent { type = EventType.Point, side = side, reason = reason, rally = rally });
            JudgeGame(side, events);
        }

        protected virtual void JudgeGame(int side, List<MatchEvent> events)
        {
            if (scores[side] < Tuning.WinScore || scores[side] - scores[1 - side] < 2) return;
            gameWinner = side;
            games[side]++;
            history.Add((int[])scores.Clone());
            if (every ? history.Count == bestOf : games[side] > bestOf / 2.0) winner = games[0] > games[1] ? 0 : 1;
            else pause = 3;
            events.Add(new MatchEvent { type = EventType.Game, side = side });
        }
    }
}
