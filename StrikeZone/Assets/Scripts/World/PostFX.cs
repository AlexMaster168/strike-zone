using UnityEngine;

/// <summary>Параметры цветокора для темы карты.</summary>
public struct PostParams
{
    public float exposure, sat, contrast, bloom, threshold, vignette, ca, grain;
    public Color tint, shadows;

    public static PostParams For(int theme)
    {
        switch (theme)
        {
            case 1: return new PostParams { exposure = 1.05f, sat = 0.95f, contrast = 1.12f, bloom = 0.5f, threshold = 1.0f, vignette = 1.0f, ca = 0.0015f, grain = 0.008f, tint = new Color(1.04f, 1.0f, 0.95f), shadows = new Color(0.85f, 0.98f, 1.08f) };
            case 2: return new PostParams { exposure = 1.05f, sat = 1.05f, contrast = 1.08f, bloom = 0.6f, threshold = 1.05f, vignette = 0.8f, ca = 0.0015f, grain = 0.008f, tint = new Color(0.98f, 1.0f, 1.06f), shadows = new Color(0.85f, 0.95f, 1.15f) };
            case 3: return new PostParams { exposure = 1.1f, sat = 1.18f, contrast = 1.12f, bloom = 0.7f, threshold = 0.95f, vignette = 1.1f, ca = 0.0015f, grain = 0.008f, tint = new Color(1.1f, 0.98f, 0.88f), shadows = new Color(0.82f, 0.95f, 1.12f) };
            default: return new PostParams { exposure = 0.95f, sat = 1.15f, contrast = 1.18f, bloom = 0.45f, threshold = 1.0f, vignette = 0.9f, ca = 0.0015f, grain = 0.008f, tint = new Color(1.08f, 1.0f, 0.88f), shadows = new Color(0.88f, 0.95f, 1.1f) };
        }
    }
}

/// <summary>
/// Итоговая камера: основная и вьюмодель рендерят в общий HDR-буфер, тут он проходит через
/// bloom + ACES + цветокор + виньетку и выводится на экран. Плюс атмосферные частицы (пыль/снег).
/// </summary>
public class PostFX : MonoBehaviour
{
    public static PostParams P = PostParams.For(0);
    GameManager gm;
    Material mat;
    RenderTexture rt;
    readonly RenderTexture[] mips = new RenderTexture[6];
    ParticleSystem atmos;
    int atmosTheme = -1;

    public void Init(GameManager g)
    {
        gm = g;
        var sh = Resources.Load<Shader>("Shaders/StrikePost");
        if (sh == null) sh = Shader.Find("Hidden/StrikePost");
        if (sh != null && sh.isSupported) mat = new Material(sh);
        else Debug.LogWarning("PostFX shader missing — рендер без пост-обработки");
    }

    void EnsureRT()
    {
        int w = Mathf.Max(64, Screen.width), h = Mathf.Max(64, Screen.height);
        if (rt != null && rt.width == w && rt.height == h) return;
        if (rt != null) { gm.cam.targetTexture = null; gm.vmCam.targetTexture = null; rt.Release(); Destroy(rt); }
        rt = new RenderTexture(w, h, 24, RenderTextureFormat.DefaultHDR) { antiAliasing = 4, name = "SceneHDR" };
        rt.Create();
        gm.cam.allowHDR = true;
        gm.cam.allowMSAA = true;
        gm.cam.targetTexture = rt;
        gm.vmCam.targetTexture = rt;
    }

    void LateUpdate()
    {
        if (mat == null) return;
        EnsureRT();
        UpdateAtmos();
    }

