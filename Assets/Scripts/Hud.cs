using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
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
        static readonly Color Red = Ui.Red, Blue = Ui.Blue, Soft = Ui.Soft;
        RectTransform canvas;
        [Tooltip("Has to hold Korean: a web page cannot use the fonts of the computer.")] public Font font;
        GameObject score, menu;
        public RectTransform Canvas => canvas;
        Text points0, points1, games, message, note, hint, formatText, rivalText, menuText, name0, name1, count;
        readonly Panel[] panels = new Panel[2];
        Image serve0, serve1, barBack, bar, flash;
        readonly Text[] shots = new Text[2];
        readonly float[] shotAge = { 9, 9 };
        Ring ring, flickRing;
        Text[] rows;
        Image rowBack;

        public void Build()
        {
            Ui.font = font;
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
            name0 = Words(s, "나", 28, new Vector2(-195, 0), Red);
            name1 = Words(s, "상대", 28, new Vector2(195, 0), Blue);
            points0 = Words(s, "0", 60, new Vector2(-85, 0), Color.white);
            points1 = Words(s, "0", 60, new Vector2(85, 0), Color.white);
            games = Words(s, ":", 30, Vector2.zero, Soft);
            count = Words(s, "", 64, Vector2.zero, Ui.Gold);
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

            for (int i = 0; i < 2; i++) panels[i] = new Panel(canvas, i);

            var m = Ui.Screen(canvas, "Menu", .68f);
            menu = m.gameObject;
            Words(m, "탁구", 90, new Vector2(0, 450), Color.white);
            rowBack = Box(m, Vector2.zero, new Vector2(620, RowHeight), new Color(1, .89f, .47f, .2f), .5f);
            formatText = Words(m, "", 32, new Vector2(FormatX, -268), new Color(1, .9f, .5f));
            rivalText = Words(m, "", 32, new Vector2(RivalX, -268), new Color(1, .9f, .5f));
            menuText = Words(m, "", 29, new Vector2(0, -165), Color.white);
            Box(m, StartAt, StartSize, new Color(1, .89f, .47f, .95f), .5f);
            var go = Words(m, "시작", 46, StartAt, new Color(.1f, .1f, .16f));
            go.GetComponent<Shadow>().enabled = false;
            Words(m, Application.isMobilePlatform ? "화면을 눌러서 고르고 시작하세요" : "마우스로 누르거나, ↑ ↓로 고르고 Space", 25, new Vector2(0, -450), Soft);
        }

        Ring Circle()
        {
            var o = new GameObject("Ring", typeof(RectTransform), typeof(CanvasRenderer));
            o.transform.SetParent(canvas, false);
            return o.AddComponent<Ring>();
        }

        static Image Box(RectTransform parent, Vector2 at, Vector2 size, Color color, float pivotY) => Ui.Box(parent, at, size, color, .5f, pivotY);
        static Text Words(RectTransform parent, string words, int size, Vector2 at, Color color) => Ui.Words(parent, words, size, at, color);

        /// <summary>Notes at the left or right edge, clear of where a phone has its buttons.</summary>
        sealed class Panel
        {
            readonly GameObject all;
            readonly Image back;
            readonly Text title, body;

            public Panel(RectTransform canvas, int side)
            {
                var r = Ui.Place(canvas, "Panel", new Vector2(side == 0 ? 24 : -24, -140), side, 1);
                float edge = side;
                back = Ui.Box(r, Vector2.zero, new Vector2(Width, 100), new Color(.04f, .05f, .09f, .62f), edge, 1);
                float left = side == 0 ? 20 : 20 - Width;
                title = Ui.Words(r, "", 28, new Vector2(left, -14), Ui.Gold, TextAnchor.UpperLeft, Width - 30);
                body = Ui.Words(r, "", 25, new Vector2(left, -60), Color.white, TextAnchor.UpperLeft, Width - 30);
                body.lineSpacing = 1.1f;
                all = r.gameObject;
                all.SetActive(false);
            }

            const float Width = 350;

            public void Set(string head, string words)
            {
                all.SetActive(head != "");
                if (head == "" || (title.text == head && body.text == words)) return;
                title.text = head;
                body.text = words;
                back.rectTransform.sizeDelta = new Vector2(Width, 78 + body.preferredHeight);
            }
        }

        /// <summary>side: 0 left, 1 right. An empty title hides it.</summary>
        public void Notes(int side, string title, string words) => panels[side].Set(title, words);

        public void Names(string left, string right) { name0.text = left; name1.text = right; }

        const float RowHeight = 62, RowTop = 345;
        static readonly Vector2 StartAt = new Vector2(0, -362), StartSize = new Vector2(360, 92);
        const float FormatX = -330, RivalX = 190;
        static float RowAt(int n) => RowTop - n * RowHeight;

        public void Menu(string[] names, int on, string format, string rival, string about)
        {
            menu.SetActive(true);
            rows ??= names.Select((x, n) => Words((RectTransform)menu.transform, x, 36, new Vector2(0, RowAt(n)), Color.white)).ToArray();
            for (int n = 0; n < rows.Length; n++) rows[n].color = n == on ? Ui.Gold : Color.white;
            rowBack.rectTransform.anchoredPosition = new Vector2(0, RowAt(on));
            formatText.text = format == "" ? "" : $"◀  {format}  ▶";
            rivalText.text = rival == "" ? "" : $"상대: {rival}  <size=24>({(Application.isMobilePlatform ? "눌러서" : "C로")} 바꾸기)</size>";
            menuText.text = about;
        }

        /// <summary>A click or a touch in this frame, measured from the middle of a screen 1080 high.</summary>
        public static bool Tapped(out Vector2 at)
        {
            at = Vector2.zero;
            var p = Pointer.current;
            if (p == null || !p.press.wasPressedThisFrame) return false;
            at = (p.position.ReadValue() - new Vector2(UnityEngine.Screen.width, UnityEngine.Screen.height) / 2) * (1080f / UnityEngine.Screen.height);
            return true;
        }

        /// <summary>What was clicked in the menu: a row, a turn of the format, the other opponent, or (true) the start button.</summary>
        public bool Pointed(int count, ref int row, ref int turn, ref bool swap)
        {
            if (!Tapped(out var at)) return false;
            if (Mathf.Abs(at.x) < 310)
                for (int n = 0; n < count; n++) if (Mathf.Abs(at.y - RowAt(n)) <= RowHeight / 2) row = n;
            if (Mathf.Abs(at.y + 268) < 36 && Mathf.Abs(at.x - FormatX) < 190) turn = at.x < FormatX ? -1 : 1;
            if (Mathf.Abs(at.y + 268) < 36 && Mathf.Abs(at.x - RivalX) < 300) swap = true;
            return Mathf.Abs(at.x - StartAt.x) < StartSize.x / 2 && Mathf.Abs(at.y - StartAt.y) < StartSize.y / 2;
        }

        /// <summary>Only the hall, with or without the score.</summary>
        public void Clear(bool playing)
        {
            menu.SetActive(false);
            score.SetActive(playing);
            foreach (var s in shots) s.text = "";
        }
        public void HideScore() => score.SetActive(false);

        public void Say(string words, string why, int side)
        {
            message.text = words;
            message.color = side < 0 ? Color.white : side == 0 ? Red : Blue;
            note.text = why;
        }

        /// <summary>Makes room for the strength of both players under the score.</summary>
        public void Lower(bool on)
        {
            message.rectTransform.anchoredPosition = new Vector2(0, on ? 310 : 376);
            note.rectTransform.anchoredPosition = new Vector2(0, on ? 256 : 322);
        }

        public void Hint(string words) => hint.text = words;
        public void Flash(float much) => flash.color = new Color(1, 1, 1, much);

        public void ShowShot(int side, string words, bool clean, Vector3 at, float near, Camera cam, bool above)
        {
            shots[side].text = words;
            shots[side].color = clean ? new Color(1, .9f, .45f) : Color.white;
            shots[side].rectTransform.anchoredPosition = Screen(at, cam) + (side == 0 && !above ? new Vector2(at.x < near ? -250 : 250, 40) : new Vector2(0, 130));
            shotAge[side] = 0;
        }

        public void Float(string words, Vector3 at, Camera cam)
        {
            shots[0].text = words;
            shots[0].color = Color.white;
            shots[0].rectTransform.anchoredPosition = Screen(at, cam);
            shotAge[0] = 0;
        }

        public Vector2 Screen(Vector3 world, Camera cam)
        {
            var v = cam.WorldToViewportPoint(world);
            return new Vector2((v.x - .5f) * canvas.rect.width, (v.y - .5f) * canvas.rect.height);
        }

        /// <summary>load: how much spin or strength is gathered, below 0 for none. run: strokes in a row, shown instead of points, or -1.</summary>
        public void Draw(Match match, bool person, float load, Color loadColor, int run, Camera cam, Vector3 body)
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
            count.text = run >= 0 ? run.ToString() : "";
            points0.text = run >= 0 ? "" : match.scores[0].ToString();
            points1.text = run >= 0 ? "" : match.scores[1].ToString();
            games.text = run >= 0 ? "" : match.bestOf > 1 ? $"{match.games[0]} : {match.games[1]}" : ":";
            serve0.enabled = run < 0 && match.Server == 0;
            serve1.enabled = run < 0 && match.Server == 1;
            if (!person) return;
            Cue(match, cam);
            if (load < 0) return;
            barBack.gameObject.SetActive(true);
            barBack.rectTransform.anchoredPosition = Screen(body + new Vector3(-.62f, 1.05f, 0), cam);
            bar.rectTransform.sizeDelta = new Vector2(12, 160 * Mathf.Max(.03f, load));
            bar.color = loadColor;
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
            bool high = match.IsHigh(meet);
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
