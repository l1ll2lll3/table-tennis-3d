using System;
using System.Collections.Generic;

namespace TableTennis
{
    public sealed class Lesson
    {
        public string name, tip;
        public Order serve;
        static Lesson Of(string name, Shot shot, int x, int y, string tip, double power = .95) =>
            new Lesson { name = name, tip = tip, serve = new Order { shot = shot, x = x, y = y, power = power } };
        // y: for the far side minus is toward the net, which makes a long serve.
        public static readonly Lesson[] All =
        {
            Of("짧은 커트", Shot.Cut, 0, 1, "커트, 또는 길게 모아 커트 드라이브"),
            Of("짧은 탑스핀", Shot.Drive, 0, 1, "앞으로 나가 드라이브"),
            Of("짧은 횡회전 ←", Shot.Lob, -1, 1, "↓로 결대로 푸시, 또는 ↑←로 드라이브"),
            Of("짧은 횡회전 →", Shot.Lob, 1, 1, "↓로 결대로 푸시, 또는 ↑→로 드라이브"),
            Of("긴 커트", Shot.Cut, 0, -1, "길게 모아 커트 드라이브, 또는 커트"),
            Of("긴 탑스핀", Shot.Drive, 0, -1, "뒤에서 드라이브, 커트는 뜹니다"),
            Of("긴 횡회전 ←", Shot.Lob, -1, -1, "↓로 결대로 푸시, 또는 ↑←로 드라이브"),
            Of("긴 횡회전 →", Shot.Lob, 1, -1, "↓로 결대로 푸시, 또는 ↑→로 드라이브"),
            Of("회전 약한 커트", Shot.Cut, 0, 1, "약한 드라이브, 강하면 아웃", .25),
        };
    }

    /// <summary>Spin practice: the far side feeds one kind of serve, and only the near player's return is judged. Port of src/drill.js.</summary>
    public sealed class Drill : Match
    {
        public int? choice; // in Lesson.All, or null for a random one each time
        public Lesson lesson;

        public Drill(Func<double> random) : base(random, new double[] { 1, 1 }, new[] { .12, .12 }) { }

        public void Choose(int? which)
        {
            choice = which;
            if (phase == Phase.Serve) PickLesson();
        }

        void PickLesson() => lesson = Lesson.All[choice ?? random.Below(Lesson.All.Length)];
        public override int Server => 1;

        protected override void StartPoint()
        {
            base.StartPoint();
            PickLesson();
        }

        protected override void JudgeBounce(int side, List<MatchEvent> events)
        {
            if (!(lastHitter == 0 && side == 1)) base.JudgeBounce(side, events);
            else if (lastContact.Value.pop > .3) Score(1, "high", events);
            else Score(0, "good", events);
        }

        // Counts good and bad returns; practice never ends.
        protected override void JudgeGame(int side, List<MatchEvent> events) { }
    }

    public sealed class Feeder : IMind
    {
        double wait = 1;

        public Order Think(Match match, double dt)
        {
            if (match.phase != Phase.Serve) { wait = 1; return new Order(); }
            wait -= dt;
            return wait > 0 ? new Order() : ((Drill)match).lesson.serve;
        }
    }
}
