using System;
using UnityEngine;
using Random = System.Random;

namespace TableTennis
{
    /// <summary>All sounds are worked out from a few tones and some noise, as in src/main.js. No recordings.</summary>
    public sealed class Sounds : MonoBehaviour
    {
        const int Rate = 44100;
        readonly Random random = new Random(7);
        AudioClip[] racket, smash, table, net, up, down;
        AudioClip bell, clap, hall;
        AudioSource[] voices;
        int next;

        struct Tone { public float pitch, level, fade; public Tone(float p, float l, float f) { pitch = p; level = l; fade = f; } }

        void Awake()
        {
            racket = Three(() => Knock(.25f, 0, new Tone(2650, 1, .0055f), new Tone(1320, .55f, .008f), new Tone(3900, .25f, .003f)));
            smash = Three(() => Knock(0, 2, new Tone(7300, 1, .0034f), new Tone(5600, 1, .004f), new Tone(2450, .3f, .005f), new Tone(1250, .18f, .008f), new Tone(380, .26f, .016f)));
            table = Three(() => Knock(.12f, 0, new Tone(1180, 1, .007f), new Tone(2360, .3f, .004f), new Tone(790, .3f, .009f)));
            net = Three(() => Knock(.1f, 0, new Tone(310, 1, .014f), new Tone(520, .5f, .009f)));
            up = Three(() => Brush(2300, 4300, .004f, .019f));
            down = Three(() => Brush(2100, 1100, .009f, .036f));
            bell = Clip("bell", .45f, t => (Mathf.Sin(6.2832f * t) + .28f * Mathf.Sin(12.566f * t)), 660, .11f);
            clap = Clap();
            hall = Murmur();
            voices = new AudioSource[10];
            for (int i = 0; i < voices.Length; i++)
            {
                var o = new GameObject("Voice " + i);
                o.transform.SetParent(transform);
                voices[i] = o.AddComponent<AudioSource>();
                voices[i].playOnAwake = false;
                o.AddComponent<AudioLowPassFilter>();
                o.AddComponent<AudioReverbFilter>().reverbPreset = AudioReverbPreset.Room;
            }
            var bed = gameObject.AddComponent<AudioSource>();
            bed.clip = hall; bed.loop = true; bed.volume = .05f; bed.Play();
        }

        AudioClip[] Three(Func<float[]> make)
        {
            var clips = new AudioClip[3];
            for (int i = 0; i < 3; i++) clips[i] = Make("knock", make());
            return clips;
        }

        static AudioClip Make(string name, float[] wave)
        {
            float peak = 1e-5f;
            foreach (float v in wave) peak = Mathf.Max(peak, Mathf.Abs(v));
            for (int i = 0; i < wave.Length; i++) wave[i] /= peak;
            var clip = AudioClip.Create(name, wave.Length, 1, Rate, false);
            clip.SetData(wave, 0);
            return clip;
        }

        float Noise() => (float)random.NextDouble() * 2 - 1;

        float[] Knock(float tick, float crack, params Tone[] tones)
        {
            var wave = new float[(int)(Rate * .09f)];
            float soft = 0;
            for (int i = 0; i < wave.Length; i++)
            {
                float t = i / (float)Rate;
                soft += (Noise() - soft) * .5f;
                float v = soft * tick * Mathf.Exp(-t / .0012f);
                foreach (var tone in tones) v += tone.level * Mathf.Sin(6.28319f * tone.pitch * t) * Mathf.Exp(-t / tone.fade);
                float Burst(float from) => t < from ? 0 : Mathf.Exp(-(t - from) / .0024f);
                if (crack > 0) v += Noise() * crack * (Burst(0) + .6f * Burst(.0045f) + .35f * Burst(.01f));
                wave[i] = v * Mathf.Min(1, t / .0004f) * Mathf.Min(1, (wave.Length - i) / (Rate * .01f));
            }
            return wave;
        }

        float[] Brush(float from, float to, float rise, float fall)
        {
            var wave = new float[(int)(Rate * (rise + fall * 5))];
            float low = 0, band = 0, grain = 0;
            for (int i = 0; i < wave.Length; i++)
            {
                float t = i / (float)Rate;
                float f = 2 * Mathf.Sin(Mathf.PI * Mathf.Lerp(from, to, t / (rise + fall * 1.5f)) / Rate);
                low += f * band;
                band += f * (Noise() - low - .55f * band);
                float swell = t < rise ? Mathf.Sin(Mathf.PI / 2 * t / rise) : Mathf.Exp(-(t - rise) / fall);
                grain += (Noise() * 6 - grain) * .05f;
                wave[i] = band * swell * Mathf.Max(.25f, 1 + .7f * grain) * Mathf.Min(1, (wave.Length - i) / (Rate * .005f));
            }
            return wave;
        }

