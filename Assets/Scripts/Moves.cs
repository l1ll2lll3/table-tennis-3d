using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace TableTennis
{
    /// <summary>One movement of the body, as Blender/strokes.py wrote it: channels of numbers over time, 0 = the ball is met.</summary>
    public sealed class Move
    {
        public const int Hips = 0, Pelvis = 3, Chest = 6, Racket = 9, Elbow = 18, Free = 21, Right = 24, Left = 29, Size = 34;
        static readonly Dictionary<string, (int at, int size)> channels = new Dictionary<string, (int, int)>
        {
            ["hips"] = (Hips, 3), ["pelvis"] = (Pelvis, 3), ["chest"] = (Chest, 3), ["racket"] = (Racket, 9), ["elbow"] = (Elbow, 3), ["free"] = (Free, 3), ["right"] = (Right, 5), ["left"] = (Left, 5),
        };

        sealed class Channel { public int at, size; public readonly List<float[]> keys = new List<float[]>(); }

        public string name;
        /// <summary>The middle of the blade when the ball is met, relative to the player.</summary>
        public Vector3 meets;
        readonly List<Channel> all = new List<Channel>();

        public static Dictionary<string, Move> Read(string text)
        {
            var moves = new Dictionary<string, Move>();
            Move m = null;
            foreach (var line in text.Split('\n'))
            {
                var w = line.Trim().Split(' ');
                if (w.Length < 2) continue;
                if (w[0] == "#") { moves[w[1]] = m = new Move { name = w[1] }; continue; }
                var (at, size) = channels[w[0]];
                var c = m.all.Find(x => x.at == at);
                if (c == null) m.all.Add(c = new Channel { at = at, size = size });
                var key = new float[size + 1];
                for (int i = 0; i <= size; i++) key[i] = float.Parse(w[i + 1], CultureInfo.InvariantCulture);
                c.keys.Add(key);
            }
            var v = new float[Size];
            foreach (var x in moves.Values) { x.At(0, v); x.meets = new Vector3(v[Racket], v[Racket + 1], v[Racket + 2]); }
            return moves;
        }

        /// <summary>The body at time t. Smooth through the keys, without running past a turning point.</summary>
        public void At(float t, float[] into)
        {
            foreach (var c in all)
            {
                var k = c.keys;
                int n = k.Count - 1, i = 0;
                if (t <= k[0][0]) { for (int j = 0; j < c.size; j++) into[c.at + j] = k[0][j + 1]; continue; }
                if (t >= k[n][0]) { for (int j = 0; j < c.size; j++) into[c.at + j] = k[n][j + 1]; continue; }
                while (k[i + 1][0] < t) i++;
                float h = k[i + 1][0] - k[i][0], s = (t - k[i][0]) / h, s2 = s * s, s3 = s2 * s;
                for (int j = 1; j <= c.size; j++)
                    into[c.at + j - 1] = (2 * s3 - 3 * s2 + 1) * k[i][j] + (s3 - 2 * s2 + s) * h * Slope(k, i, j) + (3 * s2 - 2 * s3) * k[i + 1][j] + (s3 - s2) * h * Slope(k, i + 1, j);
            }
        }

        static float Slope(List<float[]> k, int i, int j)
        {
            if (i == 0 || i == k.Count - 1) return 0;
            float before = k[i][0] - k[i - 1][0], after = k[i + 1][0] - k[i][0], a = (k[i][j] - k[i - 1][j]) / before, b = (k[i + 1][j] - k[i][j]) / after;
            return a * b <= 0 ? 0 : 3 * (before + after) / ((2 * after + before) / a + (after + 2 * before) / b);
        }
    }
}