    void OnRenderImage(RenderTexture src, RenderTexture dst)
    {
        if (mat == null || rt == null) { Graphics.Blit(src, dst); return; }
        var p = P;
        int w = rt.width / 2, h = rt.height / 2;
        int n = 0;
        for (int i = 0; i < mips.Length && w >= 8 && h >= 8; i++, n++)
        {
            mips[i] = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.DefaultHDR);
            mips[i].filterMode = FilterMode.Bilinear;
            w /= 2; h /= 2;
        }
        mat.SetFloat("_Threshold", p.threshold);
        Graphics.Blit(rt, mips[0], mat, 0);
        for (int i = 1; i < n; i++) Graphics.Blit(mips[i - 1], mips[i], mat, 1);
        for (int i = n - 2; i >= 0; i--) Graphics.Blit(mips[i + 1], mips[i], mat, 2);

        float flash = 0;
        var v = gm.ViewChar;
        if (v != null && v.alive && v.flashT > 0) flash = Mathf.Clamp01(v.flashT / 1.2f);
        mat.SetTexture("_BloomTex", mips[0]);
        mat.SetFloat("_BloomInt", p.bloom);
        mat.SetFloat("_Exposure", p.exposure);
        mat.SetFloat("_Sat", p.sat);
        mat.SetFloat("_Contrast", p.contrast);
        mat.SetFloat("_Vignette", p.vignette + (v != null && v.alive && v.hp < 30 ? 0.8f : 0));
        mat.SetFloat("_CA", p.ca + gm.shake * 0.01f);
        mat.SetFloat("_Grain", p.grain);
        mat.SetFloat("_TimeX", Time.time % 100f);
        mat.SetFloat("_Flash", flash);
        mat.SetColor("_Tint", p.tint);
        mat.SetColor("_Shadows", v != null && v.alive && v.hp < 30 ? new Color(1.2f, 0.6f, 0.6f) : p.shadows);
        Graphics.Blit(rt, dst, mat, 3);
        for (int i = 0; i < n; i++) { RenderTexture.ReleaseTemporary(mips[i]); mips[i] = null; }
    }

    // ================== ПЫЛЬ / СНЕГ ==================
    void UpdateAtmos()
    {
        int theme = MapBuilder.cur != null ? MapBuilder.cur.theme : 0;
        if (theme != atmosTheme)
        {
            atmosTheme = theme;
            if (atmos) Destroy(atmos.gameObject);
            atmos = MakeAtmos(theme);
        }
        if (atmos) atmos.transform.position = gm.cam.transform.position;
    }

    static ParticleSystem MakeAtmos(int theme)
    {
        bool snow = theme == 2;
        var go = new GameObject("Atmos");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = snow ? 7f : 9f;
        main.startSpeed = 0f;
        main.startSize = snow ? new ParticleSystem.MinMaxCurve(0.04f, 0.09f) : new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
        main.maxParticles = snow ? 1500 : 500;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        Color c = snow ? new Color(1f, 1f, 1f, 0.9f) : theme == 0 ? new Color(1f, 0.85f, 0.6f, 0.5f) : theme == 3 ? new Color(1f, 0.8f, 0.6f, 0.45f) : new Color(0.8f, 0.8f, 0.8f, 0.4f);
        main.startColor = c;
        var em = ps.emission;
        em.rateOverTime = snow ? 200f : 50f;
        var sh = ps.shape;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = snow ? new Vector3(40, 2, 40) : new Vector3(34, 10, 34);
        sh.position = snow ? new Vector3(0, 9, 0) : Vector3.zero;
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(snow ? 0.2f : -0.15f, snow ? 0.8f : 0.35f);
        vel.y = snow ? new ParticleSystem.MinMaxCurve(-1.8f, -1.1f) : new ParticleSystem.MinMaxCurve(-0.05f, 0.08f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = snow ? 0.4f : 0.25f;
        noise.frequency = 0.3f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                  new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(1, 0.8f), new GradientAlphaKey(0, 1) });
        col.color = g;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = snow ? Mats.Alpha(Color.white, Tex.Soft()) : Mats.Additive(Color.white, Tex.Soft());
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        ps.Play();
        return ps;
    }
}