        static AudioClip Clip(string name, float length, Func<float, float> shape, float pitch, float fade)
        {
            var wave = new float[(int)(Rate * length)];
            for (int i = 0; i < wave.Length; i++)
            {
                float t = i / (float)Rate;
                wave[i] = shape(t * pitch) * Mathf.Exp(-t / fade) * Mathf.Min(1, t / .006f) * Mathf.Min(1, (wave.Length - i) / (Rate * .02f));
            }
            return Make(name, wave);
        }

        AudioClip Clap()
        {
            var wave = new float[(int)(Rate * 2.2f)];
            for (int n = 0; n < 420; n++)
            {
                float when = (float)(random.NextDouble() * random.NextDouble()) * 1.8f;
                float pitch = 700 + (float)random.NextDouble() * 1100, level = .2f + (float)random.NextDouble() * .8f;
                int start = (int)(when * Rate);
                float low = 0, band = 0, f = 2 * Mathf.Sin(Mathf.PI * pitch / Rate);
                for (int i = 0; i < 1100 && start + i < wave.Length; i++)
                {
                    low += f * band;
                    band += f * (Noise() - low - .7f * band);
                    wave[start + i] += band * level * Mathf.Exp(-i / 180f);
                }
            }
            for (int i = 0; i < wave.Length; i++) wave[i] *= Mathf.Min(1, (wave.Length - i) / (Rate * .5f));
            return Make("clap", wave);
        }

        AudioClip Murmur()
        {
            var wave = new float[Rate * 4];
            float a = 0, b = 0;
            for (int i = 0; i < wave.Length; i++) { a += (Noise() - a) * .03f; b += (a - b) * .06f; wave[i] = b; }
            int fade = Rate / 2; // so that the loop has no seam
            for (int i = 0; i < fade; i++) wave[i] = Mathf.Lerp(wave[wave.Length - fade + i], wave[i], i / (float)fade);
            Array.Resize(ref wave, wave.Length - fade);
            return Make("hall", wave);
        }

        void Play(AudioClip clip, float volume, float x = 0, float bright = 1, float pitch = 1, float delay = 0)
        {
            var v = voices[next = (next + 1) % voices.Length];
            v.clip = clip;
            v.volume = Mathf.Clamp01(volume);
            v.panStereo = Mathf.Clamp(x, -.8f, .8f);
            v.pitch = pitch * UnityEngine.Random.Range(.97f, 1.03f);
            v.GetComponent<AudioLowPassFilter>().cutoffFrequency = 1400 + 9500 * bright;
            v.PlayDelayed(delay);
        }

        AudioClip Pick(AudioClip[] clips) => clips[UnityEngine.Random.Range(0, 3)];

        public void Hit(MatchEvent e, Vector3 at)
        {
            float x = at.x * .5f, far = e.side == 0 ? 1 : .7f;
            bool clean = e.timing == "perfect";
            bool poor = e.timing == "early" || e.timing == "late" || e.timing == "stretch";
            float bright = poor ? .25f : clean ? 1 : .7f;
            if (e.shot == Shot.Smash && !e.serve) { Play(Pick(smash), .95f * far, x, 1); Play(Pick(racket), .6f * far, x, 1); return; }
            bool spins = e.shot == Shot.Drive || e.shot == Shot.Side || e.shot == Shot.Cut || e.shot == Shot.Flick || e.serve && e.shot == Shot.Lob;
            Play(Pick(racket), (spins ? .34f : .5f) * far * (.7f + .5f * (float)e.power), x, bright);
            if (spins) Play(Pick(e.shot == Shot.Cut ? down : up), .42f * far * (float)e.power, x, bright);
        }

        public void Bounce(Vector3 at) => Play(Pick(table), at.z < 0 ? .55f : .4f, at.x * .5f);
        public void Net() => Play(Pick(net), .5f);
        public void Point(bool mine) { Play(bell, .16f, 0, 1, 1, .15f); Play(bell, .16f, 0, 1, mine ? 1.5f : .75f, .27f); }
        public void Applause(float volume) => Play(clap, volume);
        public void Win() { for (int i = 0; i < 4; i++) Play(bell, .2f, 0, 1, new[] { .79f, 1, 1.19f, 1.59f }[i], i * .13f); }
    }
}
