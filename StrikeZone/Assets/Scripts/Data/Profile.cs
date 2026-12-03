using System.Collections.Generic;
using UnityEngine;

public class SkinDef
{
    public string id, name, desc;
    public int price;
    public Color a, b;
    public float gloss, metal;
    public bool glow;       // светящиеся детали (ловят bloom)
}

/// <summary>
/// Мета-прогресс между матчами: кристаллы ◆, разблокированный премиум, скины. Хранится в PlayerPrefs.
/// Кристаллы капают за игру; в Арсенале есть читерская кнопка "накрутить".
/// </summary>
public static class Profile
{
    public static int crystals;
    public static string gunSkin = "", charSkin = "";
    public static int matchEarned;
    static readonly HashSet<string> owned = new HashSet<string>();
    static bool loaded;

    // награды
    public const int RewardKill = 10, RewardHS = 5, RewardRound = 15, RewardWin = 100, RewardLoss = 30, CheatAmount = 10000;

    /// <summary>Премиум-товары: открываются за кристаллы, потом покупаются за $ в магазине раунда.</summary>
    public static readonly (string id, int price)[] Premium =
    {
        ("heavy", 15000), ("goldeagle", 20000), ("akx", 25000), ("minigun", 30000), ("rail", 40000),
    };

    public static readonly List<SkinDef> GunSkins = new List<SkinDef>
    {
        new SkinDef { id = "camo", name = "Камуфляж", desc = "Пятнистый лесной.", price = 5000, a = new Color(0.25f, 0.32f, 0.18f), b = new Color(0.45f, 0.38f, 0.22f), gloss = 0.1f },
        new SkinDef { id = "arctic", name = "Арктика", desc = "Белый с серым.", price = 8000, a = new Color(0.9f, 0.92f, 0.95f), b = new Color(0.45f, 0.5f, 0.55f), gloss = 0.3f },
        new SkinDef { id = "neon", name = "Неон", desc = "Светится в темноте подземки.", price = 15000, a = new Color(0.06f, 0.06f, 0.08f), b = new Color(0.1f, 2.2f, 2.6f), gloss = 0.8f, glow = true },
        new SkinDef { id = "dragon", name = "Дракон", desc = "Чёрно-красный, с огнём.", price = 25000, a = new Color(0.08f, 0.05f, 0.05f), b = new Color(2.4f, 0.35f, 0.05f), gloss = 0.6f, glow = true },
        new SkinDef { id = "gold", name = "Чистое золото", desc = "Понты дороже денег.", price = 50000, a = new Color(1f, 0.76f, 0.25f), b = new Color(0.85f, 0.6f, 0.15f), gloss = 0.9f, metal = 0.8f },
        new SkinDef { id = "diamond", name = "Алмаз", desc = "Самый дорогой скин в игре.", price = 100000, a = new Color(0.55f, 0.85f, 1f), b = new Color(1.4f, 2.2f, 3f), gloss = 1f, metal = 0.3f, glow = true },
    };

    public static readonly List<SkinDef> CharSkins = new List<SkinDef>
    {
        new SkinDef { id = "night", name = "Ночной спецназ", desc = "Чёрная форма.", price = 10000, a = new Color(0.07f, 0.07f, 0.08f), b = new Color(0.15f, 0.15f, 0.17f) },
        new SkinDef { id = "ghost", name = "Пустынный призрак", desc = "Песочный маскхалат.", price = 20000, a = new Color(0.78f, 0.68f, 0.5f), b = new Color(0.6f, 0.5f, 0.35f) },
        new SkinDef { id = "cyber", name = "Кибер-боец", desc = "Неоновые полосы.", price = 45000, a = new Color(0.1f, 0.1f, 0.14f), b = new Color(0.4f, 1.4f, 2.6f), glow = true },
        new SkinDef { id = "elite", name = "Элита (золото)", desc = "Броня из золота. 75к, да.", price = 75000, a = new Color(0.12f, 0.1f, 0.08f), b = new Color(1f, 0.75f, 0.2f), metal = 0.8f, gloss = 0.85f },
    };

    public static void Load()
    {
        if (loaded) return;
        loaded = true;
        crystals = PlayerPrefs.GetInt("crystals", 500);
        gunSkin = PlayerPrefs.GetString("gunSkin", "");
        charSkin = PlayerPrefs.GetString("charSkin", "");
        owned.Clear();
        foreach (var s in PlayerPrefs.GetString("owned", "").Split(','))
            if (!string.IsNullOrEmpty(s)) owned.Add(s);
    }

    public static void Save()
    {
        PlayerPrefs.SetInt("crystals", crystals);
        PlayerPrefs.SetString("gunSkin", gunSkin);
        PlayerPrefs.SetString("charSkin", charSkin);
        PlayerPrefs.SetString("owned", string.Join(",", owned));
        PlayerPrefs.Save();
    }

    public static bool Owns(string id) { Load(); return owned.Contains(id); }

    public static bool Unlock(string id, int price)
    {
        Load();
        if (owned.Contains(id) || crystals < price) return false;
        crystals -= price;
        owned.Add(id);
        Save();
        return true;
    }

    public static void Earn(int n)
    {
        Load();
        crystals += n;
        matchEarned += n;
        Save();
    }

    public static void Cheat()
    {
        Load();
        crystals += CheatAmount;
        Save();
    }

    public static SkinDef GunSkin => GunSkins.Find(s => s.id == gunSkin);
    public static SkinDef CharSkin => CharSkins.Find(s => s.id == charSkin);
}
