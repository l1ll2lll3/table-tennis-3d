using System.Linq;
using UnityEngine;
using UnityEngine.UI;

namespace TableTennis
{
    /// <summary>How good the player is, what to practise next and with whom, and what the last practice brought. Port of src/gym.js.</summary>
    public sealed class GymScreen
    {
        public enum Choice { None, Leave, Practise, Bout, League, Open }

        sealed class Item { public string name, about; public Stroke stroke; public Choice start; public bool rest; }
        const string After = " 공을 끊기지 않게 이어 친 뒤,\n서브를 넣고 바로 공격하기를 8번 합니다.";
        static readonly Item[] Items =
        {
            new Item { name = "포핸드 연습", stroke = Stroke.All[0], start = Choice.Practise, about = "몸 오른쪽" + After },
            new Item { name = "백핸드 연습", stroke = Stroke.All[1], start = Choice.Practise, about = "몸 왼쪽" + After },
            new Item { name = "커트 연습", stroke = Stroke.All[2], start = Choice.Practise, about = "서로 깎아 치는" + After },
            new Item { name = "연습 시합", start = Choice.Bout, about = "탁구장 사람과 3판 2선승으로 겨룹니다.\n선수는 스스로 치고, 두 점마다 어디를 노릴지 고릅니다." },
            new Item { name = "리그전", start = Choice.League, about = "한 달 동안 탁구장 사람 모두와 5판 3선승으로 겨룹니다.\n연습하는 날에 하루 두 경기까지 더 할 수 있습니다." },
            new Item { name = "대회", start = Choice.Open, about = "한 달에 한 번, 하루에 예선과 본선을 모두 치릅니다." },
            new Item { name = "달리기", about = "체력만 늘립니다. 바로 끝납니다.\n체력이 좋으면 덜 지칩니다." },
            new Item { name = "쉬기", rest = true, about = "피로를 풉니다. 바로 끝납니다.\n지치면 타이밍이 빠듯하고 덜 늡니다." },
        };
        const float Top = 318, Step = 46, BarX = -610, BarWidth = 260;

        readonly Game game;
        readonly RectTransform all;
        readonly Text status, tired, partner, about, result, keys;
        readonly Text[] values = new Text[8], list = new Text[Items.Length];
        readonly Image[] bars = new Image[9], more = new Image[8];
        int pick, mate;
        bool dropAsked;
        DayResult last;

        public bool Open => all.gameObject.activeSelf;
        public Stroke PickedStroke => Items[pick].stroke;
        public Partner PickedPartner => Partner.All[mate];

        public GymScreen(Game game, Transform canvas)
        {
            this.game = game;
            all = Ui.Screen(canvas, "Gym", .9f);
            Ui.Words(all, "평소 연습", 54, new Vector2(0, 460), Color.white);
            status = Ui.Words(all, "", 28, new Vector2(0, 396), Ui.Soft);
            for (int n = 0; n < 9; n++)
            {
                float y = Top - n * Step - (n == 8 ? 12 : 0);
                Ui.Words(all, n < 8 ? Career.SkillNames[n] : "피로", 30, new Vector2(-780, y), Color.white, TextAnchor.MiddleLeft, 200);
                Ui.Box(all, new Vector2(BarX, y), new Vector2(BarWidth, 18), Ui.Slate, 0);
                bars[n] = Ui.Box(all, new Vector2(BarX, y), new Vector2(0, 18), Ui.Gold, 0);
                if (n < 8) more[n] = Ui.Box(all, new Vector2(BarX, y), new Vector2(0, 18), Ui.Green, 0);
                var value = Ui.Words(all, "", 30, new Vector2(BarX + BarWidth + 24, y), Ui.Gold, TextAnchor.MiddleLeft, 260);
                if (n < 8) values[n] = value; else tired = value;
            }
            for (int n = 0; n < Items.Length; n++) list[n] = Ui.Words(all, "", 32, new Vector2(110, Top - n * Step), Color.white, TextAnchor.MiddleLeft, 700);
            partner = Ui.Words(all, "", 32, new Vector2(0, -108), Ui.Gold);
            about = Ui.Words(all, "", 27, new Vector2(0, -206), Ui.Soft, TextAnchor.MiddleCenter, 1180);
            result = Ui.Words(all, "", 30, new Vector2(0, -350), Color.white, TextAnchor.MiddleCenter, 1180);
            keys = Ui.Words(all, "", 30, new Vector2(0, -466), Ui.Gold, TextAnchor.MiddleCenter, 1180);
            Close();
        }

        public void Close() => all.gameObject.SetActive(false);

        public void Show(DayResult result = null)
        {
            last = result;
            if (game.career.Away) pick = 5;
            dropAsked = false;
            all.gameObject.SetActive(true);
            Draw();
        }

