using UnityEngine;

namespace TableTennis
{
    /// <summary>
    /// A player. There are no recorded movements: every frame the racket is led along the stroke and through the ball,
    /// and the body, arms, legs and steps follow from that.
    /// </summary>
    public sealed class Figure : MonoBehaviour
    {
        public int side;
        public Transform pelvis, torso, neck, head;
        public Transform upperR, foreR, handR, upperL, foreL, handL, racket;
        public Transform thighR, shinR, shoeR, thighL, shinL, shoeL;

        const float Torso = 0.50f, Upper = 0.29f, Fore = 0.26f, Thigh = 0.44f, Shin = 0.42f, Ankle = 0.08f, Grip = 0.155f;

        /// <summary>A moment of a stroke. at: racket from the contact point. tip: where the blade points. face: where the
        /// forehand rubber looks. yaw, lean: of the upper body, in degrees.</summary>
        struct Pose
        {
            public Vector3 at, tip, face;
            public float yaw, lean;
            public Pose(Vector3 at, Vector3 tip, Vector3 face, float yaw, float lean) { this.at = at; this.tip = tip; this.face = face; this.yaw = yaw; this.lean = lean; }
            public static Pose Mix(Pose a, Pose b, float t) => new Pose(Vector3.LerpUnclamped(a.at, b.at, t),
                Vector3.Slerp(a.tip.normalized, b.tip.normalized, t), Vector3.Slerp(a.face.normalized, b.face.normalized, t),
                Mathf.LerpUnclamped(a.yaw, b.yaw, t), Mathf.LerpUnclamped(a.lean, b.lean, t));
        }

        struct Stroke { public Pose back, hit, end; }
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

