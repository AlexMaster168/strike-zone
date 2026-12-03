using UnityEngine;

/// <summary>Процедурные модели оружия. Смотрят в +Z, рукоять в начале координат. Есть дочерний "Muzzle".</summary>
public static class GunModel
{
    public static GameObject Build(WeaponDef d, int layer, SkinDef skin = null)
    {
        var g = new GameObject(d.id);
        var t = g.transform;
        var body = Mats.Std(d.tint, null, 0.35f, 0.3f);
        var dark = Mats.Std(new Color(0.08f, 0.08f, 0.09f), null, 0.3f, 0.2f);
        var wood = Mats.Std(new Color(0.45f, 0.26f, 0.12f), null, 0.25f);
        var steel = Mats.Std(new Color(0.7f, 0.72f, 0.75f), null, 0.7f, 0.6f);
        var glass = Mats.Std(new Color(0.2f, 0.45f, 0.6f), null, 0.95f);
        Vector3 muzzle = new Vector3(0, 0.05f, 0.4f);

        switch (d.type)
        {
            case WType.Knife:
                MeshUtil.Part(t, new Vector3(0, 0, 0.02f), new Vector3(0.035f, 0.04f, 0.12f), dark);
                MeshUtil.Part(t, new Vector3(0, 0.0f, 0.09f), new Vector3(0.06f, 0.05f, 0.015f), steel);
                MeshUtil.Part(t, new Vector3(0, 0.005f, 0.19f), new Vector3(0.008f, 0.035f, 0.19f), steel);
                muzzle = new Vector3(0, 0, 0.28f);
                break;
            case WType.Pistol:
                MeshUtil.Part(t, new Vector3(0, 0.06f, 0.06f), new Vector3(0.035f, 0.045f, 0.2f), body);
                MeshUtil.Part(t, new Vector3(0, -0.01f, 0.0f), new Vector3(0.032f, 0.11f, 0.05f), dark, new Vector3(-12, 0, 0));
                MeshUtil.Part(t, new Vector3(0, 0.025f, 0.05f), new Vector3(0.02f, 0.02f, 0.05f), dark);
                if (d.auto) MeshUtil.Part(t, new Vector3(0, -0.09f, 0.0f), new Vector3(0.028f, 0.08f, 0.04f), dark);
                muzzle = new Vector3(0, 0.06f, 0.17f);
                break;
            case WType.Deagle:
                MeshUtil.Part(t, new Vector3(0, 0.065f, 0.08f), new Vector3(0.045f, 0.06f, 0.27f), body);
                MeshUtil.Part(t, new Vector3(0, -0.01f, 0.0f), new Vector3(0.038f, 0.12f, 0.055f), dark, new Vector3(-12, 0, 0));
                muzzle = new Vector3(0, 0.07f, 0.22f);
                break;
            case WType.SMG:
                MeshUtil.Part(t, new Vector3(0, 0.05f, 0.08f), new Vector3(0.055f, 0.08f, 0.32f), body);
                MeshUtil.Part(t, new Vector3(0, 0.06f, 0.3f), new Vector3(0.025f, 0.025f, 0.12f), dark);
                MeshUtil.Part(t, new Vector3(0, -0.06f, 0.14f), new Vector3(0.03f, 0.16f, 0.045f), dark, new Vector3(10, 0, 0));
                MeshUtil.Part(t, new Vector3(0, -0.02f, 0f), new Vector3(0.035f, 0.1f, 0.045f), dark, new Vector3(-12, 0, 0));
                MeshUtil.Part(t, new Vector3(0, 0.04f, -0.15f), new Vector3(0.03f, 0.05f, 0.18f), dark);
                muzzle = new Vector3(0, 0.06f, 0.37f);
                break;
            case WType.P90:
                MeshUtil.Part(t, new Vector3(0, 0.04f, 0.08f), new Vector3(0.07f, 0.11f, 0.45f), body);
                MeshUtil.Part(t, new Vector3(0, 0.11f, 0.1f), new Vector3(0.06f, 0.035f, 0.3f), Mats.Std(new Color(0.3f, 0.3f, 0.25f), null, 0.6f));
                MeshUtil.Part(t, new Vector3(0, 0.05f, 0.33f), new Vector3(0.025f, 0.025f, 0.06f), dark);
                muzzle = new Vector3(0, 0.05f, 0.36f);
                break;
            case WType.Shotgun:
                MeshUtil.Part(t, new Vector3(0, 0.05f, 0.05f), new Vector3(0.06f, 0.08f, 0.3f), body);
                MeshUtil.Part(t, new Vector3(0, 0.075f, 0.42f), new Vector3(0.035f, 0.035f, 0.5f), dark);
                MeshUtil.Part(t, new Vector3(0, 0.03f, 0.38f), new Vector3(0.05f, 0.05f, 0.18f), wood);
                MeshUtil.Part(t, new Vector3(0, -0.02f, 0f), new Vector3(0.035f, 0.1f, 0.045f), wood, new Vector3(-15, 0, 0));
                MeshUtil.Part(t, new Vector3(0, 0.02f, -0.2f), new Vector3(0.05f, 0.1f, 0.28f), wood, new Vector3(6, 0, 0));
                muzzle = new Vector3(0, 0.075f, 0.68f);
                break;
            case WType.Rifle:
            case WType.AK:
            {
                bool ak = d.type == WType.AK;
                var fore = ak ? wood : body;
                MeshUtil.Part(t, new Vector3(0, 0.05f, 0.1f), new Vector3(0.06f, 0.085f, 0.4f), body);
                MeshUtil.Part(t, new Vector3(0, 0.055f, 0.42f), new Vector3(0.058f, 0.07f, 0.26f), fore);
                MeshUtil.Part(t, new Vector3(0, 0.065f, 0.66f), new Vector3(0.022f, 0.022f, 0.24f), dark);
                MeshUtil.Part(t, new Vector3(0, -0.07f, 0.17f), new Vector3(0.04f, 0.17f, 0.065f), ak ? dark : body, new Vector3(ak ? 18 : 8, 0, 0));
                MeshUtil.Part(t, new Vector3(0, -0.02f, 0f), new Vector3(0.035f, 0.1f, 0.045f), dark, new Vector3(-15, 0, 0));
                MeshUtil.Part(t, new Vector3(0, 0.03f, -0.22f), new Vector3(0.05f, 0.1f, 0.26f), ak ? wood : dark, new Vector3(4, 0, 0));
                if (ak) MeshUtil.Part(t, new Vector3(0, 0.12f, 0.6f), new Vector3(0.012f, 0.04f, 0.012f), dark);
                else MeshUtil.Part(t, new Vector3(0, 0.11f, 0.12f), new Vector3(0.025f, 0.035f, 0.16f), dark);
                muzzle = new Vector3(0, 0.065f, 0.79f);
                break;
            }
            case WType.Sniper:
            {
                bool awm = d.id == "awm";
                MeshUtil.Part(t, new Vector3(0, 0.05f, 0.1f), new Vector3(0.065f, 0.09f, 0.5f), body);
                MeshUtil.Part(t, new Vector3(0, 0.065f, 0.68f), new Vector3(awm ? 0.035f : 0.025f, awm ? 0.035f : 0.025f, 0.5f), dark);
                MeshUtil.Part(t, new Vector3(0, 0.14f, 0.12f), new Vector3(0.05f, 0.05f, 0.32f), dark);
                MeshUtil.Part(t, new Vector3(0, 0.14f, 0.285f), new Vector3(0.045f, 0.045f, 0.01f), glass);
                MeshUtil.Part(t, new Vector3(0, 0.11f, 0.1f), new Vector3(0.02f, 0.04f, 0.04f), dark);
                MeshUtil.Part(t, new Vector3(0.045f, 0.07f, 0.0f), new Vector3(0.04f, 0.015f, 0.015f), steel);
                MeshUtil.Part(t, new Vector3(0, -0.05f, 0.12f), new Vector3(0.04f, 0.1f, 0.08f), dark);
                MeshUtil.Part(t, new Vector3(0, -0.02f, 0f), new Vector3(0.035f, 0.1f, 0.045f), dark, new Vector3(-15, 0, 0));
                MeshUtil.Part(t, new Vector3(0, 0.02f, -0.25f), new Vector3(0.06f, 0.13f, 0.32f), body, new Vector3(4, 0, 0));
                muzzle = new Vector3(0, 0.065f, 0.93f);
                if (d.id == "rail")
                {
                    var glowM = Mats.Unlit(new Color(0.3f, 2.2f, 3f));
                    for (int k = 0; k < 4; k++) MeshUtil.Part(t, new Vector3(0, 0.065f, 0.5f + k * 0.1f), new Vector3(0.05f, 0.05f, 0.025f), glowM);
                    MeshUtil.Part(t, new Vector3(0.034f, 0.05f, 0.1f), new Vector3(0.005f, 0.02f, 0.4f), glowM);
                }
                break;
            }
            case WType.LMG:
                MeshUtil.Part(t, new Vector3(0, 0.06f, 0.12f), new Vector3(0.085f, 0.11f, 0.5f), body);
                MeshUtil.Part(t, new Vector3(0, 0.07f, 0.62f), new Vector3(0.03f, 0.03f, 0.5f), dark);
                MeshUtil.Part(t, new Vector3(0.0f, -0.07f, 0.16f), new Vector3(0.1f, 0.12f, 0.13f), Mats.Std(new Color(0.25f, 0.28f, 0.2f)));
                MeshUtil.Part(t, new Vector3(0, -0.02f, 0f), new Vector3(0.035f, 0.1f, 0.045f), dark, new Vector3(-15, 0, 0));
                MeshUtil.Part(t, new Vector3(0, 0.04f, -0.22f), new Vector3(0.06f, 0.11f, 0.26f), dark);
                MeshUtil.Part(t, new Vector3(0, 0.03f, 0.75f), new Vector3(0.16f, 0.015f, 0.015f), dark);
                muzzle = new Vector3(0, 0.07f, 0.88f);
                break;
            case WType.Grenade:
                switch (d.nade)
                {
                    case NadeKind.HE:
                        MeshUtil.PrimPart(t, PrimitiveType.Sphere, new Vector3(0, 0.03f, 0), Vector3.one * 0.09f, body);
                        MeshUtil.Part(t, new Vector3(0, 0.085f, 0), new Vector3(0.03f, 0.03f, 0.03f), steel);
                        MeshUtil.Part(t, new Vector3(0.025f, 0.07f, 0), new Vector3(0.012f, 0.06f, 0.015f), steel, new Vector3(0, 0, -20));
                        break;
                    case NadeKind.Molotov:
                        MeshUtil.Part(t, new Vector3(0, 0.04f, 0), new Vector3(0.07f, 0.13f, 0.07f), Mats.Std(new Color(0.35f, 0.45f, 0.2f), null, 0.9f));
                        MeshUtil.Part(t, new Vector3(0, 0.14f, 0), new Vector3(0.025f, 0.07f, 0.025f), Mats.Std(new Color(0.35f, 0.45f, 0.2f), null, 0.9f));
                        MeshUtil.Part(t, new Vector3(0, 0.19f, 0), new Vector3(0.03f, 0.04f, 0.03f), Mats.Std(new Color(0.9f, 0.88f, 0.8f)));
                        break;
                    default:
                        MeshUtil.Part(t, new Vector3(0, 0.04f, 0), new Vector3(0.065f, 0.13f, 0.065f), body);
                        MeshUtil.Part(t, new Vector3(0, 0.115f, 0), new Vector3(0.03f, 0.025f, 0.03f), steel);
                        break;
                }
                muzzle = new Vector3(0, 0.05f, 0.05f);
                break;
        }

        if (skin != null && d.type != WType.Grenade)
        {
            var A = Mats.Std(skin.a, null, skin.gloss, skin.metal);
            var B = skin.glow ? Mats.Unlit(skin.b) : Mats.Std(skin.b, null, skin.gloss, skin.metal);
            int i = 0;
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>()) r.sharedMaterial = (i++ % 3 == 1) ? B : A;
        }
        var m = new GameObject("Muzzle");
        m.transform.SetParent(t, false);
        m.transform.localPosition = muzzle;
        U.SetLayer(g, layer);
        return g;
    }
}