        public Choice Update(Press k)
        {
            var career = game.career;
            if (k.back) return Choice.Leave;
            if (k.fresh)
            {
                // Throwing a trained player away takes a second press.
                if (dropAsked) { game.NewCareer(); Show(); }
                else { dropAsked = true; Draw(); }
                return Choice.None;
            }
            if (k.Down != 0 || k.Across != 0)
            {
                pick = (pick + k.Down + Items.Length) % Items.Length;
                mate = (mate + k.Across + 3) % 3;
                dropAsked = false;
                Draw();
            }
            if (!k.go) return Choice.None;
            var item = Items[pick];
            if (item.start == Choice.Open && career.data.open.entered && !career.Away) return Choice.None; // once a month
            if (career.Away && item.start != Choice.Open)
            {
                result.text = "오늘은 대회 날입니다. 대회를 마쳐야 다른 것을 할 수 있습니다.";
                return Choice.None;
            }
            if (item.start != Choice.None) return item.start;
            var day = item.rest ? career.Rest() : career.Run();
            Page.Save(career);
            Show(day);
            return Choice.None;
        }

        static void Fill(Image bar, double from, double to)
        {
            bar.rectTransform.anchoredPosition = new Vector2(BarX + BarWidth * (float)from / 100, bar.rectTransform.anchoredPosition.y);
            bar.rectTransform.sizeDelta = new Vector2(BarWidth * (float)(to - from) / 100, 18);
        }

        public void Draw()
        {
            var career = game.career;
            var d = career.data;
            string matches = d.won + d.lost > 0 ? $" · 시합 {d.won}승 {d.lost}패" : "";
            status.text = $"{career.Rank} · 구력 {Career.TimeOf(d.week)} · 연습 {d.count}번 · {d.week}주째, 이번 주 {Career.Sessions}번 중 {d.done.Count + 1}번째{matches}";
            for (int n = 0; n < 8; n++)
            {
                double now = d.skills[n], before = last != null ? last.before[n] : now, added = now - before;
                values[n].text = now.ToString("F1") + (added >= .05 ? Ui.Hex(Ui.Green, $"  +{added:F1}") : "");
                Fill(bars[n], 0, before);
                Fill(more[n], before, added > 0 ? System.Math.Max(now, before + 1.5) : before);
            }
            double worn = Career.Wear(d.tired);
            tired.text = worn > .5 ? "많이 지침" : worn > 0 ? "조금 지침" : "괜찮음";
            tired.color = worn > .5 ? Ui.Red : worn > 0 ? Ui.Gold : Color.white;
            bars[8].color = worn > .5 ? Ui.Red : worn > 0 ? new Color(1, .63f, .3f) : Ui.Blue;
            Fill(bars[8], 0, d.tired);
            for (int n = 0; n < Items.Length; n++)
            {
                var item = Items[n];
                int best = item.stroke != null ? d.records[n] : 0;
                string extra = best > 0 ? $"최고 {best}번" : item.start == Choice.League ? $"{d.league.mine.Count} / 7경기"
                    : item.start == Choice.Open ? (!d.open.entered ? $"{d.open.plan.entrants}명" : career.Away ? "하는 중" : d.open.cup.outcome) : "";
                list[n].text = $"{(n == pick ? "▶ " : "")}{item.name}  <size=26>{extra}</size>";
                list[n].color = n == pick ? Ui.Gold : Color.white;
            }
            var picked = Items[pick];
            partner.text = picked.stroke != null ? $"상대  ◀ {PickedPartner.name} ▶" : "";
            about.text = picked.stroke != null ? $"{PickedPartner.about}\n{picked.about}"
                : picked.start == Choice.Open ? $"{picked.about}\n{(d.open.entered && !career.Away ? "이번 달 대회는 끝났습니다." : ClubScreen.Describe(d.open.plan))}" : picked.about;
            result.text = last != null ? Summary(last) : "일주일에 세 번 연습하거나 시합합니다. 같은 것만 되풀이하면 덜 늡니다.";
            keys.text = dropAsked ? "N을 한 번 더 누르면 지금까지 키운 실력을 버리고 처음부터 시작합니다"
                : $"↑ ↓ 고르기{(picked.stroke != null ? " · ← → 상대" : "")} · {Ui.Go} 시작 · N 처음부터 · {Ui.Back} 나가기";
        }

        string Summary(DayResult r)
        {
            var d = game.career.data;
            string line = r.kind == "open" ? $"대회를 마쳤습니다: {d.opens.Last().outcome}"
                : r.kind == "bout" ? $"{r.rival}에게 {(r.won ? "이겼습니다!" : "졌습니다.")} ({Ui.Games(r.games)})"
                : r.kind == "rest" ? $"푹 쉬었습니다. 피로 {r.tired[0]:F0} → {r.tired[1]:F0}"
                : r.kind == "run" ? "달리기를 마쳤습니다."
                : $"이어 치기 최고 {r.best}번{(r.record ? " (새 기록!)" : "")} · 서브 후 공격 {r.sets}번 중 {r.goods}번 성공, 그중 {r.planned}번은 예상대로";
            if (!r.newWeek) return line;
            var past = d.leagues.LastOrDefault();
            return line + (past != null && past.week == d.week
                ? $"\n한 달 리그전이 끝났습니다: {past.of}명 중 {past.place}위 ({past.won}승 {past.lost}패). 새 리그가 시작됩니다." : "\n한 주가 지나 피로가 풀렸습니다.");
        }
    }
}
