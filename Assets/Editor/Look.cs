using System.Collections.Generic;
using System.IO;
using System.Linq;
using TableTennis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Menu Table Tennis / Look At Strokes: plays matches without the clock, measures how well the racket finds the ball,
/// and photographs the first strokes of every kind into Build-look. The scene is opened again afterwards; nothing in it is kept.</summary>
public static class Look
{
    const int Before = 15, After = 16;

    [MenuItem("Table Tennis/Look At Strokes")]
    public static void Run() => Run(Style.Shakehand);
    [MenuItem("Table Tennis/Look At Penhold")]
    public static void RunPenhold() => Run(Style.LeftPenhold);

    static void Run(Style style)
    {
        if (Application.isPlaying || EditorSceneManager.GetActiveScene().isDirty) { Debug.LogError("Look: stop playing and save the scene first"); return; }
        string dir = "Build-look", path = EditorSceneManager.GetActiveScene().path;
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var game = Object.FindFirstObjectByType<Game>();
        var both = new[] { game.near, style == Style.Shakehand ? game.farShakehand : game.farPenhold };
        game.farShakehand.gameObject.SetActive(style == Style.Shakehand); game.farPenhold.gameObject.SetActive(style == Style.LeftPenhold);
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None)) c.enabled = false;
        foreach (var t in Object.FindObjectsByType<TrailRenderer>(FindObjectsSortMode.None)) t.enabled = false;
        var said = new List<string>();
        var off = new Dictionary<string, List<float>>();
        var wanted = new List<(int at, int side, string what, Vector3 ball)>();
        var seen = new Dictionary<string, int>();
        float jump = 0, sunk = 0; var last = new Vector3[2]; string where = "";
        int jumpedAt = 0; var was = new string[2]; var quick = new List<string>(); var met = new bool[2]; var lead = new List<float>();
        var palm = both.Select(f => f.bones[(int)Figure.Bone.HandR]).ToArray();
        const int length = 60 * 240;
        Play(length, both, style, (match, at, events) =>
        {
            foreach (var e in events.Where(e => e.type == TableTennis.EventType.Hit))
            {
                var f = both[e.side]; var ball = Court.At(e.x, e.y, e.z);
                if (style == Style.LeftPenhold && e.side == 0) continue; // only the penhold player
                string what = e.serve ? "Serve" : (e.hand > 0 ? "FH " : "BH ") + e.shot + (e.lifted ? " lifted" : "") + (e.chopped ? " chopped" : "") + (e.floated ? " floated" : "");
                if (!off.ContainsKey(what)) off[what] = new List<float>();
                off[what].Add((f.Blade - ball).magnitude);
                seen[what] = seen.GetValueOrDefault(what) + 1;
                if (seen[what] == 2 && at > Before && at < length - After) wanted.Add((at, e.side, what, ball));
            }
            for (int i = 0; i < 2; i++)
            {
                float moved = (both[i].pelvis.position - last[i]).magnitude * 60;
                if (at > 5 && match.phase == Phase.Rally && moved > 6 && at != jumpedAt + 1) { quick.Add($"{moved:F1} m/s at {at} side {i}: {was[i]} -> {both[i].Now}"); } if (moved > 6) jumpedAt = at; jump = match.phase == Phase.Rally ? Mathf.Max(jump, moved) : jump; was[i] = both[i].Now;
                last[i] = both[i].pelvis.position;
                if (match.phase == Phase.Rally && match.players[i].meet is Meet q && match.clock >= q.from) { if (!met[i]) { met[i] = true; lead.Add((float)(q.at - match.clock)); } } else met[i] = false;
                sunk = Mathf.Min(sunk, both[i].bones[(int)Figure.Bone.ToeL].position.y - .02f, both[i].bones[(int)Figure.Bone.ToeR].position.y - .02f);
            }
        });
        foreach (var o in off.OrderBy(o => o.Key)) said.Add($"{o.Key}: {o.Value.Count} times, blade to ball {o.Value.Average() * 100:F1} cm on average, {o.Value.Max() * 100:F1} at most");
        lead.Sort(); said.Add($"time to get ready: {lead[lead.Count / 10]:F2} {lead[lead.Count / 2]:F2} {lead[lead.Count * 9 / 10]:F2} s");
        said.Add($"fastest hips {jump:F1} m/s at {where}; deepest toe {sunk:F3} m");

        var eye = new GameObject("Eye").AddComponent<Camera>(); eye.fieldOfView = 34;
        var film = new RenderTexture(300, 340, 24) { antiAliasing = 4 }; eye.targetTexture = film;
        var shot = new Texture2D(300, 340, TextureFormat.RGB24, false);
        var moments = new[] { -Before, -6, 0, 5, After };
        var poses = new List<string>();
        int end = wanted.Max(w => w.at) + After + 1;
        Play(end, both, style, (match, at, events) =>
        {
            foreach (var w in wanted)
            {
                int k = System.Array.IndexOf(moments, at - w.at);
                if (k < 0) continue;
                poses.Add($"{w.what} {moments[k]}: {both[w.side].Now}");
                game.ball.position = Court.At(match.ball.x, match.ball.y, match.ball.z);
                float s = w.side == 0 ? 1 : -1, k2 = both[w.side].leftPenhold ? -s : s; // from the side of the playing hand
                var centre = new Vector3(w.ball.x - .3f * k2, .9f, w.ball.z - .2f * s);
                eye.transform.position = centre + new Vector3(2.7f * k2, .9f, -2.6f * s); eye.transform.LookAt(centre);
                // The editor bends skins only once a frame, so what is photographed is a cast of this moment.
                var casts = new List<GameObject>();
                foreach (var skin in both.SelectMany(f => f.GetComponentsInChildren<SkinnedMeshRenderer>()))
                {
                    var mesh = new Mesh(); skin.BakeMesh(mesh, true);
                    var cast = new GameObject("Cast", typeof(MeshFilter), typeof(MeshRenderer)); cast.transform.SetParent(skin.transform, false);
                    cast.GetComponent<MeshFilter>().sharedMesh = mesh; cast.GetComponent<MeshRenderer>().sharedMaterials = skin.sharedMaterials; skin.enabled = false; casts.Add(cast);
                }
                eye.Render();
                foreach (var c in casts) { c.transform.parent.GetComponent<SkinnedMeshRenderer>().enabled = true; Object.DestroyImmediate(c.GetComponent<MeshFilter>().sharedMesh); Object.DestroyImmediate(c); }
                RenderTexture.active = film; shot.ReadPixels(new Rect(0, 0, 300, 340), 0, 0); RenderTexture.active = null;
                File.WriteAllBytes($"{dir}/{w.what.Replace(' ', '_')}-{k}.png", shot.EncodeToPNG());
            }
        });
        eye.targetTexture = null;
        EditorSceneManager.OpenScene(path);
        File.WriteAllLines(dir + "/done.txt", said.Concat(quick.Take(14)).Append(quick.Count + " quick moves").Concat(poses.Where(x => x.StartsWith("FH Drive") || x.StartsWith("FH Smash"))));
    }

    static void Play(int frames, Figure[] both, Style style, System.Action<Match, int, List<MatchEvent>> each)
    {
        var l = Level.Showcase; var random = Chance.Seeded(12);
        Match match = null; Cpu[] minds = null;
        for (int i = 0; i < frames; i++)
        {
            if (match == null || match.phase == Phase.Over)
            {
                match = new Match(random, new[] { l.speed, l.speed }, new[] { l.reaction, l.reaction }, 1, false, null, new[] { Style.Shakehand, style });
                minds = new[] { new Cpu(0, l, random), new Cpu(1, l, random) };
                for (int s = 0; s < 2; s++) both[s].Place(match.players[s]);
            }
            var events = match.Update(1 / 60.0, new[] { minds[0].Think(match, 1 / 60.0), minds[1].Think(match, 1 / 60.0) }).ToList();
            foreach (var e in events) if (e.type == TableTennis.EventType.Hit) both[e.side].Hit(e, Court.At(e.x, e.y, e.z));
            foreach (var f in both) f.Follow(match, 1 / 60f, Shot.None);
            each(match, i, events);
        }
    }
}
