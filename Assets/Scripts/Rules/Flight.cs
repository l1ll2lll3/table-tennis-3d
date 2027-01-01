using System;

namespace TableTennis
{
    public sealed class BallState
    {
        public double x, y, z, vx, vy, vz, wx, wy, wz, top, side, pace;
        public bool cut, odd;
        public BallState Copy() => (BallState)MemberwiseClone();
    }

    /// <summary>
    /// How the ball flies and bounces: a port of src/physics.js. Lengths are in cm, spin in radians per second.
    /// x: left/right, y: depth (minus = near the camera), z: height. Runs at Slow times real speed.
    /// Values: Gossard et al., TT3D, https://arxiv.org/abs/2504.10035
    /// </summary>
    public static class Flight
    {
        public const double TableX = 76, TableY = 130, TableZ = 24, NetX = 82, NetTop = 34;
        public const double Slow = 0.59;
        public const double Gravity = 981 * Slow * Slow;
        public const double Drag = 3.8e-4 / 2.7e-3 / 100;
        public const double Magnus = 4.86e-6 / 2.7e-3;
        public const double Restitution = 0.85, Friction = 0.3, Radius = 2;
        public const double FullSpin = 70 * 2 * Math.PI * Slow;
        public const double SideBoost = 3.7; // not real: makes the sideways curve easy to see
        public const double SideTilt = 0.5;
        public const double Step = 1.0 / 240;
        public const double Contact = TableZ + 2.5;

        public static double Hypot(double a, double b, double c = 0) => Math.Sqrt(a * a + b * b + c * c);

        public static void SetSpinVector(BallState b, int dir)
        {
            b.wx = -b.top * dir * FullSpin;
            b.wy = b.side * SideTilt * FullSpin;
            b.wz = -b.side * dir * FullSpin;
        }

        public static void Fly(BallState b)
        {
            double slow = Drag * Hypot(b.vx, b.vy, b.vz);
            double ax = -slow * b.vx + Magnus * (b.wy * b.vz - b.wz * b.vy * SideBoost);
            double ay = -slow * b.vy + Magnus * (b.wz * b.vx - b.wx * b.vz);
            double az = -slow * b.vz + Magnus * (b.wx * b.vy - b.wy * b.vx) - Gravity;
            b.vx += ax * Step; b.vy += ay * Step; b.vz += az * Step;
            b.x += b.vx * Step; b.y += b.vy * Step; b.z += b.vz * Step;
        }

        /// <summary>Friction turns spin into speed and speed into spin until the ball rolls.</summary>
        public static void Bounce(BallState b)
        {
            double sx = b.vx - Radius * b.wy, sy = b.vy + Radius * b.wx;
            double slip = Hypot(sx, sy);
            double grip = slip > 0 ? Math.Min(0.4, Friction * (1 + Restitution) * Math.Abs(b.vz) / slip) : 0;
            b.vx -= grip * sx;
            b.vy -= grip * sy;
            b.wx -= 1.5 * grip * sy / Radius;
            b.wy += 1.5 * grip * sx / Radius;
            b.vz = -b.vz * Restitution;
            b.z = Contact;
        }

        public static bool OverTable(BallState b) => Math.Abs(b.x) <= TableX && Math.Abs(b.y) <= TableY;

        /// <summary>Sets the velocity so that the ball is at (x, y) at table height after this many seconds.</summary>
        public static void Aim(BallState ball, double x, double y, double time)
        {
            int steps = Math.Max(1, (int)Math.Floor(time / Step + 0.5));
            ball.vx = (x - ball.x) / time;
            ball.vy = (y - ball.y) / time;
            ball.vz = (Contact - ball.z) / time + 0.5 * Gravity * time;
            for (int n = 0; n < 12; n++)
            {
                var b = ball.Copy();
                for (int i = 0; i < steps; i++) Fly(b);
                double mx = x - b.x, my = y - b.y, mz = Contact - b.z;
                ball.vx += mx / time; ball.vy += my / time; ball.vz += mz / time;
                if (Hypot(mx, my, mz) < 0.3) break;
            }
        }

        public static double HeightAtNet(BallState ball)
        {
            var b = ball.Copy();
            for (int n = 0; n < 720 && b.y * ball.y > 0; n++) Fly(b);
            return b.z;
        }

        public static void AimAtNet(BallState ball, double height)
        {
            for (int n = 0; n < 6; n++)
            {
                var b = ball.Copy();
                double time = 0;
                while (b.y * ball.y > 0 && time < 2) { Fly(b); time += Step; }
                ball.vz += (height - b.z) / time;
            }
        }

        struct Try { public double x, y, time, net; public bool own; }

        /// <summary>A serve: down onto the server's side, over the net, landing at (x, y). Takes the lowest that works.</summary>
        public static bool AimServe(BallState ball, double x, double y)
        {
            bool found = false;
            double bestNet = 0, bx = 0, by = 0, bz = 0;
            for (int down = -20; down <= 260; down += 20)
            {
                var start = ball.Copy();
                start.vx = (x - ball.x) / 0.8; start.vy = (y - ball.y) / 0.8; start.vz = -down;
                Try? end = null;
                for (int n = 0; n < 14; n++)
                {
                    end = TryServe(start);
                    if (end == null) break;
                    double mx = x - end.Value.x, my = y - end.Value.y;
                    if (Hypot(mx, my) < 0.5) break;
                    start.vx += mx / end.Value.time * 0.9;
                    start.vy += my / end.Value.time * 0.9;
                    end = null;
                }
                if (end is Try e && e.own && e.net > NetTop + 4 && (!found || e.net < bestNet))
                {
                    found = true;
                    bestNet = e.net; bx = start.vx; by = start.vy; bz = start.vz;
                }
            }
            if (!found) return false;
            ball.vx = bx; ball.vy = by; ball.vz = bz;
            return true;
        }

        static Try? TryServe(BallState start)
        {
            var b = start.Copy();
            bool? own = null;
            double net = double.NegativeInfinity;
            for (int n = 0; n < 600; n++)
            {
                bool above = b.z >= Contact;
                double side = b.y;
                Fly(b);
                if (side * b.y <= 0) net = b.z;
                if (above && b.z < Contact)
                {
                    if (own.HasValue) return new Try { x = b.x, y = b.y, time = n * Step, own = own.Value, net = net };
                    own = OverTable(b) && Math.Abs(b.y) < TableY - 3 && b.y * start.y > 0;
                    Bounce(b);
                }
            }
            return null;
        }
    }
}
