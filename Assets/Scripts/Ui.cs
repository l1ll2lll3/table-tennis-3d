using UnityEngine;
using UnityEngine.UI;

namespace TableTennis
{
    /// <summary>Keys pressed in this frame, for menus.</summary>
    public struct Press { public bool left, right, up, down, go, back, fresh, pause, leave, view; public int digit; public int Across => (right ? 1 : 0) - (left ? 1 : 0); public int Down => (down ? 1 : 0) - (up ? 1 : 0); }

    /// <summary>The few things all screens are made of. Sizes are for a screen 1080 high.</summary>
    public static class Ui
    {
        public static Font font;
        public static readonly Color Red = new Color(1, .45f, .40f), Blue = new Color(.45f, .74f, 1), Soft = new Color(1, 1, 1, .72f), Gold = new Color(1, .9f, .47f),
            Dark = new Color(.04f, .05f, .09f, .82f), Green = new Color(.43f, 1, .55f), Slate = new Color(.23f, .27f, .40f), Dim = new Color(1, 1, 1, .45f);

        /// <summary>What the keys are called: on a phone they are buttons.</summary>
        public static string Go => Application.isMobilePlatform ? "[확인]" : "Space";
        public static string Back => Application.isMobilePlatform ? "[메뉴]" : "Esc";

        /// <summary>An empty place for others. side: 0 = left edge of the screen, .5 = middle, 1 = right edge.</summary>
        public static RectTransform Place(Transform parent, string name, Vector2 at, float side = .5f, float height = .5f)
        {
            var r = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = new Vector2(side, height);
            r.anchoredPosition = at;
            return r;
        }

        /// <summary>A whole screen over the hall.</summary>
        public static RectTransform Screen(Transform canvas, string name, float dark)
        {
            var r = Place(canvas, name, Vector2.zero);
            Box(r, Vector2.zero, new Vector2(4000, 2000), new Color(.03f, .04f, .08f, dark));
            return r;
        }

        public static Image Box(Transform parent, Vector2 at, Vector2 size, Color color, float pivotX = .5f, float pivotY = .5f)
        {
            var r = (RectTransform)new GameObject("Box", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).transform;
            r.SetParent(parent, false);
            r.pivot = new Vector2(pivotX, pivotY);
            r.sizeDelta = size;
            r.anchoredPosition = at;
            var i = r.GetComponent<Image>();
            i.color = color;
            i.raycastTarget = false;
            return i;
        }

        /// <summary>at is the middle of the text, or its left or right edge, as anchor says.</summary>
        public static Text Words(Transform parent, string words, int size, Vector2 at, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, float width = 1700)
        {
            var r = (RectTransform)new GameObject("Text", typeof(RectTransform), typeof(CanvasRenderer), typeof(Text), typeof(Shadow)).transform;
            r.SetParent(parent, false);
            int column = (int)anchor % 3, row = (int)anchor / 3;
            r.pivot = new Vector2(column * .5f, 1 - row * .5f);
            r.anchoredPosition = at;
            r.sizeDelta = new Vector2(width, 400);
            var t = r.GetComponent<Text>();
            t.font = font; t.fontSize = size; t.color = color; t.text = words;
            t.alignment = anchor;
            t.lineSpacing = 1.25f;
            t.raycastTarget = false;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            var s = r.GetComponent<Shadow>();
            s.effectColor = new Color(0, 0, 0, .6f);
            s.effectDistance = new Vector2(2, -2);
            return t;
        }

        public static string Hex(Color c, string words) => $"<color=#{ColorUtility.ToHtmlStringRGB(c)}>{words}</color>";
        public static string Games(int[] g) => $"{g[0]} : {g[1]}";
        public static string Format(int bestOf, bool every) => every ? $"{bestOf}판 모두" : bestOf == 1 ? "단판" : $"{bestOf}판 {bestOf / 2 + 1}선승";
    }

    /// <summary>A part of the table, drawn over the picture.</summary>
    public sealed class Zone : MaskableGraphic
    {
        readonly Vector2[] corners = new Vector2[4];
        public void Set(Vector2[] to, Color c) { to.CopyTo(corners, 0); color = c; SetVerticesDirty(); }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            foreach (var c in corners) vh.AddVert(c, color, Vector2.zero);
            vh.AddTriangle(0, 1, 2);
            vh.AddTriangle(0, 2, 3);
        }
    }
}
