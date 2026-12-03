using System.Collections.Generic;
using UnityEngine;

public enum WType { Knife, Pistol, Deagle, SMG, P90, Shotgun, Rifle, AK, Sniper, LMG, Grenade, Gear }
public enum NadeKind { None, HE, Flash, Smoke, Molotov }

public class WeaponDef
{
    public string id, name, desc, snd = "pistol";
    public int slot;            // 0 основное, 1 пистолет, 2 нож, 3 гранаты, -1 снаряга
    public WType type;
    public int price, mag, reserve, pellets = 1, reward = 300;
    public float damage, armorPen = 0.5f, rate = 0.1f, reload = 2.5f;
    public float spread, moveSpread, jumpSpread = 0.14f, recoil, kick, falloff = 0.97f, speed = 1f, range = 300f;
    public bool auto;
    public float[] scopeFov;    // FOV для уровней зума
    public float unscopedSpread;
    public NadeKind nade;
    public bool premium;        // открывается за кристаллы в Арсенале
    public int pierce;          // сколько стен прошивает
    public Color tint = new Color(0.16f, 0.16f, 0.17f);
    public bool IsGun => slot == 0 || slot == 1;
    public bool IsSniper => scopeFov != null;
}

public static class WeaponDB
{
    public static readonly Dictionary<string, WeaponDef> All = new Dictionary<string, WeaponDef>();

    public static readonly string[] ShopCats = { "Пистолеты", "ПП и дробовик", "Винтовки", "Снайперки / пулемёт", "Снаряжение", "Гранаты", "◆ ПРЕМИУМ" };
    public static readonly string[][] Shop =
    {
        new[] { "p9", "skorp", "d50" },
        new[] { "mp5", "p90", "shot" },
        new[] { "g36", "ak47", "m4" },
        new[] { "scout", "awm", "m249" },
        new[] { "kevlar", "kevhelm", "medkit" },
        new[] { "he", "flash", "smoke", "molotov" },
        new[] { "akx", "minigun", "rail", "goldeagle", "heavy" },
    };

    public static WeaponDef Get(string id) => All[id];

    public static WeaponDef NadeDef(NadeKind k)
    {
        switch (k)
        {
            case NadeKind.HE: return All["he"];
            case NadeKind.Flash: return All["flash"];
            case NadeKind.Smoke: return All["smoke"];
            default: return All["molotov"];
        }
    }

    static void Add(WeaponDef w) => All[w.id] = w;

