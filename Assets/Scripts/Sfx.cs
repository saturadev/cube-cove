using UnityEngine;

namespace Cove
{
    /// Every sound effect is synthesised at start: no audio files except the music track.
    public class Sfx : MonoBehaviour
    {
        const int Rate = 44100;
        AudioClip chop, crack, pop, place, wave, splash, held, fail, start, tick, denied, crumble, fell;
        AudioSource[] pool;
        AudioSource musicSrc;
        int next;
        float lastPop, lastPlace, lastSplash;

        public void Init(AudioClip music)
        {
            chop = Make("chop", 0.25f, Chop);
            crack = Make("crack", 0.3f, Crack);
            pop = Make("pop", 0.12f, t => Mathf.Sin(2 * Mathf.PI * (700f * t + 5200f * t * t)) * Env(t, 0.002f, 0.04f) * 0.45f);
            place = Make("place", 0.18f, Place);
            wave = Make("wave", 2.6f, WaveS);
            splash = Make("splash", 0.5f, t => LpNoise(t, 0.5f * Mathf.Exp(-t * 5f) + 0.05f) * Env(t, 0.01f, 0.18f) * 1.2f);
            held = Make("held", 1.3f, Held);
            fail = Make("fail", 1.1f, Fail);
            start = Make("start", 0.5f, StartJ);
            tick = Make("tick", 0.08f, t => Mathf.Sin(2 * Mathf.PI * 1800f * t) * Env(t, 0.001f, 0.025f) * 0.4f);
            denied = Make("denied", 0.25f, t => Sq(2 * Mathf.PI * 140f * t) * Env(t, 0.002f, 0.08f) * 0.18f);
            crumble = Make("crumble", 0.45f, t => (LpNoise(t, 0.35f) * 1.3f + (Hash(t * 5f) > 0.93f ? 0.4f : 0f)) * Env(t, 0.003f, 0.15f));
            fell = Make("fell", 0.7f, t => (Mathf.Sin(2 * Mathf.PI * 90f * (1f + Mathf.Exp(-t * 8f)) * t) * 0.6f + LpNoise(t, 0.2f) * 0.8f) * Env(t, 0.005f, 0.25f));
            pool = new AudioSource[20];
            for (int i = 0; i < pool.Length; i++) { pool[i] = gameObject.AddComponent<AudioSource>(); pool[i].playOnAwake = false; }
            musicSrc = gameObject.AddComponent<AudioSource>();
            musicSrc.clip = music; musicSrc.loop = true; musicSrc.volume = 0.38f; musicSrc.playOnAwake = false;
        }

        public void Music(bool on)
        {
            if (musicSrc == null || musicSrc.clip == null) return;
            if (on && !musicSrc.isPlaying) musicSrc.Play(); else if (!on) musicSrc.Stop();
        }

        void Play(AudioClip c, float vol, float pitch)
        {
            var s = pool[next]; next = (next + 1) % pool.Length;
            s.clip = c; s.volume = vol; s.pitch = pitch; s.Play();
        }

        public void Chop(bool stone) { if (stone) Play(crack, 0.6f, Random.Range(0.9f, 1.15f)); else Play(chop, 0.7f, Random.Range(0.9f, 1.15f)); }
        public void Pop(int n) { if (Game.clock - lastPop < 0.04f) return; lastPop = Game.clock; Play(pop, 0.35f, 1f + Mathf.Min(n, 16) * 0.05f); }
        public void Place(int combo) { if (Game.clock - lastPlace < 0.03f) return; lastPlace = Game.clock; Play(place, 0.55f, 0.9f + Mathf.Min(combo, 14) * 0.06f); }
        public void Wave() => Play(wave, 0.75f, Random.Range(0.95f, 1.05f));
        public void Splash() { if (Game.clock - lastSplash < 0.06f) return; lastSplash = Game.clock; Play(splash, 0.4f, Random.Range(0.9f, 1.3f)); }
        public void Held() => Play(held, 0.7f, 1f);
        public void Fail() => Play(fail, 0.65f, 1f);
        public void StartJingle() => Play(start, 0.6f, 1f);
        public void Tick(bool last) => Play(tick, last ? 0.5f : 0.3f, last ? 1.5f : 1f);
        public void Denied() => Play(denied, 0.5f, 1f);
        public void Crumble() => Play(crumble, 0.6f, Random.Range(0.9f, 1.1f));
        public void Fell() => Play(fell, 0.55f, Random.Range(0.9f, 1.1f));

