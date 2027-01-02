using System.Collections.Generic;
using UnityEngine;

namespace TableTennis
{
    /// <summary>
    /// A player. The movements come from Blender (Blender/strokes.py); here they are timed to the ball, laid over the spot
    /// where it is met, and carried there on the feet. The sums that bend the skeleton are the ones in Blender/player.py.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        public int side;
        /// <summary>Left-handed with a penhold grip. Everything below is worked out for a right hand, and mirrored where it touches the world.</summary>
        public bool leftPenhold;
        public TextAsset strokes;
        public Transform[] bones; // in the order of Bone
        public Quaternion[] binds; // from the axes of a bone as used here to those of the model
        public Transform pelvis => bones[0];
        public Transform head => bones[4];
        public string Now => $"{move?.name} {doing} {time:F2}";
        /// <summary>The middle of the racket's blade.</summary>
        public Vector3 Blade { get; private set; }
        [System.NonSerialized] public float sink; // 0 to 1: how far into the knees while gathering strength

        public enum Bone { Hips, Spine, Chest, Neck, Head, CollarR, UpperR, ForeR, WristR, HandR, ThighR, ShinR, FootR, ToeR, CollarL, UpperL, ForeL, WristL, HandL, ThighL, ShinL, FootL, ToeL }
        const int Arm = (int)Bone.CollarR, LeftSide = Bone.CollarL - Bone.CollarR;
        const float Upper = .29f, Fore = .26f, Ankle = .08f, Grip = .155f, Collar = .15700f, Thigh = .41030f, Shin = .42020f;
        const float PenAngle = 55 * Mathf.Deg2Rad, PenAlong = .060f, PenUnder = .022f, PenSide = .036f, PenTip = .085f; // how the blade hangs from a penhold hand, as in racket() of player.py
        const float ToeAhead = .135f, ToeHigh = .025f;
        static readonly Vector3 up = Vector3.up;
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        enum Doing { Nothing, Serving, Coming, Struck }

        Dictionary<string, Move> moves;
        Move move;
        Doing doing;
        readonly float[] now = new float[Move.Size], left = new float[Move.Size]; // left: what remains of the pose before the last change
        float fade = 12, time = -.75f, sinceHit = 9, cheer, split = 9;
        bool pressed;
        Vector3 root, rootSpeed, lastBall, hitRoot, handAt;
        int? lastHitter;
        Foot right, leftFoot;

        struct Foot { public Vector3 at, from, to; public float t; }

        Quaternion Facing => Quaternion.Euler(0, side == 0 ? 0 : 180, 0);
        Vector3 Mirror(Vector3 v) => leftPenhold ? V(-v.x, v.y, v.z) : v;
        Vector3 Out(Vector3 own) => Facing * Mirror(own); // from the player's own axes to the world's
        Vector3 Local(Vector3 world) => Mirror(Quaternion.Inverse(Facing) * (world - root));
        Move Named(string n) => moves[n];

        public void Place(Player p)
        {
            moves ??= Move.Read(strokes.text);
            root = Home(p);
            rootSpeed = Vector3.zero;
            move = Named("Ready"); doing = Doing.Nothing;
            move.At(0, now);
            System.Array.Clear(left, 0, left.Length);
            sinceHit = split = 9; cheer = 0; time = -.75f; lastHitter = null;
            handAt = V(now[Move.Free], now[Move.Free + 1], now[Move.Free + 2]);
            right.at = right.to = root + Out(V(now[Move.Right], 0, now[Move.Right + 1]));
            leftFoot.at = leftFoot.to = root + Out(V(now[Move.Left], 0, now[Move.Left + 1]));
            right.t = leftFoot.t = 1;
            hipWas = V(now[0], now[1], now[2]);
        }

        Vector3 Home(Player p) => Court.Floor(p.x, p.y) + Facing * V(0, 0, -.14f);

