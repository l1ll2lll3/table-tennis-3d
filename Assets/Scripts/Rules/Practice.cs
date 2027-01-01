using System;
using System.Collections.Generic;

namespace TableTennis
{
    public enum Skill { Fore, Back, Cut, Smash, Flick, Serve, Feet, Stamina }

    /// <summary>The stroke to keep going. x: where on my side the ball comes, hand: 1 = forehand, -1 = backhand.</summary>
    public sealed class Stroke
    {
        public string key, name;
        public Skill skill;
        public Shot shot;
        public int hand;
        public double x, time, depth, top;
        public static readonly Stroke[] All =
        {
            new Stroke { key = "fore", name = "포핸드", skill = Skill.Fore, shot = Shot.Drive, hand = 1, x = 36, time = .62, depth = .74, top = .15 },
            new Stroke { key = "back", name = "백핸드", skill = Skill.Back, shot = Shot.Drive, hand = -1, x = -36, time = .62, depth = .74, top = .15 },
            new Stroke { key = "cut", name = "커트", skill = Skill.Cut, shot = Shot.Cut, hand = -1, x = -30, time = .8, depth = .64, top = -.4 },
        };
    }

    /// <summary>quick: how fast they return the ball. spread: how far beside the usual spot. drops: how often they miss a weak ball.
    /// gain: how much is learned from them. right: how often the return of each serve comes to my right.</summary>
    public sealed class Partner
    {
        public string name, about;
        public double quick, spread, drops, gain;
        public double[] right;
        public static readonly Partner[] All =
        {
            new Partner { name = "김받침", about = "늘 같은 자리로 편하게 보내 줍니다.\n오래 이어지지만 조금 덜 늡니다.", quick = .92, spread = 5, drops = .25, gain = .85, right = new[] { .85, .15, .85, .15 } },
            new Partner { name = "이보통", about = "실력이 비슷한 동료입니다.\n가끔 공이 옆으로 빠집니다.", quick = 1, spread = 13, drops = .4, gain = 1, right = new[] { .3, .7, .25, .7 } },
            new Partner { name = "박까칠", about = "빠르고 자리도 들쭉날쭉합니다.\n잇기 어렵지만 많이 늡니다.", quick = 1.14, spread = 22, drops = .55, gain = 1.25, right = new[] { .6, .35, .35, .65 } },
        };
    }

    /// <summary>Keys for a practice, either pressed since the last frame or held.</summary>
    public struct Taps { public bool left, right, up, down, hit; }

    /// <summary>
    /// A practice with a team mate: the same stroke to and fro for as long as it lasts, then serve and attack over and
    /// over. Hold the key to sink into the knees and gather strength, let go to swing. Port of src/practice.js.
    /// </summary>
    public sealed class Practice : Match
    {
        protected override bool Natural => false; // here every ball is judged by itself
        public const double RallyTime = 45, ReadyTime = .4;
        public const int Sets = 8;
        const double Wide = 56; // how far to the side the returns of a serve come
        public enum Stage { Rally, Serve, Done }
        public sealed class Result { public bool good, planned; public Shot shot; public int hand; public string reason; }
        public static readonly string[] ServeArrows = { "↑", "↓", "←", "→" }, ServeNames = { "탑스핀", "커트", "횡회전 ←", "횡회전 →" };

        sealed class Way { public double share, depth, time, top; public Shot shot; public bool isShort; }
        static readonly Way[][] Returns =
        {
            new[] { new Way { share = 1, shot = Shot.Drive, depth = .8, time = .54, top = .35 } },
            new[] { new Way { share = .35, shot = Shot.Cut, depth = .38, time = .72, top = -.3, isShort = true }, new Way { share = 1, shot = Shot.Cut, depth = .8, time = .62, top = -.45 } },
            new[] { new Way { share = .35, shot = Shot.Lob, depth = .62, time = .95, top = 0 }, new Way { share = 1, shot = Shot.Drive, depth = .8, time = .56, top = .1 } },
        };

        public readonly Stroke stroke;
        public readonly Partner partner;
        readonly double[] ease;
        public readonly int[] seen; // for each serve, how often it came back to the left and to the right so far
        public Stage stage;
        public double left = RallyTime;
        public int streak, best, hits, broke;
        public readonly List<Result> results = new List<Result>();
        List<MatchEvent> pending = new List<MatchEvent>();
        public bool ready; // the key is held
        double wait;
        MatchEvent last; // my last stroke
        public int serveKey = -1, expect, comes; // expect, comes: -1 left, 1 right, 0 not yet
        int guess;
        double gathered;

        public Practice(Stroke stroke, Partner partner, double[] ease, double speed, int[] seen, Func<double> random)
            : base(random, new[] { speed, 1.3 }, new[] { .03, .1 })
        {
            this.stroke = stroke; this.partner = partner; this.ease = ease; this.seen = seen;
            StartPoint();
        }

        public override int Server => stage == Stage.Serve ? 0 : 1;

        /// <summary>The longer it lasts, the faster it gets.</summary>
        public double Tempo => stage == Stage.Rally ? 1 + Math.Min(.6, streak * .02) : 1.1;

