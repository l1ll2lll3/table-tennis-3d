using UnityEngine;
using UnityEngine.UI;

namespace TableTennis
{
    /// <summary>A ring of any size, drawn on top of everything.</summary>
    public sealed class Ring : MaskableGraphic
    {
        public float radius = 40, thickness = 5;
        public void Set(float r, float t, Color c) { radius = r; thickness = t; color = c; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            const int n = 56;
            for (int i = 0; i <= n; i++)
            {
                float a = i * Mathf.PI * 2 / n;
                var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                vh.AddVert(d * (radius - thickness / 2), color, Vector2.zero);
                vh.AddVert(d * (radius + thickness / 2), color, Vector2.zero);
                if (i == 0) continue;
                vh.AddTriangle(i * 2 - 2, i * 2 - 1, i * 2);
                vh.AddTriangle(i * 2, i * 2 - 1, i * 2 + 1);
            }
        }
    }

    /// <summary>Score, words, the timing ring and the menu. Built in code, for a screen 1080 high.</summary>
    public sealed class Hud : MonoBehaviour
    {
        static readonly Color Red = new Color(1, .45f, .40f), Blue = new Color(.45f, .74f, 1), Soft = new Color(1, 1, 1, .72f);
        RectTransform canvas;
        Font font;
        GameObject score, menu;
        Text points0, points1, games, message, note, hint, choice;
        Image serve0, serve1, barBack, bar, flash;
        readonly Text[] shots = new Text[2];
        readonly float[] shotAge = { 9, 9 };
        Ring ring, flickRing;

        public void Build()
        {
            font = Font.CreateDynamicFontFromOSFont(new[] { "Apple SD Gothic Neo", "Malgun Gothic", "Noto Sans CJK KR", "Arial" }, 48);
            var o = new GameObject("Canvas", typeof(Canvas), typeof(CanvasScaler));
            o.transform.SetParent(transform);
            o.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = o.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 1;
            canvas = (RectTransform)o.transform;
            flash = Box(canvas, Vector2.zero, new Vector2(4000, 2000), new Color(1, 1, 1, 0), .5f);

            score = new GameObject("Score", typeof(RectTransform));
            var s = (RectTransform)score.transform;
            s.SetParent(canvas, false);
            s.anchorMin = s.anchorMax = new Vector2(.5f, 1);
            s.anchoredPosition = new Vector2(0, -66);
            Box(s, Vector2.zero, new Vector2(500, 88), new Color(.04f, .05f, .09f, .82f), .5f);
            Box(s, new Vector2(-247, 0), new Vector2(6, 88), Red, .5f);
            Box(s, new Vector2(247, 0), new Vector2(6, 88), Blue, .5f);
            Words(s, "나", 28, new Vector2(-195, 0), Red);
            Words(s, "상대", 28, new Vector2(195, 0), Blue);
            points0 = Words(s, "0", 60, new Vector2(-85, 0), Color.white);
            points1 = Words(s, "0", 60, new Vector2(85, 0), Color.white);
            games = Words(s, ":", 30, Vector2.zero, Soft);
            serve0 = Box(s, new Vector2(-142, 0), new Vector2(12, 12), new Color(1, .9f, .45f), .5f);
            serve1 = Box(s, new Vector2(142, 0), new Vector2(12, 12), new Color(1, .9f, .45f), .5f);

            message = Words(canvas, "", 64, new Vector2(0, 376), Color.white);
            note = Words(canvas, "", 30, new Vector2(0, 322), Soft);
            hint = Words(canvas, "", 26, new Vector2(0, -500), Soft);
            shots[0] = Words(canvas, "", 34, Vector2.zero, Color.white);
            shots[1] = Words(canvas, "", 30, Vector2.zero, Color.white);
            ring = Circle();
            flickRing = Circle();
            barBack = Box(canvas, Vector2.zero, new Vector2(20, 168), new Color(.04f, .05f, .09f, .8f), .5f);
            bar = Box(barBack.rectTransform, new Vector2(0, -80), new Vector2(12, 160), Color.white, 0);

            menu = new GameObject("Menu", typeof(RectTransform));
            var m = (RectTransform)menu.transform;
            m.SetParent(canvas, false);
            Box(m, Vector2.zero, new Vector2(4000, 2000), new Color(.02f, .03f, .06f, .55f), .5f);
            Words(m, "탁구", 130, new Vector2(0, 376), Color.white);
            choice = Words(m, "", 44, new Vector2(0, 75), new Color(1, .9f, .5f));
            Words(m, "화살표를 누르고 있으면 회전이 모이고, 떼는 순간 칩니다.\n고리가 공 크기로 줄어들 때 떼세요.\n\n↑ 드라이브     ↓ 커트     ← → 횡회전 (↑ ↓와 함께 눌러도 됩니다)\nSpace 스매시 (빨간 고리) · 치키타 (초록 고리)     C 로브\n서브도 같은 키예요. C를 누른 채 서브하면 길게 갑니다.", 30, new Vector2(0, -160), Soft);
            Words(m, "Space 시작", 46, new Vector2(0, -360), Color.white);
        }

        Ring Circle()
        {
            var o = new GameObject("Ring", typeof(RectTransform), typeof(CanvasRenderer));
            o.transform.SetParent(canvas, false);
            return o.AddComponent<Ring>();
        }

