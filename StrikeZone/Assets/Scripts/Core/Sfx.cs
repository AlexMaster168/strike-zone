using System.Collections.Generic;
using UnityEngine;

/// <summary>Процедурно синтезированные звуки + пул 3D-источников.</summary>
public static class Sfx
{
    const int SR = 44100;
    static readonly Dictionary<string, AudioClip> C = new Dictionary<string, AudioClip>();
    static AudioSource[] src;
    static int si;
    static AudioSource ui;
    public static float volume = 0.8f;
    static System.Random rng = new System.Random(7);

    static float N() => (float)(rng.NextDouble() * 2 - 1);

    public static void Init(Transform host)
    {
        if (src != null) return;
        src = new AudioSource[40];
        for (int i = 0; i < src.Length; i++)
        {
            var go = new GameObject("sfx" + i);
            go.transform.SetParent(host);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 2f;
            a.maxDistance = 100f;
            a.dopplerLevel = 0;
            a.spread = 60;
            src[i] = a;
        }
        ui = host.gameObject.AddComponent<AudioSource>();
        ui.spatialBlend = 0;
        ui.playOnAwake = false;

        //       имя        длит  срез   бас   ампБас  щелчок
        Shot("pistol", 0.22f, 5500, 160, 0.55f, 0.6f);
        Shot("deagle", 0.38f, 4200, 95, 0.95f, 0.9f);
        Shot("smg", 0.16f, 6500, 170, 0.45f, 0.5f);
        Shot("rifle", 0.28f, 5000, 115, 0.8f, 0.8f);
        Shot("ak", 0.32f, 4200, 100, 0.9f, 0.9f);
        Shot("sniper", 0.55f, 3800, 80, 1f, 1f);
        Shot("awm", 0.8f, 3200, 62, 1.1f, 1f);
        Shot("shotgun", 0.45f, 3300, 78, 1f, 0.9f);
        Shot("lmg", 0.27f, 4600, 105, 0.85f, 0.8f);

        Noise("knife", 0.16f, t => Mathf.Sin(t / 0.16f * Mathf.PI) * 0.5f, 3000, 8000);
        Clicks("reload", new[] { 0f, 0.35f, 0.75f }, 0.9f);
        Clicks("empty", new[] { 0f }, 0.15f);
        Clicks("scope", new[] { 0f }, 0.1f);
        Clicks("pickup", new[] { 0f, 0.08f }, 0.2f);
        Clicks("bounce", new[] { 0f }, 0.08f);
        Tone("hit", 0.08f, t => Mathf.Sin(2 * Mathf.PI * 1900 * t) * Mathf.Exp(-t * 60) * 0.6f);
        Tone("headshot", 0.4f, t => (Mathf.Sin(2 * Mathf.PI * 1550 * t) * 0.6f + Mathf.Sin(2 * Mathf.PI * 3100 * t) * 0.25f) * Mathf.Exp(-t * 9));
        Tone("kill", 0.25f, t => Mathf.Sin(2 * Mathf.PI * (t < 0.1f ? 880 : 1320) * t) * Mathf.Exp(-t * 10) * 0.5f);
        Tone("buy", 0.18f, t => Mathf.Sin(2 * Mathf.PI * (t < 0.07f ? 700 : 1050) * t) * 0.45f * Mathf.Exp(-t * 8));
        Tone("go", 0.5f, t => Mathf.Sin(2 * Mathf.PI * 660 * t) * 0.4f * (t < 0.15f || (t > 0.25f && t < 0.45f) ? 1 : 0));
        Tone("win", 0.9f, t => Arp(t, new[] { 523f, 659f, 784f, 1046f }, 0.18f));
        Tone("lose", 0.9f, t => Arp(t, new[] { 523f, 466f, 392f, 330f }, 0.2f));
        Tone("flesh", 0.12f, t => LP(t) * Mathf.Exp(-t * 35) * 0.9f);
        Tone("death", 0.5f, t => (LP(t) * 0.6f + Mathf.Sin(2 * Mathf.PI * (180 - t * 120) * t) * 0.4f) * Mathf.Exp(-t * 7));
        Tone("step", 0.09f, t => LP(t) * Mathf.Exp(-t * 45) * 0.8f);
        Tone("explode", 1.8f, t =>
        {
            float n = LP(t);
            return (n * 1.2f * Mathf.Exp(-t * 2.2f) + Mathf.Sin(2 * Mathf.PI * (60 - t * 20) * t) * Mathf.Exp(-t * 4) * 0.9f + (t < 0.02f ? N() : 0));
        });
        Tone("flashbang", 1.4f, t => (t < 0.05f ? N() : 0) + Mathf.Sin(2 * Mathf.PI * 3400 * t) * 0.25f * Mathf.Exp(-t * 2.5f) + LP(t) * Mathf.Exp(-t * 6));
        Noise("smoke", 1.6f, t => Mathf.Min(1, t * 8) * Mathf.Exp(-t * 1.6f) * 0.5f, 2500, 9000);
        Noise("glass", 0.4f, t => Mathf.Exp(-t * 12) * 0.8f, 4000, 12000);
        Tone("fire", 2f, t => { float n = LP(t) * 0.25f; if (rng.NextDouble() < 0.0015) n += N() * 0.9f; return n * (0.7f + 0.3f * Mathf.Sin(t * 7)); });
        Tone("throw", 0.2f, t => N() * Mathf.Sin(t / 0.2f * Mathf.PI) * 0.25f);
        Tone("beep", 0.12f, t => Mathf.Sin(2 * Mathf.PI * 1000 * t) * 0.4f);
    }

