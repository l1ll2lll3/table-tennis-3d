using System;

namespace TableTennis
{
    /// <summary>What the person's keys are doing this frame. A direction counts as down in the frame it is pressed.</summary>
    public struct Keys { public bool left, right, up, down, smash, lobPressed, lobHeld; }

    /// <summary>Hold a direction to load up spin, let go to hit. Port of Charge in src/main.js.</summary>
    public sealed class Charge
    {
        const double Start = 0.08, Full = 0.6;
        double? since;
        int count;
        bool spent, ended;
        public int wayX, wayY;
        public bool Loading => since != null;
        public void Reset() { since = null; count = wayX = wayY = 0; spent = ended = false; }

        public double LevelAt(double clock) => since == null ? 0 : Math.Min(1, Math.Max(0, (clock - since.Value - Start) / Full));

        public Order Read(Match match, Keys k)
        {
            int left = k.left ? 1 : 0, right = k.right ? 1 : 0, up = k.up ? 1 : 0, down = k.down ? 1 : 0;
            int now = left + right + up + down;
            bool serving = match.phase == Phase.Serve;
            int isLong = serving && (k.lobHeld || k.lobPressed) ? 1 : 0;
            var order = new Order();
            bool over = match.phase == Phase.Point;
            if (over && !ended) { since = null; spent = now > 0; }
            ended = over;
            if (k.smash || (!serving && k.lobPressed))
            {
                bool flick = k.smash && match.CanFlick(0);
                order.x = right - left;
                order.y = isLong;
                order.shot = flick ? Shot.Flick : k.smash ? Shot.Smash : Shot.Lob;
                order.power = Tuning.PowerBase + Tuning.PowerRange * (flick ? 0.6 : k.smash ? 1 : 0);
                since = null;
                spent = now > 0;
            }
            else if (since != null && now < count)
            {
                if (wayX != 0 || wayY != 0)
                {
                    order.x = order.curve = wayX;
                    order.y = isLong;
                    order.power = Tuning.PowerBase - Tuning.PowerRange + 2 * Tuning.PowerRange * LevelAt(match.clock);
                    order.shot = wayY > 0 ? Shot.Drive : wayY < 0 ? Shot.Cut : serving ? Shot.Lob : Shot.Side;
                }
                since = null;
                spent = now > 0;
            }
            else if (now > 0 && !spent)
            {
                since ??= match.clock;
                wayX = right - left;
                wayY = up - down;
            }
            if (now == 0) spent = false;
            count = now;
            return order;
        }
    }
}
