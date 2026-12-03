using UnityEngine;

/// <summary>Процедурный саундтрек: эмбиент для меню и драйвовый трек для боя. Синтез один раз при старте.</summary>
public class Music : MonoBehaviour
{
    const int SR = 32000;
    AudioSource menuSrc, battleSrc;
    public static float volume = 0.5f;
    GameManager gm;

    void Start()
    {
        gm = GameManager.I;
        menuSrc = MakeSrc(Build("menu", 84, new[] { 57, 53, 48, 55, 57, 53, 50, 52 }, false));
        battleSrc = MakeSrc(Build("battle", 124, new[] { 57, 57, 53, 53, 48, 48, 55, 52 }, true));
        menuSrc.Play();
        battleSrc.Play();
    }

    AudioSource MakeSrc(AudioClip c)
    {
        var a = gameObject.AddComponent<AudioSource>();
        a.clip = c; a.loop = true; a.spatialBlend = 0; a.volume = 0; a.playOnAwake = false;
        return a;
    }

    void Update()
    {
        bool menu = gm.phase == Phase.Menu || gm.phase == Phase.MatchOver;
        // в бою музыка тише во время активной перестрелки, громче в закупке
        float battleLvl = gm.phase == Phase.Freeze || gm.phase == Phase.End ? 0.75f : 0.4f;
        float k = 1 - Mathf.Exp(-Time.unscaledDeltaTime * 1.5f);
        menuSrc.volume = Mathf.Lerp(menuSrc.volume, menu ? volume * 0.8f : 0f, k);
        battleSrc.volume = Mathf.Lerp(battleSrc.volume, menu ? 0f : volume * battleLvl, k);
    }

    static float Mtof(float m) => 440f * Mathf.Pow(2f, (m - 69f) / 12f);
    static float Saw(float ph) => 2f * (ph - Mathf.Floor(ph)) - 1f;
    static float Sq(float ph) => (ph - Mathf.Floor(ph)) < 0.5f ? 1f : -1f;
    static float Tri(float ph) { float f = ph - Mathf.Floor(ph); return 4f * Mathf.Abs(f - 0.5f) - 1f; }