        protected override void StartPoint()
        {
            base.StartPoint();
            wait = .9;
            last = null;
            serveKey = -1;
            expect = guess = comes = 0;
            gathered = 0;
        }

        // ---- what the keys do ----

        public Order Read(Taps pressed, Taps held)
        {
            var idle = new Order();
            bool down = held.hit || pressed.hit;
            // In a rally the arrow of the stroke does it too, as in a match.
            if (stage == Stage.Rally) down |= stroke.shot == Shot.Cut ? held.down || pressed.down : held.up || pressed.up;
            bool swing = LetGo(down);
            if (stage == Stage.Rally) return swing ? new Order { x = -stroke.hand * .7, shot = stroke.shot, power = Fit(stroke.shot) } : idle;
            if (phase == Phase.Serve)
            {
                int key = pressed.up ? 0 : pressed.down ? 1 : pressed.left ? 2 : pressed.right ? 3 : -1;
                if (key < 0) return idle;
                serveKey = key;
                return new Order { x = key == 2 ? -1 : key == 3 ? 1 : 0, y = -1, shot = key == 0 ? Shot.Drive : key == 1 ? Shot.Cut : Shot.Lob, power = .6 };
            }
            if (pressed.left || pressed.right)
            {
                int way = pressed.left ? -1 : 1;
                if (way != expect) gathered = 0; // up again, and over to the other side
                expect = way;
            }
            if (!swing) return idle;
            var shot = CanFlick(0) ? Shot.Flick : IsHigh(players[0].meet) ? Shot.Smash : Shot.Drive;
            return new Order { x = -comes * .6, shot = shot, power = Fit(shot) };
        }

        /// <summary>True when the key was just let go and there is a ball to hit.</summary>
        bool LetGo(bool down)
        {
            if (down)
            {
                if (!ready && players[0].pressedAt == null) { ready = true; gathered = 0; }
                return false;
            }
            if (!ready) return false;
            ready = false;
            if (canReturn == 0) return true;
            // Not here yet: the strength is gone, but there may be time to get ready again.
            if (phase == Phase.Rally && lastHitter == 1) pending.Add(new MatchEvent { type = EventType.Early });
            return false;
        }

        /// <summary>How much strength the next stroke has, 0 to 1.</summary>
        public double Strength => ready || players[0].pressedAt != null ? gathered : 0;

        bool InPlace
        {
            get
            {
                Feet(players[0], out double x, out double y);
                return Flight.Hypot(x, y) < 1;
            }
        }

        /// <summary>A smash into strong backspin ends in the net: such a ball is driven, however high it is.</summary>
        public override bool IsHigh(Spot meet) => stage != Stage.Rally && base.IsHigh(meet) && ball.top > -.2;

        /// <summary>Training makes the timing more forgiving, and so does being ready in time.</summary>
        protected override double EaseOf(Player p, Shot shot)
        {
            if (p.side == 1) return 1;
            var skill = stage == Stage.Rally ? stroke.skill : shot == Shot.Drive ? (p.meet?.hand > 0 ? Skill.Fore : Skill.Back) : shot == Shot.Flick ? Skill.Flick : Skill.Smash;
            return ease[(int)skill] * Chance.Between(.55, 1.12, Strength);
        }

        /// <summary>While hitting to and fro both stay with their one stroke.</summary>
        protected override Spot FlickSpot(int side, bool bounced) => stage == Stage.Rally ? null : base.FlickSpot(side, bounced);

        /// <summary>With all strength gathered the stroke suits the spin of the ball. With less, a cut ball is not lifted enough.</summary>
        double Fit(Shot shot)
        {
            double top = ball.top;
            double full = shot == Shot.Smash ? .95 : top < 0 ? Clamp(-top + .05, .3, .95) : .78;
            return full * Chance.Between(.6, 1, gathered);
        }

        // ---- the course of a practice ----

        public override List<MatchEvent> Update(double dt, Order[] inputs)
        {
            var events = pending;
            pending = new List<MatchEvent>();
            events.AddRange(base.Update(dt, inputs));
            foreach (var e in events) if (e.type == EventType.Hit && e.side == 0) last = e;
            return events;
        }

        protected override void StepOnce(List<MatchEvent> events)
        {
            if (ready && phase != Phase.Point && InPlace) gathered = Math.Min(1, gathered + Flight.Step / ReadyTime);
            if (stage == Stage.Rally)
            {
                if (phase != Phase.Point) left -= Flight.Step / Tempo; // on the clock on the wall
                if (phase == Phase.Serve)
                {
                    wait -= Flight.Step;
                    if (left <= 0) NextStage(events);
                    else if (wait <= 0) Send(stroke.shot, stroke.x, stroke.depth, stroke.time, stroke.top);
                }
            }
            else if (phase == Phase.Point && pause <= Flight.Step && results.Count >= Sets)
            {
                stage = Stage.Done;
                phase = Phase.Over;
                return;
            }
            base.StepOnce(events);
        }