        static Image Box(RectTransform parent, Vector2 at, Vector2 size, Color color, float pivotY)
        {
            var o = new GameObject("Box", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            var r = (RectTransform)o.transform;
            r.SetParent(parent, false);
            r.pivot = new Vector2(.5f, pivotY);
            r.sizeDelta = size;
            r.anchoredPosition = at;
            o.GetComponent<Image>().color = color;
            return o.GetComponent<Image>();
        }

        Text Words(RectTransform parent, string words, int size, Vector2 at, Color color)
        {
            var o = new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow));
            var r = (RectTransform)o.transform;
            r.SetParent(parent, false);
            r.anchoredPosition = at;
            r.sizeDelta = new Vector2(1700, 400);
            var t = o.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.fontStyle = FontStyle.Bold; t.color = color; t.text = words;
            t.alignment = TextAnchor.MiddleCenter;
            t.lineSpacing = 1.25f;
            o.GetComponent<Shadow>().effectColor = new Color(0, 0, 0, .6f);
            o.GetComponent<Shadow>().effectDistance = new Vector2(2, -2);
            return t;
        }

        public void Menu(bool on, string level, string format)
        {
            menu.SetActive(on);
            score.SetActive(!on);
            choice.text = $"←  {level}  →\n<size=32>↑ ↓  {format}</size>";
        }

        public void Say(string words, string why, int side)
        {
            message.text = words;
            message.color = side < 0 ? Color.white : side == 0 ? Red : Blue;
            note.text = why;
        }

        public void Hint(string words) => hint.text = words;
        public void Flash(float much) => flash.color = new Color(1, 1, 1, much);

        public void ShowShot(int side, string words, bool clean, Vector3 at, float near, Camera cam)
        {
            shots[side].text = words;
            shots[side].color = clean ? new Color(1, .9f, .45f) : Color.white;
            shots[side].rectTransform.anchoredPosition = Screen(at, cam) + (side == 0 ? new Vector2(at.x < near ? -250 : 250, 40) : new Vector2(0, 130));
            shotAge[side] = 0;
        }

        Vector2 Screen(Vector3 world, Camera cam)
        {
            var v = cam.WorldToViewportPoint(world);
            return new Vector2((v.x - .5f) * canvas.rect.width, (v.y - .5f) * canvas.rect.height);
        }

        public void Draw(Match match, Charge charge, bool person, Camera cam, Vector3 body)
        {
            flash.color = new Color(1, 1, 1, Mathf.MoveTowards(flash.color.a, 0, Time.deltaTime * 1.6f));
            for (int i = 0; i < 2; i++)
            {
                shotAge[i] += Time.deltaTime;
                var c = shots[i].color;
                c.a = Mathf.Clamp01((.95f - shotAge[i]) / .35f);
                shots[i].color = c;
                shots[i].rectTransform.anchoredPosition += Vector2.up * (Time.deltaTime * 26);
            }
            ring.enabled = flickRing.enabled = false;
            barBack.gameObject.SetActive(false);
            if (match == null) return;
            points0.text = match.scores[0].ToString();
            points1.text = match.scores[1].ToString();
            games.text = match.bestOf > 1 ? $"{match.games[0]} : {match.games[1]}" : ":";
            serve0.enabled = match.Server == 0;
            serve1.enabled = match.Server == 1;
            if (!person) return;
            Cue(match, cam);
            if (!charge.Loading) return;
            barBack.gameObject.SetActive(true);
            barBack.rectTransform.anchoredPosition = Screen(body + new Vector3(-.62f, 1.05f, 0), cam);
            bar.rectTransform.sizeDelta = new Vector2(12, 160 * Mathf.Max(.03f, (float)charge.LevelAt(match.clock)));
            bar.color = charge.wayY > 0 ? Game.TopColor : charge.wayY < 0 ? Game.CutColor : Game.SideColor;
        }

        /// <summary>Closes on the ball at the moment to hit it.</summary>
        void Cue(Match match, Camera cam)
        {
            var p = match.players[0];
            if (match.phase != Phase.Rally || p.meet == null || p.pressedAt != null) return;
            var meet = p.meet;
            float alpha = match.canReturn == 0 ? 1 : .5f;
            bool open = false;
            if (meet.flick != null)
            {
                float soon = (float)(meet.flickAt - match.clock);
                open = soon < .55f && soon > -(float)(Tuning.Good * Tuning.FlickShare);
                if (open) Show(flickRing, Court.At(meet.flick.x, meet.flick.y, meet.flick.z), soon, Mathf.Abs(soon) <= Tuning.Perfect * Tuning.FlickShare, new Color(.43f, 1, .55f, alpha), cam);
            }
            float left = (float)(meet.at - match.clock);
            if (left > .55f || left < -Tuning.Good) return;
            bool high = Match.IsHigh(meet);
            Show(ring, Court.At(meet.x, meet.y, meet.z), left, Mathf.Abs(left) <= Tuning.Perfect, high ? new Color(1, .35f, .3f, open ? .3f : alpha) : new Color(1, .89f, .47f, open ? .3f : alpha), cam);
        }

        void Show(Ring r, Vector3 at, float left, bool now, Color color, Camera cam)
        {
            r.enabled = true;
            r.rectTransform.anchoredPosition = Screen(at, cam);
            if (now && color.r > .9f && color.g > .5f) color = new Color(1, 1, 1, color.a);
            r.Set(20 + Mathf.Max(0, left) * 240, now ? 9 : 5, color);
        }
    }
}