        Move For(Shot shot, int hand, bool lifted, bool chopped)
        {
            switch (shot)
            {
                case Shot.Cut: return Named(hand > 0 ? chopped ? "ForehandChop" : "ForehandCut" : chopped ? "BackhandChop" : "BackhandCut");
                case Shot.Lob: return Named(hand > 0 ? "ForehandLob" : "BackhandLob");
                case Shot.Flick: return Named("Flick");
                case Shot.Smash: return Named(hand > 0 ? "ForehandSmash" : "BackhandDrive");
                case Shot.Side: return Named(hand > 0 ? "ForehandSide" : "BackhandDrive");
                default: return Named(hand < 0 ? "BackhandDrive" : lifted ? "ForehandLoop" : "ForehandDrive");
            }
        }

        /// <summary>The racket meets the ball here, now.</summary>
        public void Hit(MatchEvent e, Vector3 ball)
        {
            var m = e.serve ? Named("Serve") : For(e.shot, e.hand, e.lifted, e.chopped);
            // A cut already begun from above is finished from above.
            if (!e.serve && e.shot == Shot.Cut && doing == Doing.Coming && move.name.EndsWith("Chop") && (e.hand > 0) == move.name.StartsWith("Forehand")) m = move;
            Change(m, Doing.Struck, 0);
            pressed = false;
            lastBall = ball;
            hitRoot = root;
            sinceHit = -1; // the next Follow shows the contact itself
            // The blade is at the ball in this very moment, whatever it was doing before.
            for (int i = Move.Racket; i < Move.Elbow; i++) left[i] = 0;
        }

        public void Cheer() => cheer = 1.3f;

        /// <summary>Goes over to another movement: the difference to the pose of now is kept and dies away.</summary>
        void Change(Move m, Doing d, float at)
        {
            if (m == move && (d == doing || (d == Doing.Struck && doing != Doing.Nothing))) { doing = d; return; }
            m.At(at, sample);
            for (int i = 0; i < Move.Size; i++) left[i] = now[i] - sample[i];
            fade = d == Doing.Struck ? 24 : d == Doing.Coming ? 11 : 8;
            move = m; doing = d; time = at;
        }
        readonly float[] sample = new float[Move.Size];