    /// <summary>roots — корни аккордов (MIDI), по одному на такт, минор если корень 57/52/50.</summary>
    static AudioClip Build(string name, float bpm, int[] roots, bool battle)
    {
        float beat = 60f / bpm;
        int bars = roots.Length;
        int n = Mathf.RoundToInt(bars * 4 * beat * SR);
        var d = new float[n];
        var rng = new System.Random(battle ? 11 : 5);
        float padLp = 0, bassLp = 0, noiseLp = 0, leadLp = 0;
        // мелодия поверх (ступени минорной пентатоники, относительно корня такта)
        int[] melody = battle
            ? new[] { 12, -1, 15, 12, 10, -1, 7, -1, 12, 15, 17, -1, 15, 12, 10, 7 }
            : new[] { 12, -1, -1, -1, 15, -1, 14, -1, 12, -1, -1, -1, 10, -1, 7, -1 };

        for (int i = 0; i < n; i++)
        {
            float t = i / (float)SR;
            float bp = t / beat;
            int bar = Mathf.Min((int)(bp / 4f), bars - 1);
            float inBeat = bp - Mathf.Floor(bp);
            int root = roots[bar];
            bool minor = root == 57 || root == 52 || root == 50;
            int third = minor ? 3 : 4;
            float s = 0;

            // ---- пэд (детюн пилы) ----
            float pad = 0;
            foreach (int iv in new[] { 0, third, 7, 12 })
            {
                float f = Mtof(root - 12 + iv);
                pad += Saw(f * t) + Saw(f * 1.006f * t + 0.3f);
            }
            float cut = battle ? 0.05f : 0.03f + 0.015f * Mathf.Sin(t * 0.4f);
            padLp += (pad - padLp) * cut;
            float barPos = (bp / 4f) - bar;
            float padEnv = battle ? 0.55f + 0.45f * Mathf.Exp(-inBeat * 3f) * (Mathf.Floor(bp * 2) % 2 == 0 ? 1 : 0.6f) : Mathf.Min(1, barPos * 4) * 0.9f + 0.1f;
            s += padLp * 0.06f * padEnv;

            // ---- бас ----
            float eighth = bp * 2f;
            float e8 = eighth - Mathf.Floor(eighth);
            int step8 = (int)eighth % 8;
            float bassNote = root - 24 + (battle && (step8 == 3 || step8 == 7) ? 12 : 0);
            float bf = Mtof(bassNote);
            float bass = battle ? Saw(bf * t) * 0.6f + Sq(bf * 0.5f * t) * 0.4f : Tri(bf * t);
            bassLp += (bass - bassLp) * (battle ? 0.06f : 0.04f);
            float bassEnv = battle ? Mathf.Exp(-e8 * 2.5f) : 0.6f + 0.4f * Mathf.Exp(-inBeat * 2f);
            s += bassLp * (battle ? 0.42f : 0.22f) * bassEnv;

            // ---- барабаны ----
            if (battle || bar >= 2)
            {
                float kv = battle ? 1f : 0.5f;
                // бочка: каждая доля (+ сбивка)
                float kt = inBeat * beat;
                float kick = Mathf.Sin(2 * Mathf.PI * (45f * kt + 60f * (1 - Mathf.Exp(-kt * 30f)) / 30f * 10f)) * Mathf.Exp(-kt * 9f);
                s += kick * 0.55f * kv;
                // снейр на 2 и 4
                int beatIdx = (int)bp % 4;
                float nz = (float)(rng.NextDouble() * 2 - 1);
                if (beatIdx == 1 || beatIdx == 3)
                {
                    noiseLp += (nz - noiseLp) * 0.5f;
                    s += (noiseLp * 0.5f + Mathf.Sin(2 * Mathf.PI * 190 * kt) * 0.3f) * Mathf.Exp(-kt * (battle ? 14f : 20f)) * 0.5f * kv;
                }
                // хэты 16-ми
                if (battle)
                {
                    float sx = bp * 4f; float e16 = sx - Mathf.Floor(sx);
                    float hat = (nz - noiseLp * 0.9f) * Mathf.Exp(-e16 * beat / 4f * 120f) * ((int)sx % 2 == 0 ? 0.16f : 0.08f);
                    s += hat;
                }
            }

            // ---- лид / арпеджио ----
            float six = bp * (battle ? 4f : 2f);
            int st = (int)six % 16;
            float e = six - Mathf.Floor(six);
            if (battle)
            {
                int[] arp = { 0, 7, 12, third + 12, 7, 12, 19, 12 };
                float af = Mtof(root + arp[st % 8]);
                float a = Sq(af * t) * 0.5f + Saw(af * t) * 0.5f;
                leadLp += (a - leadLp) * 0.12f;
                s += leadLp * 0.07f * Mathf.Exp(-e * 4f) * (bar % 4 >= 2 ? 1f : 0.55f);
            }
            int mn = melody[st];
            if (mn >= 0 && (!battle || bar % 2 == 1))
            {
                float mf = Mtof(root + mn);
                float vib = 1 + 0.004f * Mathf.Sin(t * 30f);
                float lead = Tri(mf * vib * t) * 0.7f + Sq(mf * t) * 0.15f;
                s += lead * (battle ? 0.06f : 0.08f) * Mathf.Exp(-e * (battle ? 2.5f : 1.2f));
            }

            d[i] = s;
        }
        // нормализация + мягкий лимитер + стыковка концов
        float max = 0.0001f;
        for (int i = 0; i < n; i++) max = Mathf.Max(max, Mathf.Abs(d[i]));
        int fade = SR / 50;
        for (int i = 0; i < n; i++)
        {
            float v = d[i] / max * 1.3f;
            v = v / (1 + Mathf.Abs(v)) * 1.25f;
            if (i < fade) v *= i / (float)fade;
            if (i > n - fade) v *= (n - i) / (float)fade;
            d[i] = v * 0.8f;
        }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }
}