        void NextStage(List<MatchEvent> events)
        {
            events.Add(new MatchEvent { type = EventType.Stage });
            best = Math.Max(best, streak);
            streak = 0;
            stage = Stage.Serve;
            scores = new[] { 0, 0 };
            StartPoint();
        }

        /// <summary>The partner plays the ball to a spot on my side, from the hand or on the bounce.</summary>
        void Send(Shot shot, double x, double depth, double time, double top)
        {
            var b = ball;
            var p = players[1];
            if (phase == Phase.Serve) { b.x = p.x - 12; b.y = 146; b.z = 40; }
            b.top = top; b.side = 0; b.cut = shot == Shot.Cut; b.odd = false; b.pace = 0;
            Flight.SetSpinVector(b, -1);
            double y = -depth * Flight.TableY, flight = time / partner.quick;
            for (int n = 0; n < 12; n++, flight *= 1.06)
            {
                Flight.Aim(b, x + (random() + random() - 1) * partner.spread * (n > 0 ? 0 : 1), y, flight);
                if (Flight.HeightAtNet(b) > Flight.NetTop + 4) break;
            }
            p.shot = shot;
            p.meet = null;
            phase = Phase.Rally;
            isServe = false;
            lastHitter = 1;
            canReturn = null;
            rally++;
            Prepare(0);
            pending.Add(new MatchEvent { type = EventType.Hit, side = 1, shot = shot, power = .6, hand = 1, cut = b.cut, x = b.x, y = b.y, z = b.z });
        }

        protected override void TryHit(Player p, List<MatchEvent> events)
        {
            if (p.side == 0) { base.TryHit(p, events); return; }
            if (canReturn != 1 || clock < p.meet.at || p.meet.gone) return;
            bool clean = last.serve || last.timing == "perfect" || last.timing == "good";
            if (Math.Abs(ball.x - p.x) > 60 || (!clean && random() < partner.drops)) p.meet.gone = true; // lets it go by
            else if (last.serve) ReturnServe();
            else if (left <= 0) NextStage(events); // time is up: the partner catches the ball
            else Send(stroke.shot, stroke.x, stroke.depth, stroke.time, stroke.top);
        }

        void ReturnServe()
        {
            comes = random() < partner.right[serveKey] ? 1 : -1;
            guess = expect;
            seen[serveKey * 2 + (comes > 0 ? 1 : 0)]++;
            double chance = random();
            var way = Array.Find(Returns[Math.Min(2, serveKey)], w => chance < w.share && !(w.isShort && comes > 0));
            Send(way.shot, comes * (way.isShort ? 30 : Wide), way.depth, way.time, way.top);
        }

        protected override void Prepare(int side)
        {
            var p = players[side];
            // The hand is given: by the stroke practised, or by the side the ball comes to.
            if (side == 0 && p.meet == null) p.meet = new Meet { hand = stage == Stage.Rally ? stroke.hand : comes, handOnly = true };
            base.Prepare(side);
        }

        protected override void Feet(Player p, out double x, out double y)
        {
            bool coming = phase == Phase.Rally && lastHitter != p.side && p.meet != null;
            double to;
            if (stage == Stage.Rally)
            {
                // Both stay where the ball comes, and only follow what strays.
                if (coming) { base.Feet(p, out x, out y); return; }
                to = p.side == 1 ? -stroke.x + stroke.hand * Tuning.Stand : stroke.x - stroke.hand * Tuning.Stand;
            }
            else
            {
                // After the serve the feet go where the person sends them, not where the ball is.
                if (p.side == 1 || (coming && expect == comes)) { base.Feet(p, out x, out y); return; }
                to = expect * (Wide - Tuning.Stand);
            }
            x = Clamp((to - p.x) / 6, -1, 1);
            y = Clamp((HomeY(p.side) - p.y) / 6, -1, 1);
        }

        protected override void JudgeBounce(int side, List<MatchEvent> events)
        {
            bool mine = lastHitter == 0 && side == 1 && !(last != null && last.serve);
            if (mine && stage == Stage.Serve)
            {
                bool good = last.timing == "perfect" || last.timing == "good";
                Count(good ? 0 : 1, good ? "good" : "weak", events, last.shot);
                return;
            }
            if (mine)
            {
                hits++;
                streak++;
                best = Math.Max(best, streak);
            }
            base.JudgeBounce(side, events);
        }

        protected override void Score(int side, string reason, List<MatchEvent> events) => Count(side, reason, events, Shot.None);

        void Count(int side, string reason, List<MatchEvent> events, Shot shot)
        {
            bool passed = side == 1 && ready && (reason == "missed" || reason == "double");
            string why = side == 0 && reason != "good" ? "partner" : passed ? "held" : reason;
            base.Score(side, why, events);
            if (stage == Stage.Rally)
            {
                pause = 1.3;
                broke = streak;
                streak = 0;
                return;
            }
            pause = 1.1;
            results.Add(new Result { good = side == 0, shot = shot, hand = last?.hand ?? 0, reason = why, planned = guess != 0 && guess == comes });
        }

        // Practice has no games to win.
        protected override void JudgeGame(int side, List<MatchEvent> events) { }
    }
}