        /// <summary>dt is match time. loading: the way held by the person while winding up, or None.</summary>
        public void Follow(Match match, float dt, Shot loading)
        {
            var p = match.players[side];
            int dir = Match.DirOf(side);
            sinceHit = sinceHit < 0 ? 0 : sinceHit + dt; split += dt;
            cheer = Mathf.Max(0, cheer - dt);
            if (match.lastHitter != lastHitter) { lastHitter = match.lastHitter; if (lastHitter == 1 - side) split = 0; }

            var meet = match.phase == Phase.Rally && p.meet != null && match.clock >= p.meet.from ? p.meet : null;
            bool serving = match.Server == side && (match.phase == Phase.Serve || match.phase == Phase.Toss);
            bool over = match.phase == Phase.Point || match.phase == Phase.Over;
            bool flick = meet?.flick != null && p.shot == Shot.Flick && p.pressedAt != null;
            bool mayFlick = meet?.flick != null && p.pressedAt == null && match.clock < meet.flickAt + .08;

            // ---- what to do, and how far into it
            var before = move; float expected = time + dt, pace = .17f; // seconds the body takes to get going
            Vector3? ball = null; // where it is met
            var goal = Home(p);
            if (doing == Doing.Struck && (sinceHit < .26f || (sinceHit < .7f && meet == null && !serving)))
            {
                time = sinceHit;
                ball = lastBall;
                if (sinceHit < .24f) goal = hitRoot;
            }
            else if (serving)
            {
                Change(Named("Serve"), Doing.Serving, -.75f);
                time = match.phase == Phase.Toss ? (float)(match.tossTime - Tuning.TossTime) : -.75f;
                ball = Court.At(p.x + match.ForehandOf(side) * 12, p.y + dir * 14, Tuning.TossStrike);
                goal = Floor(ball.Value) - Out(Floor(move.meets));
            }
            else if (meet != null && meet.handOnly)
            {
                // In training: wound up, until the ball is there.
                Change(For(loading == Shot.None ? Shot.Drive : loading, meet.hand, false, false), Doing.Coming, -.6f);
                time = Mathf.MoveTowards(time, -.26f, dt);
            }
            else if (meet != null)
            {
                bool under = match.ball.top < -.25, deep = match.ball.top > .25 && Mathf.Abs((float)meet.y) > 150;
                var shot = p.pressedAt != null ? p.shot : loading != Shot.None ? loading : match.lofted && match.IsHigh(meet) ? Shot.Smash : match.isShort && under ? Shot.Cut : Shot.Drive;
                var m = For(shot, flick ? -1 : meet.hand, under, deep);
                float soon = (float)((flick ? meet.flickAt : meet.at) - match.clock);
                float early = soon > .2f ? -soon : Mathf.Lerp(-.1f, -.2f, soon / .2f); // the swing waits for the decision at the last moment
                bool fresh = doing != Doing.Coming;
                pace = Mathf.Clamp(soon * .32f, .075f, .15f);
                Change(m, Doing.Coming, Mathf.Max(-.75f, early));
                if (p.pressedAt == null) { time = Mathf.Max(-.75f, early); pressed = false; }
                else
                {
                    if (!pressed || fresh) { pressed = true; time = Mathf.Max(-.75f, Mathf.Min(time, early)); }
                    float rest = (float)(System.Math.Max(p.pressedAt.Value + Tuning.Lead, (flick ? meet.flickAt : meet.at) - Tuning.Hold) - match.clock);
                    time = rest > dt ? time + (-.012f - time) * dt / rest : time < -.012f && rest > -.05f ? -.012f : time + dt; // missed: swings through
                }
                var b = match.ball; double soonHit = p.pressedAt == null ? 0 : System.Math.Max(0, System.Math.Max(p.pressedAt.Value + Tuning.Lead, (flick ? meet.flickAt : meet.at) - Tuning.Hold) - match.clock);
                if (p.pressedAt != null && soonHit < .06) ball = Court.At(b.x + b.vx * soonHit, b.y + b.vy * soonHit, b.z + b.vz * soonHit); // early or late: not where it was to be met
                else ball = flick ? Court.At(meet.flick.x, meet.flick.y, meet.flick.z) : Court.At(meet.x, meet.y, meet.z);
                goal = Floor(ball.Value) - Out(Floor(move.meets));
                if (!flick) goal += Vector3.ClampMagnitude(Court.Floor(p.x, p.y) - Court.Floor(meet.standX, meet.standY), 1.5f); // as far as the legs have come
                if (mayFlick) goal = Vector3.Lerp(goal, new Vector3(goal.x, 0, -dir * 1.6f), .8f);
            }
            else
            {
                Change(Named(cheer > 0 ? "Cheer" : over ? "Idle" : "Ready"), Doing.Nothing, 0);
                time = 0;
            }

            // The table is in the way of the legs.
            if (Mathf.Abs(goal.x) < 1.1f) goal.z = -dir * Mathf.Max(1.56f, -dir * goal.z);
            root = Vector3.SmoothDamp(root, goal, ref rootSpeed, pace, 7, Mathf.Max(dt, 1e-4f));

            // ---- the pose
            move.At(time, now);
            if (move == before && doing != Doing.Nothing && time > expected + .01f)
            {
                // The racket may have to hurry to the ball; the heavy body follows a moment later.
                move.At(expected, sample);
                for (int i = 0; i < Move.Size; i++) if (i < Move.Racket || i >= Move.Free) left[i] += sample[i] - now[i];
                fade = Mathf.Max(fade, 16);
            }
            float keep = Mathf.Exp(-fade * dt);
            for (int i = 0; i < Move.Size; i++) { left[i] *= keep; now[i] += left[i]; }
            now[Move.Hips + 1] -= .11f * sink;
            if (doing == Doing.Nothing) now[Move.Hips + 1] += Mathf.Sin(Time.time * 2.6f + side * 2) * (over ? .004f : .009f);
            if (split < .2f && doing != Doing.Struck) now[Move.Hips + 1] -= .035f * Mathf.Sin(split / .2f * Mathf.PI); // down on both feet as the other one hits

            if (ball.HasValue)
            {
                // The movement is laid over the ball: all of the difference at contact, none of it far away from it.
                float w = time < 0 ? Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.30f, -.03f, time)) : Mathf.SmoothStep(1, 0, Mathf.InverseLerp(.05f, .34f, time));
                var off = Vector3.ClampMagnitude(Local(ball.Value) - move.meets, .75f) * w;
                for (int i = 0; i < 3; i++) now[Move.Racket + i] += off[i];
                now[Move.Hips] += off.x * .3f;
                now[Move.Hips + 1] += Mathf.Clamp(off.y * .4f, -.12f, .10f);
                now[Move.Hips + 2] += off.z * .25f;
                now[Move.Chest + 1] += Mathf.Clamp(off.z * 45 - off.y * 18, -16, 24);
                now[Move.Chest + 2] += Mathf.Clamp(off.x * 30, -14, 14);
            }

            Step(ref right, V(now[Move.Right], 0, now[Move.Right + 1]), leftFoot, dt);
            Step(ref leftFoot, V(now[Move.Left], 0, now[Move.Left + 1]), right, dt);

            // The open hand carries the ball until it is thrown up.
            var free = V(now[Move.Free], now[Move.Free + 1], now[Move.Free + 2]);
            bool palm = serving && (match.phase == Phase.Serve || match.tossTime < .1);
            if (palm) free = Local(Court.At(match.ball.x, match.ball.y, match.phase == Phase.Serve ? Tuning.TossFrom : match.ball.z)) - V(.01f, .045f, .07f);
            handAt = Vector3.Lerp(handAt, free, 1 - Mathf.Exp(-(palm ? 30 : 16) * dt));
            Draw(Court.At(match.ball.x, match.ball.y, match.ball.z), palm, dt);
        }

        static Vector3 Floor(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>A foot stays planted until the body has moved off it, then steps, one at a time unless in a hurry.</summary>
        void Step(ref Foot f, Vector3 rest, Foot other, float dt)
        {
            var home = root + Out(rest) + Vector3.ClampMagnitude(new Vector3(rootSpeed.x, 0, rootSpeed.z) * .09f, .22f);
            if (f.t >= 1)
            {
                float off = (home - f.at).magnitude;
                bool planted = doing != Doing.Nothing && time > -.14f && time < .16f; // on both feet through the ball
                if (off < (planted ? .34f : .11f) || (other.t < .6f && off < .40f)) return;
                f.from = f.at;
                f.t = 0;
            }
            f.to = home;
            f.t = Mathf.Min(1, f.t + dt / .15f);
            f.at = Vector3.Lerp(f.from, f.to, Mathf.SmoothStep(0, 1, f.t));
            f.at.y = f.t >= 1 ? 0 : Mathf.Sin(f.t * Mathf.PI) * Mathf.Min(.07f, (f.to - f.from).magnitude * .25f);
        }

        // ---------------------------------------------------------------- the skeleton, in the player's own space

        static void Turned(float yaw, float lean, float tilt, out Vector3 u, out Vector3 f, out Vector3 r)
        {
            yaw *= Mathf.Deg2Rad; lean *= Mathf.Deg2Rad; tilt *= Mathf.Deg2Rad;
            var ahead = V(Mathf.Sin(yaw), 0, Mathf.Cos(yaw)); var across = V(Mathf.Cos(yaw), 0, -Mathf.Sin(yaw));
            var tall = up * Mathf.Cos(lean) + ahead * Mathf.Sin(lean);
            f = ahead * Mathf.Cos(lean) - up * Mathf.Sin(lean);
            u = (tall * Mathf.Cos(tilt) + across * Mathf.Sin(tilt)).normalized;
            r = (across * Mathf.Cos(tilt) - tall * Mathf.Sin(tilt)).normalized;
        }

        public static Quaternion Axes(Vector3 along, Vector3 hint) => Quaternion.LookRotation(Vector3.ProjectOnPlane(hint, along), along);

        void Put(Bone b, Vector3 at, Vector3 along, Vector3 hint)
        {
            int i = (int)b;
            if (leftPenhold && i >= Arm) i += i < Arm + LeftSide ? LeftSide : -LeftSide;
            bones[i].SetPositionAndRotation(root + Out(at), Facing * Axes(Mirror(along), Mirror(hint)) * binds[i]);
        }

        static Vector3 Bend(Vector3 a, ref Vector3 b, float first, float second, Vector3 hint)
        {
            var line = b - a;
            float d = Mathf.Clamp(line.magnitude, Mathf.Abs(first - second) + .01f, first + second - .004f);
            var u = line.normalized;
            float n = (d * d + first * first - second * second) / (2 * d);
            b = a + u * d;
            return a + u * n + Vector3.ProjectOnPlane(hint, u).normalized * Mathf.Sqrt(Mathf.Max(0, first * first - n * n));
        }

        Vector3 N(int i) => V(now[i], now[i + 1], now[i + 2]);

        void AnkleOf(Foot foot, int at, int s, out Vector3 toe, out Vector3 ankle, out Vector3 ahead, out float heel)
        {
            float turn = now[at + 3] * s * Mathf.Deg2Rad;
            heel = (now[at + 4] + (foot.t < 1 ? Mathf.Sin(foot.t * Mathf.PI) * 22 : 0)) * Mathf.Deg2Rad;
            ahead = V(Mathf.Sin(turn), 0, Mathf.Cos(turn));
            toe = Local(foot.at) + up * (ToeHigh + now[at + 2]);
            float rise = Mathf.Atan2(Ankle - ToeHigh, ToeAhead) + heel, l = Mathf.Sqrt((Ankle - ToeHigh) * (Ankle - ToeHigh) + ToeAhead * ToeAhead);
            ankle = toe - ahead * (l * Mathf.Cos(rise)) + up * (l * Mathf.Sin(rise));
        }

        Vector3 hipWas;

        void Draw(Vector3 ball, bool palm, float step)
        {
            AnkleOf(right, Move.Right, 1, out var toeR, out var ankleR, out var aheadR, out float heelR);
            AnkleOf(leftFoot, Move.Left, -1, out var toeL, out var ankleL, out var aheadL, out float heelL);
            var hip = N(Move.Hips);
            Turned(now[Move.Pelvis], now[Move.Pelvis + 1], now[Move.Pelvis + 2], out var pu, out var pf, out var pr);
            // Never higher, nor farther off, than both legs can reach.
            for (int pass = 0; pass < 2; pass++)
                foreach (int s in both)
                {
                    var far = hip + pr * (s * .095f) - pu * .03f - (s > 0 ? ankleR : ankleL);
                    float over = far.magnitude - (Thigh + Shin - .012f);
                    if (over > 0) hip -= far.normalized * over;
                }

            // The hips are heavy: a last reach for the ball is spread over a few moments.
            hip = hipWas = Vector3.Lerp(hipWas, hip, 1 - Mathf.Exp(-32 * step));

            var blade = N(Move.Racket);
            var tip = N(Move.Racket + 3).normalized;
            var face = Vector3.ProjectOnPlane(N(Move.Racket + 6), tip).normalized;
            Vector3 handAlong = tip, palmTo = face, toBlade = tip * Grip + face * .030f;
            if (leftPenhold)
            {
                var under = Vector3.Cross(tip, face);
                handAlong = tip * Mathf.Cos(PenAngle) - under * Mathf.Sin(PenAngle);
                palmTo = tip * Mathf.Sin(PenAngle) + under * Mathf.Cos(PenAngle);
                toBlade = handAlong * PenAlong + palmTo * PenUnder + face * PenSide + tip * PenTip;
            }
            var wristR = blade - toBlade;
            float yaw = now[Move.Chest], lean = now[Move.Chest + 1], tilt = now[Move.Chest + 2];
            Vector3 cu, cf, cr, p;
            for (int pass = 0; ; pass++)
            {
                Turned(yaw, lean, tilt, out cu, out cf, out cr);
                p = hip + pu * .10f + (pu + cu).normalized * .18f;
                // Out of the arm's reach: the body goes after the ball.
                var need = wristR - (p + cr * .185f + cu * .135f);
                float miss = need.magnitude - (Upper + Fore + .02f);
                if (miss <= 0 || pass == 3) break;
                var go = Vector3.ClampMagnitude(need.normalized * miss, .2f);
                lean += Mathf.Clamp(Vector3.Dot(go, cf) * 130 - go.y * 30, -12, 24);
                tilt += Mathf.Clamp(go.x * 110, -16, 16);
            }

            Put(Bone.Hips, hip, pu, pf);
            var su = (pu + cu).normalized;
            Put(Bone.Spine, hip + pu * .10f, su, pf + cf);
            Put(Bone.Chest, p, cu, cf);
            var neck = p + cu * .19f;
            Turned(yaw * .35f, lean * .55f, 0, out var nu, out var nf, out _);
            Put(Bone.Neck, neck, nu, nf);
            neck += nu * .075f;
            var look = Vector3.RotateTowards(Vector3.forward, (Local(ball) - neck - up * .08f).normalized, .95f, 0);
            Put(Bone.Head, neck, Vector3.ProjectOnPlane(Vector3.Slerp(up, nu, .25f), look), look);

            foreach (int s in both)
            {
                int o = s > 0 ? 0 : LeftSide;
                var wrist = s > 0 ? wristR : handAt;
                var at = p + cr * (s * .03f) + cu * .15f + cf * .02f;
                var shoulder = p + cr * (s * .185f) + cu * .135f;
                var pull = wrist - shoulder;
                shoulder += pull.normalized * (Mathf.Max(0, pull.magnitude - .36f) * .22f); // it goes along with a long reach
                shoulder = at + (shoulder - at).normalized * Collar;
                Put(Bone.CollarR + o, at, shoulder - at, cf);
                var pole = s > 0 ? N(Move.Elbow) : V(-.75f, -.75f, -.25f);
                var elbow = Bend(shoulder, ref wrist, Upper, Fore, pole);
                var d = (wrist - elbow).normalized;
                var back = -Vector3.ProjectOnPlane(pole, d).normalized;
                Vector3 along, inner;
                if (s > 0) { along = handAlong; inner = palmTo; }
                else if (palm) { along = V(.35f, 0, 1).normalized; inner = up; }
                else { along = (d * .8f + cf * .5f - up * .1f).normalized; inner = cr * .9f - up * .45f + cf * .1f; }
                var flat = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(inner, along), d);
                flat = flat.magnitude > .05f ? flat.normalized : back;
                var half = back + flat; // the forearm turns with the hand, half of it near the elbow
                half = half.magnitude > .2f ? half.normalized : Vector3.Cross(d, back) * s;
                Put(Bone.UpperR + o, shoulder, elbow - shoulder, back + half * .5f);
                Put(Bone.ForeR + o, elbow, d, half);
                Put(Bone.WristR + o, elbow + d * (Fore * .5f), d, half * .35f + flat);
                Put(Bone.HandR + o, wrist, along, inner);
                if (s > 0) Blade = root + Out(wrist + toBlade);

                var ankle = s > 0 ? ankleR : ankleL; var toe = s > 0 ? toeR : toeL; var ahead = s > 0 ? aheadR : aheadL; float heel = s > 0 ? heelR : heelL;
                var socket = hip + pr * (s * .095f) - pu * .03f;
                var knee = Bend(socket, ref ankle, Thigh, Shin, ahead + pf * .5f + Vector3.right * (s * .15f));
                var front = (knee - (socket + ankle) / 2).normalized;
                Put(Bone.ThighR + o, socket, knee - socket, front);
                Put(Bone.ShinR + o, knee, ankle - knee, front);
                Put(Bone.FootR + o, ankle, toe - ankle, up * Mathf.Cos(heel) + ahead * Mathf.Sin(heel));
                Put(Bone.ToeR + o, toe, ahead, up);
            }
        }
        static readonly int[] both = { 1, -1 };
    }
}