        delegate float WaveFn(float t);
        static AudioClip Make(string name, float seconds, WaveFn w)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            lp = 0f;
            for (int i = 0; i < n; i++) d[i] = Mathf.Clamp(w(i / (float)Rate), -1f, 1f);
            var c = AudioClip.Create(name, n, 1, Rate, false);
            c.SetData(d, 0);
            return c;
        }

        static float Env(float t, float a, float r) => t < a ? t / a : Mathf.Exp(-(t - a) / r * 3f);
        static float Sq(float ph) => Mathf.Sin(ph) > 0 ? 1f : -1f;
        static float Tri(float ph) { float x = ph / (2 * Mathf.PI); x -= Mathf.Floor(x); return 4f * Mathf.Abs(x - 0.5f) - 1f; }
        static float Hash(float t) { float x = Mathf.Sin(t * 12345.678f) * 43758.5453f; return x - Mathf.Floor(x); }
        static float lp;
        static float LpNoise(float t, float k) { lp += ((Hash(t) - 0.5f) * 2f - lp) * k; return lp; }


        static float Chop(float t)
        {
            float f = 210f * (1f + 1.2f * Mathf.Exp(-t * 40f));
            float body = Mathf.Sin(2 * Mathf.PI * f * t) * Env(t, 0.001f, 0.06f) * 0.8f;
            float knock = (Mathf.Sin(2 * Mathf.PI * 820f * t) * 0.3f + Mathf.Sin(2 * Mathf.PI * 1330f * t) * 0.15f) * Env(t, 0.0005f, 0.025f);
            float n = (Hash(t) - 0.5f) * Env(t, 0.0005f, 0.02f) * 0.8f;
            return body + knock + n;
        }

        static float Crack(float t)
        {
            float s = Mathf.Sin(2 * Mathf.PI * 1900f * t) * 0.25f + Mathf.Sin(2 * Mathf.PI * 2870f * t) * 0.15f;
            float n = (Hash(t * 2f) - 0.5f) * 1.4f;
            float thud = Mathf.Sin(2 * Mathf.PI * 120f * t) * 0.5f;
            return (s + n) * Env(t, 0.0005f, 0.03f) + thud * Env(t, 0.001f, 0.07f);
        }

        static float Place(float t)
        {
            float f = 330f * (1f + 0.6f * Mathf.Exp(-t * 50f));
            return (Mathf.Sin(2 * Mathf.PI * f * t) * 0.7f + Tri(2 * Mathf.PI * f * 2f * t) * 0.15f) * Env(t, 0.001f, 0.05f) + (Hash(t) - 0.5f) * Env(t, 0.0005f, 0.012f) * 0.5f;
        }

        static float WaveS(float t)
        {
            float sw = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.6f));
            float crash = Mathf.Exp(-Mathf.Abs(t - 1.5f) * 5f);
            float k = 0.04f + 0.25f * crash;
            return LpNoise(t, k) * (sw * 0.9f + crash * 0.8f);
        }

        static float Held(float t)
        {
            float[] n = { 523.25f, 659.25f, 783.99f, 1046.5f, 783.99f, 1046.5f };
            float[] st = { 0f, 0.1f, 0.2f, 0.3f, 0.5f, 0.62f };
            float s = 0;
            for (int i = 0; i < n.Length; i++)
            {
                if (t < st[i]) continue; float u = t - st[i];
                float ph = 2 * Mathf.PI * n[i] * u;
                s += (Sq(ph) * 0.1f + Tri(ph) * 0.3f) * Env(u, 0.004f, i == n.Length - 1 ? 0.55f : 0.12f);
            }
            return s * 0.6f;
        }

        static float Fail(float t)
        {
            float[] n = { 392f, 349.2f, 311.1f, 233.1f };
            float s = 0;
            for (int i = 0; i < 4; i++) { float st = i * 0.17f; if (t < st) continue; float u = t - st; s += Tri(2 * Mathf.PI * n[i] * u) * Env(u, 0.004f, i == 3 ? 0.5f : 0.13f) * 0.35f; }
            return s;
        }

        static float StartJ(float t)
        {
            float[] n = { 392f, 587.3f, 784f };
            float s = 0;
            for (int i = 0; i < 3; i++) { float st = i * 0.1f; if (t < st) continue; float u = t - st; s += Tri(2 * Mathf.PI * n[i] * u) * Env(u, 0.004f, 0.2f) * 0.35f; }
            return s;
        }
    }
}