    static WeaponDB()
    {
        // ---- нож ----
        Add(new WeaponDef { id = "knife", name = "Нож", slot = 2, type = WType.Knife, damage = 40, rate = 0.45f, range = 1.9f, speed = 1.05f, reward = 1500, snd = "knife", desc = "ЛКМ — удар, ПКМ — мощный удар", tint = new Color(0.6f, 0.62f, 0.65f) });

        // ---- пистолеты ----
        Add(new WeaponDef { id = "p9", name = "P-9", slot = 1, type = WType.Pistol, price = 200, damage = 28, armorPen = 0.47f, rate = 0.15f, mag = 20, reserve = 120, reload = 2.2f, spread = 0.006f, moveSpread = 0.035f, recoil = 0.01f, kick = 0.9f, falloff = 0.9f, speed = 1f, snd = "pistol", desc = "Стандартный ствол. Точный, но слабый в броню." });
        Add(new WeaponDef { id = "skorp", name = "Скорпион", slot = 1, type = WType.Pistol, price = 500, damage = 24, armorPen = 0.5f, rate = 0.085f, mag = 20, reserve = 60, reload = 2.6f, spread = 0.012f, moveSpread = 0.03f, recoil = 0.01f, kick = 0.6f, falloff = 0.88f, auto = true, snd = "smg", desc = "Автоматический пистолет. Поливает в упор.", tint = new Color(0.22f, 0.2f, 0.18f) });
        Add(new WeaponDef { id = "d50", name = "D-50 Магнум", slot = 1, type = WType.Deagle, price = 700, damage = 53, armorPen = 0.93f, rate = 0.27f, mag = 7, reserve = 35, reload = 2.2f, spread = 0.004f, moveSpread = 0.06f, recoil = 0.05f, kick = 3f, falloff = 0.93f, speed = 0.98f, snd = "deagle", desc = "Ваншот в голову даже по шлему.", tint = new Color(0.62f, 0.63f, 0.66f) });

        // ---- ПП / дробовик ----
        Add(new WeaponDef { id = "mp5", name = "MP-5", slot = 0, type = WType.SMG, price = 1500, damage = 26, armorPen = 0.6f, rate = 0.075f, mag = 30, reserve = 120, reload = 2.6f, spread = 0.009f, moveSpread = 0.022f, recoil = 0.006f, kick = 0.5f, falloff = 0.92f, speed = 0.97f, reward = 600, auto = true, snd = "smg", desc = "Быстрый ПП, точный на бегу. $600 за килл." });
        Add(new WeaponDef { id = "p90", name = "P-90", slot = 0, type = WType.P90, price = 2350, damage = 25, armorPen = 0.69f, rate = 0.07f, mag = 50, reserve = 100, reload = 3.3f, spread = 0.011f, moveSpread = 0.02f, recoil = 0.005f, kick = 0.45f, falloff = 0.92f, speed = 0.95f, reward = 300, auto = true, snd = "smg", desc = "50 патронов в магазине.", tint = new Color(0.25f, 0.24f, 0.2f) });
        Add(new WeaponDef { id = "shot", name = "Дробовик М3", slot = 0, type = WType.Shotgun, price = 1100, damage = 20, pellets = 9, armorPen = 0.5f, rate = 0.88f, mag = 8, reserve = 32, reload = 3f, spread = 0.055f, moveSpread = 0.02f, recoil = 0f, kick = 3.5f, falloff = 0.65f, speed = 0.93f, reward = 900, snd = "shotgun", desc = "Убивает в упор с одного выстрела. $900 за килл." });

        // ---- винтовки ----
        Add(new WeaponDef { id = "g36", name = "G-36", slot = 0, type = WType.Rifle, price = 2000, damage = 30, armorPen = 0.7f, rate = 0.09f, mag = 30, reserve = 90, reload = 2.4f, spread = 0.0045f, moveSpread = 0.06f, recoil = 0.007f, kick = 0.7f, falloff = 0.97f, speed = 0.91f, auto = true, snd = "rifle", desc = "Дешёвая автоматическая винтовка.", tint = new Color(0.2f, 0.22f, 0.2f) });
        Add(new WeaponDef { id = "ak47", name = "АК-47", slot = 0, type = WType.AK, price = 2700, damage = 36, armorPen = 0.77f, rate = 0.1f, mag = 30, reserve = 90, reload = 2.5f, spread = 0.004f, moveSpread = 0.075f, recoil = 0.009f, kick = 1f, falloff = 0.98f, speed = 0.88f, auto = true, snd = "ak", desc = "Ваншот в голову по шлему. Сильная отдача.", tint = new Color(0.18f, 0.18f, 0.18f) });
        Add(new WeaponDef { id = "m4", name = "M4A1", slot = 0, type = WType.Rifle, price = 3100, damage = 33, armorPen = 0.7f, rate = 0.09f, mag = 30, reserve = 90, reload = 3f, spread = 0.0032f, moveSpread = 0.065f, recoil = 0.007f, kick = 0.8f, falloff = 0.97f, speed = 0.9f, auto = true, snd = "rifle", desc = "Точная и послушная винтовка." });

        // ---- снайперки / пулемёт ----
        Add(new WeaponDef { id = "scout", name = "Скаут SSG", slot = 0, type = WType.Sniper, price = 1700, damage = 88, armorPen = 0.85f, rate = 1.25f, mag = 10, reserve = 90, reload = 3.7f, spread = 0.0008f, unscopedSpread = 0.06f, moveSpread = 0.05f, recoil = 0.02f, kick = 2f, falloff = 0.99f, speed = 0.98f, scopeFov = new[] { 30f, 12f }, snd = "sniper", desc = "Лёгкая снайперка. Точна в прыжке-ну почти.", tint = new Color(0.25f, 0.27f, 0.25f) });
        Add(new WeaponDef { id = "awm", name = "AWM Магнум", slot = 0, type = WType.Sniper, price = 4750, damage = 115, armorPen = 0.97f, rate = 1.45f, mag = 5, reserve = 30, reload = 3.6f, spread = 0.0005f, unscopedSpread = 0.09f, moveSpread = 0.12f, recoil = 0.05f, kick = 4f, falloff = 0.995f, speed = 0.82f, reward = 100, scopeFov = new[] { 35f, 12f }, snd = "awm", desc = "Ваншот в тело. Медленная и тяжёлая.", tint = new Color(0.28f, 0.34f, 0.22f) });
        Add(new WeaponDef { id = "m249", name = "M249 Пулемёт", slot = 0, type = WType.LMG, price = 5200, damage = 32, armorPen = 0.8f, rate = 0.08f, mag = 100, reserve = 200, reload = 5.7f, spread = 0.009f, moveSpread = 0.1f, recoil = 0.006f, kick = 0.75f, falloff = 0.97f, speed = 0.8f, auto = true, snd = "lmg", desc = "100 патронов. Держи коридор." });

        // ---- снаряжение ----
        Add(new WeaponDef { id = "kevlar", name = "Бронежилет", slot = -1, type = WType.Gear, price = 650, desc = "100 брони. Режет урон в тело." });
        Add(new WeaponDef { id = "kevhelm", name = "Броник + Шлем", slot = -1, type = WType.Gear, price = 1000, desc = "Шлем спасает от хедшотов с пистолетов." });

        Add(new WeaponDef { id = "medkit", name = "Аптечка", slot = -1, type = WType.Gear, price = 400, desc = "+50 HP за 1.2 сек. Клавиша H. Можно 1 штуку." });

        // ---- премиум (за кристаллы открывается в Арсенале) ----
        Add(new WeaponDef { id = "heavy", name = "Тяжёлая броня", slot = -1, type = WType.Gear, price = 3500, premium = true, desc = "200 брони + шлем, урон сквозь неё режется сильнее. -15% скорости." });
        Add(new WeaponDef { id = "goldeagle", name = "Золотой Магнум", slot = 1, type = WType.Deagle, price = 1500, premium = true, damage = 85, armorPen = 0.95f, rate = 0.22f, mag = 8, reserve = 40, reload = 2f, spread = 0.003f, moveSpread = 0.05f, recoil = 0.04f, kick = 2.6f, falloff = 0.96f, snd = "deagle", desc = "Ваншот в голову откуда угодно. Ваншот в тело в упор.", tint = new Color(1f, 0.75f, 0.25f) });
        Add(new WeaponDef { id = "akx", name = "АК «Бешеный»", slot = 0, type = WType.AK, price = 4200, premium = true, damage = 44, armorPen = 0.85f, rate = 0.085f, mag = 40, reserve = 120, reload = 2.3f, spread = 0.003f, moveSpread = 0.06f, recoil = 0.006f, kick = 0.65f, falloff = 0.985f, speed = 0.9f, auto = true, snd = "ak", desc = "Тюнингованный АК: больше урона, меньше отдачи, 40 патронов.", tint = new Color(0.35f, 0.08f, 0.06f) });
        Add(new WeaponDef { id = "minigun", name = "Миниган", slot = 0, type = WType.LMG, price = 7500, premium = true, damage = 30, armorPen = 0.8f, rate = 0.045f, mag = 200, reserve = 400, reload = 6f, spread = 0.012f, moveSpread = 0.12f, recoil = 0.004f, kick = 0.45f, falloff = 0.96f, speed = 0.72f, auto = true, snd = "lmg", desc = "22 выстрела в секунду. Медленный, но кто его остановит?", tint = new Color(0.3f, 0.3f, 0.32f) });
        Add(new WeaponDef { id = "rail", name = "Рельсотрон X-1", slot = 0, type = WType.Sniper, price = 6000, premium = true, damage = 150, armorPen = 1f, rate = 1.6f, mag = 4, reserve = 20, reload = 3.5f, spread = 0.0003f, unscopedSpread = 0.02f, moveSpread = 0.05f, recoil = 0.03f, kick = 3f, falloff = 1f, speed = 0.85f, reward = 100, pierce = 3, scopeFov = new[] { 30f, 10f }, snd = "awm", desc = "Прошивает до 3 стен. Ваншот куда угодно.", tint = new Color(0.15f, 0.9f, 1.4f) });

        // ---- гранаты ----
        Add(new WeaponDef { id = "he", name = "Осколочная", slot = 3, type = WType.Grenade, nade = NadeKind.HE, price = 300, damage = 98, armorPen = 0.5f, desc = "Урон до 98 в радиусе 8м.", tint = new Color(0.3f, 0.36f, 0.2f) });
        Add(new WeaponDef { id = "flash", name = "Светошумовая", slot = 3, type = WType.Grenade, nade = NadeKind.Flash, price = 200, desc = "Ослепляет всех, кто смотрит. Можно 2.", tint = new Color(0.75f, 0.75f, 0.72f) });
        Add(new WeaponDef { id = "smoke", name = "Дымовая", slot = 3, type = WType.Grenade, nade = NadeKind.Smoke, price = 300, desc = "Дым на 15 секунд. Тушит огонь.", tint = new Color(0.4f, 0.46f, 0.52f) });
        Add(new WeaponDef { id = "molotov", name = "Коктейль Молотова", slot = 3, type = WType.Grenade, nade = NadeKind.Molotov, price = 400, damage = 7.5f, armorPen = 1f, desc = "Зона огня на 7 секунд.", tint = new Color(0.45f, 0.3f, 0.12f) });
    }
}