        // Local to the player: x = own right, z = toward the net. On the backhand the face looks back, as the other rubber hits.
        static Stroke Of(Shot shot, int hand, bool serve)
        {
            if (serve) return new Stroke
            {
                back = new Pose(V(.34f, .26f, -.30f), V(.5f, .7f, -.3f), V(-.5f, .5f, .6f), 42, 30),
                hit = new Pose(Vector3.zero, V(.75f, -.45f, .3f), V(-.2f, .35f, .9f), 12, 36),
                end = new Pose(V(-.34f, -.06f, .20f), V(.1f, -.3f, .9f), V(-.8f, .3f, .2f), -14, 34),
            };
            if (hand > 0) switch (shot)
            {
                case Shot.Smash: return new Stroke
                {
                    back = new Pose(V(.24f, .26f, -.50f), V(.6f, .6f, -.5f), V(.3f, 0, .9f), 58, 12),
                    hit = new Pose(Vector3.zero, V(.9f, .25f, .25f), V(0, -.35f, 1), 4, 24),
                    end = new Pose(V(-.62f, -.16f, .42f), V(-.5f, .1f, .8f), V(-.8f, -.5f, -.1f), -48, 40),
                };
                case Shot.Cut: return new Stroke
                {
                    back = new Pose(V(.12f, .36f, -.28f), V(.5f, .8f, -.1f), V(0, .35f, .9f), 30, 22),
                    hit = new Pose(Vector3.zero, V(.95f, .1f, .3f), V(0, .6f, .8f), 10, 34),
                    end = new Pose(V(-.16f, -.20f, .36f), V(.6f, -.2f, .7f), V(-.2f, .9f, .4f), -10, 42),
                };
                case Shot.Lob: return new Stroke
                {
                    back = new Pose(V(.12f, -.38f, -.28f), V(.8f, -.5f, -.1f), V(0, .5f, .9f), 30, 34),
                    hit = new Pose(Vector3.zero, V(.95f, -.1f, .2f), V(0, .6f, .8f), 6, 26),
                    end = new Pose(V(-.18f, .50f, .24f), V(.3f, .8f, .5f), V(-.3f, .5f, .8f), -14, 14),
                };
                case Shot.Side: return new Stroke
                {
                    back = new Pose(V(.30f, -.20f, -.40f), V(.8f, -.3f, -.5f), V(.4f, 0, .9f), 46, 30),
                    hit = new Pose(Vector3.zero, V(.85f, -.25f, .45f), V(-.45f, -.2f, .85f), 8, 30),
                    end = new Pose(V(-.58f, .20f, .22f), V(-.3f, .5f, .8f), V(-.9f, -.2f, .1f), -38, 24),
                };
                default: return new Stroke
                {
                    back = new Pose(V(.22f, -.36f, -.46f), V(.75f, -.55f, -.35f), V(.25f, -.3f, .9f), 50, 38),
                    hit = new Pose(Vector3.zero, V(.95f, -.05f, .25f), V(0, -.35f, .95f), 6, 30),
                    end = new Pose(V(-.50f, .48f, .28f), V(-.2f, .8f, .5f), V(-.7f, -.6f, .1f), -36, 18),
                };
            }
            switch (shot)
            {
                case Shot.Cut: return new Stroke
                {
                    back = new Pose(V(.14f, .32f, -.24f), V(-.5f, .85f, .1f), V(0, -.35f, -.9f), -26, 24),
                    hit = new Pose(Vector3.zero, V(-.9f, .15f, .35f), V(0, -.6f, -.8f), -8, 34),
                    end = new Pose(V(-.06f, -.20f, .34f), V(-.6f, -.2f, .7f), V(0, -.9f, -.4f), 8, 42),
                };
                case Shot.Lob: return new Stroke
                {
                    back = new Pose(V(.12f, -.32f, -.20f), V(-.8f, -.5f, .1f), V(0, -.5f, -.9f), -24, 34),
                    hit = new Pose(Vector3.zero, V(-.95f, 0, .25f), V(0, -.6f, -.8f), -6, 26),
                    end = new Pose(V(-.02f, .48f, .24f), V(-.3f, .85f, .4f), V(0, -.5f, -.9f), 10, 14),
                };
                case Shot.Flick: return new Stroke
                {
                    back = new Pose(V(.20f, .02f, -.20f), V(-.5f, -.65f, -.2f), V(.3f, .2f, -.9f), -14, 50),
                    hit = new Pose(Vector3.zero, V(-.85f, -.2f, .45f), V(0, .3f, -.95f), -4, 54),
                    end = new Pose(V(-.16f, .26f, .12f), V(.1f, .7f, .7f), V(.5f, .5f, -.6f), 8, 46),
                };
                default: return new Stroke // drive, smash, sidespin
                {
                    back = new Pose(V(.24f, shot == Shot.Smash ? .08f : -.26f, -.24f), V(-.75f, -.45f, -.25f), V(.1f, .3f, -.95f), -30, 38),
                    hit = new Pose(Vector3.zero, V(-.9f, .15f, .35f), V(0, .35f, -.95f), -8, 30),
                    end = new Pose(V(-.16f, shot == Shot.Smash ? .06f : .40f, .34f), V(.3f, .8f, .5f), V(.3f, .6f, -.7f), 20, 20),
                };
            }
        }

        static readonly Pose Ready = new Pose(V(.12f, 1.02f, .48f), V(-.15f, .45f, .9f), V(-.95f, 0, -.1f), 0, 34);

        Vector3 root, rootSpeed;
        Pose now = Ready;
        float sinceHit = 9, hip = 0.8f, hipSpeed;
        Stroke last;
        Vector3 lastBall;
        Vector3 leftHand;
        Foot right, left;
        float cheer;
        [System.NonSerialized] public float sink; // 0 to 1: how far into the knees while gathering strength

        struct Foot { public Vector3 at, from, to; public float t; }

        Quaternion Facing => Quaternion.Euler(0, side == 0 ? 0 : 180, 0);
        Vector3 Local(Vector3 world) => Quaternion.Inverse(Facing) * (world - root);

        public void Place(Player p)
        {
            root = Court.Floor(p.x, p.y);
            now = Ready;
            sinceHit = 9;
            leftHand = V(-.25f, .98f, .42f);
            right.at = right.to = root + Facing * V(.30f, 0, -.06f);
            left.at = left.to = root + Facing * V(-.28f, 0, .10f);
            right.t = left.t = 1;
            cheer = 0;
        }