    static float lpState;
    static float LP(float t) { lpState += (N() - lpState) * 0.08f; return lpState * 3f; }

    static float Arp(float t, float[] notes, float step)
    {
        int i = Mathf.Min((int)(t / step), notes.Length - 1);
        float lt = t - i * step;
        return Mathf.Sin(2 * Mathf.PI * notes[i] * t) * 0.35f * Mathf.Exp(-lt * 4);
    }

    static AudioClip Make(string n, float[] d)
    {
        var c = AudioClip.Create(n, d.Length, 1, SR, false);
        c.SetData(d, 0);
        C[n] = c;
        return c;
    }

    static void Shot(string n, float dur, float cutoff, float thumpF, float thumpAmp, float crack)
    {
        var d = new float[(int)(dur * SR)];
        float lp = 0, lp2 = 0, ph = 0;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)SR;
            float env = Mathf.Exp(-t * (5.5f / dur));
            float c = Mathf.Lerp(cutoff, 250f, Mathf.Clamp01(t / dur));
            float a = 1 - Mathf.Exp(-2 * Mathf.PI * c / SR);
            lp += (N() - lp) * a;
            lp2 += (lp - lp2) * a;
            float noise = lp2 * env * 2.2f;
            float cr = t < 0.01f ? N() * crack * (1 - t / 0.01f) : 0;
            float f = thumpF * Mathf.Exp(-t * 14f) + 35f;
            ph += 2 * Mathf.PI * f / SR;
            float th = Mathf.Sin(ph) * thumpAmp * Mathf.Exp(-t * 18f);
            // хвост-эхо
            float tail = t > 0.06f ? lp * 0.15f * Mathf.Exp(-(t - 0.06f) * 6f) : 0;
            d[i] = Mathf.Clamp(noise + cr + th + tail, -1, 1) * 0.85f;
        }
        Make(n, d);
    }

    static void Tone(string n, float dur, System.Func<float, float> f)
    {
        var d = new float[(int)(dur * SR)];
        for (int i = 0; i < d.Length; i++) d[i] = Mathf.Clamp(f(i / (float)SR), -1, 1);
        Make(n, d);
    }

    static void Noise(string n, float dur, System.Func<float, float> env, float lo, float hi)
    {
        var d = new float[(int)(dur * SR)];
        float l1 = 0, l2 = 0;
        float a1 = 1 - Mathf.Exp(-2 * Mathf.PI * hi / SR), a2 = 1 - Mathf.Exp(-2 * Mathf.PI * lo / SR);
        for (int i = 0; i < d.Length; i++)
        {
            float x = N();
            l1 += (x - l1) * a1;   // lowpass hi
            l2 += (l1 - l2) * a2;  // lowpass lo
            d[i] = (l1 - l2) * env(i / (float)SR) * 2.2f;
        }
        Make(n, d);
    }

    static void Clicks(string n, float[] at, float dur)
    {
        var d = new float[(int)(dur * SR)];
        foreach (var s in at)
        {
            int st = (int)(s * SR);
            for (int i = 0; i < 1500 && st + i < d.Length; i++)
            {
                float t = i / (float)SR;
                d[st + i] += (N() * 0.6f + Mathf.Sin(2 * Mathf.PI * 2600 * t) * 0.5f) * Mathf.Exp(-t * 180);
            }
        }
        Make(n, d);
    }

    public static AudioClip Clip(string n) => C.TryGetValue(n, out var c) ? c : null;

    public static void Play(string n, Vector3 pos, float vol = 1f, float pitchVar = 0.05f, float maxDist = 100f)
    {
        if (src == null || !C.TryGetValue(n, out var clip)) return;
        var a = src[si++ % src.Length];
        a.transform.position = pos;
        a.clip = clip;
        a.volume = Mathf.Clamp01(vol * volume);
        a.pitch = 1f + Random.Range(-pitchVar, pitchVar);
        a.maxDistance = maxDist;
        a.Play();
    }

    public static void Play2D(string n, float vol = 1f, float pitch = 1f)
    {
        if (ui == null || !C.TryGetValue(n, out var clip)) return;
        ui.pitch = pitch;
        ui.PlayOneShot(clip, Mathf.Clamp01(vol * volume));
    }
}