        /// <summary>The racket meets the ball here, now.</summary>
        public void Hit(MatchEvent e, Vector3 ball)
        {
            last = Of(e.shot, e.hand, e.serve);
            lastBall = ball;
            sinceHit = 0;
        }

        public void Cheer() => cheer = 1.3f;

        /// <summary>dt is match time. loading: the way held by the person while winding up, or None.</summary>
        public void Follow(Match match, float dt, Shot loading)
        {
            var p = match.players[side];
            int dir = Match.DirOf(side);
            var meet = match.phase == Phase.Rally ? p.meet : null;
            bool serving = match.Server == side && (match.phase == Phase.Serve || match.phase == Phase.Toss);
            bool flick = meet?.flick != null && p.shot == Shot.Flick && p.pressedAt != null;
            bool mayFlick = meet?.flick != null && p.pressedAt == null;
            sinceHit += dt;
            cheer = Mathf.Max(0, cheer - dt);

            // The rules keep the body close to the ball; a person needs room for the arm.
            var goal = Court.Floor(p.x, p.y);
            if (serving) goal += Facing * V(-.06f, 0, -.16f);
            else if (meet != null && match.clock >= meet.from) goal += Facing * V(meet.hand > 0 ? -.24f : .02f, 0, -.16f);
            if (flick || mayFlick) goal = Vector3.Lerp(goal, new Vector3(goal.x, 0, -dir * 1.62f), .8f);
            root = Vector3.SmoothDamp(root, goal, ref rootSpeed, .09f, 20, Mathf.Max(dt, 1e-4f));

            // Where the racket belongs, relative to the player.
            Pose want;
            float follow = 14;
            if (sinceHit < .55f)
            {
                var spot = Local(lastBall);
                float t = Mathf.Clamp01(sinceHit / .17f);
                t = 1 - (1 - t) * (1 - t);
                want = Pose.Mix(last.hit, last.end, t);
                want.at += spot;
                if (sinceHit > .24f) want = Pose.Mix(want, Ready, Mathf.SmoothStep(0, 1, (sinceHit - .24f) / .31f));
                follow = sinceHit < .2f ? 400 : 26;
            }
            else if (serving)
            {
                var s = Of(Shot.Drive, 1, true);
                double x = p.x + dir * 12, y = p.y + dir * 14;
                var spot = Local(Court.At(x, y, Tuning.TossStrike));
                float t = match.phase == Phase.Toss ? (float)(match.tossTime / Tuning.TossTime) : 0;
                var wait = new Pose(spot + V(.16f, -.08f, -.02f), V(.3f, .1f, .9f), V(-.9f, .2f, 0), 16, 40);
                var back = s.back; back.at += spot;
                var hit = s.hit; hit.at += spot;
                want = t < .72f ? Pose.Mix(wait, back, Mathf.SmoothStep(0, 1, t / .6f)) : Pose.Mix(back, hit, Mathf.Pow((t - .72f) / .28f, 1.6f));
                follow = t > .72f ? 60 : 16;
            }
            else if (meet != null && match.clock >= meet.from)
            {
                var shot = p.pressedAt != null ? p.shot : loading != Shot.None ? loading : match.IsHigh(meet) ? Shot.Smash : Shot.Drive;
                var s = Of(shot, flick ? -1 : meet.hand, false);
                var spot = Local(flick ? Court.At(meet.flick.x, meet.flick.y, meet.flick.z) : Court.At(meet.x, meet.y, meet.z));
                float soon = (float)((flick ? meet.flickAt : meet.at) - match.clock);
                var back = s.back; back.at += spot;
                var hit = s.hit; hit.at += spot;
                float wind = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.62f, .2f, soon));
                want = Pose.Mix(Ready, back, wind);
                // The swing is already under way before the key decides the exact moment.
                want = Pose.Mix(want, hit, p.pressedAt != null ? .7f : .3f * Mathf.InverseLerp(.13f, 0, soon));
                follow = p.pressedAt != null ? 60 : 18;
            }
            else
            {
                want = Ready;
                float breathe = Mathf.Sin(Time.time * 2.4f + side * 2) * .012f;
                want.at.y += breathe;
                if (match.phase == Phase.Point || match.phase == Phase.Over)
                {
                    want = new Pose(V(.30f, .78f + breathe, .16f), V(.2f, -.3f, .9f), V(-.95f, 0, .2f), 0, 8);
                    if (cheer > 0) want = new Pose(V(.30f, 1.55f + .05f * Mathf.Sin(Time.time * 16), .22f), V(0, .9f, .2f), V(-.9f, 0, .1f), 8, -4);
                }
                follow = 9;
            }
            now = Pose.Mix(now, want, 1 - Mathf.Exp(-follow * dt));

            bool relaxed = match.phase == Phase.Point || match.phase == Phase.Over;
            float low = relaxed ? .88f : serving ? .80f : sinceHit < .3f ? .84f : .79f - .11f * sink;
            hip = Mathf.SmoothDamp(hip, low, ref hipSpeed, .12f, 9, Mathf.Max(dt, 1e-4f));
            Step(ref right, V(.30f, 0, -.08f), left, dt);
            Step(ref left, V(-.28f, 0, .12f), right, dt);

            var wantLeft = V(-.27f, .98f, .40f);
            if (relaxed) wantLeft = V(-.30f, .80f, .12f);
            if (serving) wantLeft = Local(Court.At(match.ball.x, match.ball.y, match.phase == Phase.Serve ? Tuning.TossFrom : Tuning.TossFrom - 2)) - V(0, .045f, .02f);
            else if (!relaxed) wantLeft += V(.10f, .16f, -.02f) * Mathf.Clamp01(now.yaw / 45);
            leftHand = Vector3.Lerp(leftHand, wantLeft, 1 - Mathf.Exp(-(serving ? 30 : 10) * dt));
            Draw(match);
        }

        /// <summary>A foot stays planted until the body has moved off it, then steps, one at a time.</summary>
        void Step(ref Foot f, Vector3 rest, Foot other, float dt)
        {
            var home = root + Facing * rest + Vector3.ClampMagnitude(new Vector3(rootSpeed.x, 0, rootSpeed.z) * .1f, .16f);
            if (f.t >= 1)
            {
                float off = (home - f.at).magnitude;
                if (off < .12f || (other.t < .6f && off < .42f)) return;
                f.from = f.at;
                f.t = 0;
            }
            f.to = home;
            f.t = Mathf.Min(1, f.t + dt / .15f);
            f.at = Vector3.Lerp(f.from, f.to, Mathf.SmoothStep(0, 1, f.t));
            f.at.y = Mathf.Sin(f.t * Mathf.PI) * Mathf.Min(.07f, (f.to - f.from).magnitude * .3f);
            if (f.t >= 1) f.at.y = 0;
        }

        void Draw(Match match)
        {
            var facing = Facing;
            // A far ball is reached by bending over, not by a longer arm.
            float reach = new Vector2(now.at.x - .1f, now.at.z).magnitude;
            float lean = Mathf.Clamp(now.lean + Mathf.Max(0, now.at.z - .55f) * 55, -5, 68);
            float tilt = Mathf.Clamp((now.at.x - .1f) * (reach > .6f ? 26 : 12), -18, 18);
            var hipAt = root + facing * V(0, hip, -.04f - lean * .0022f);
            var midFeet = (right.at + left.at) / 2;
            hipAt += Vector3.ClampMagnitude(new Vector3(midFeet.x - root.x, 0, midFeet.z - root.z), .2f) * .4f;
            var bodyTurn = facing * Quaternion.Euler(lean, now.yaw, -tilt);
            if (match.phase == Phase.Over || match.phase == Phase.Point) bodyTurn = facing * Quaternion.Euler(lean, now.yaw, 0);
            pelvis.SetPositionAndRotation(hipAt, facing * Quaternion.Euler(lean * .4f, now.yaw * .5f, 0));
            torso.SetPositionAndRotation(hipAt + pelvis.up * .05f, bodyTurn);
            var top = torso.position + torso.up * Torso;
            neck.SetPositionAndRotation(top - torso.up * .03f, Quaternion.Slerp(bodyTurn, facing, .5f));
            var look = Court.At(match.ball.x, match.ball.y, match.ball.z) - (top + Vector3.up * .15f);
            look = Vector3.RotateTowards(facing * Vector3.forward, look.normalized, .9f, 0);
            head.SetPositionAndRotation(top + neck.up * .07f, Quaternion.LookRotation(look, Vector3.Slerp(Vector3.up, torso.up, .3f)));

            var tip = (facing * now.tip).normalized;
            var face = Vector3.ProjectOnPlane(facing * now.face, tip).normalized;
            var blade = root + facing * now.at;
            var wrist = blade - tip * Grip;
            var shoulder = torso.TransformPoint(V(.185f, .415f, 0));
            // Out of reach: the whole racket comes back with the hand.
            var arm = wrist - shoulder;
            if (arm.magnitude > Upper + Fore - .01f) wrist = shoulder + arm.normalized * (Upper + Fore - .01f);
            Limb(shoulder, wrist, Upper, Fore, facing * V(.55f, -.8f, -.45f), upperR, foreR);
            racket.SetPositionAndRotation(wrist + tip * Grip, Quaternion.LookRotation(face, tip));
            handR.SetPositionAndRotation(wrist, racket.rotation);

            shoulder = torso.TransformPoint(V(-.185f, .415f, 0));
            wrist = root + facing * leftHand;
            arm = wrist - shoulder;
            if (arm.magnitude > Upper + Fore - .01f) wrist = shoulder + arm.normalized * (Upper + Fore - .01f);
            Limb(shoulder, wrist, Upper, Fore, facing * V(-.6f, -.8f, -.3f), upperL, foreL);
            // The open palm carries the ball before a serve.
            bool palm = match.Server == side && (match.phase == Phase.Serve || match.phase == Phase.Toss);
            handL.SetPositionAndRotation(wrist, palm ? Quaternion.LookRotation(Vector3.up, facing * V(.25f, 0, 1)) : Quaternion.LookRotation(facing * V(.9f, .1f, .1f), foreL.up));

            Leg(V(.095f, -.03f, 0), right, V(.28f, 0, 1), 14, thighR, shinR, shoeR);
            Leg(V(-.095f, -.03f, 0), left, V(-.28f, 0, 1), -14, thighL, shinL, shoeL);
        }

        void Leg(Vector3 socket, Foot foot, Vector3 knee, float turn, Transform thigh, Transform shin, Transform shoe)
        {
            var from = pelvis.TransformPoint(socket);
            float heel = foot.t < 1 ? Mathf.Sin(foot.t * Mathf.PI) * 25 : 0;
            shoe.SetPositionAndRotation(foot.at, Facing * Quaternion.Euler(heel, turn, 0));
            var ankle = foot.at + Vector3.up * Ankle + shoe.forward * -.05f;
            Limb(from, ankle, Thigh, Shin, Facing * knee, thigh, shin);
        }

        /// <summary>Two bones from a to b, bent toward the hint. Segments run along their own y axis.</summary>
        static void Limb(Vector3 a, Vector3 b, float first, float second, Vector3 hint, Transform upper, Transform lower)
        {
            var line = b - a;
            float d = Mathf.Clamp(line.magnitude, Mathf.Abs(first - second) + .01f, first + second - .002f);
            var along = line.normalized;
            float near = (d * d + first * first - second * second) / (2 * d);
            var side = Vector3.ProjectOnPlane(hint, along).normalized;
            var joint = a + along * near + side * Mathf.Sqrt(Mathf.Max(0, first * first - near * near));
            upper.SetPositionAndRotation(a, Quaternion.FromToRotation(Vector3.up, joint - a));
            lower.SetPositionAndRotation(joint, Quaternion.FromToRotation(Vector3.up, a + along * d - joint));
        }
    }
}
