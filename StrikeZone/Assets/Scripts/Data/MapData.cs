using System.Collections.Generic;
using UnityEngine;

public class BoxDef { public Vector3 pos; public Vector3 size; public string mat; public float rotY; }

/// <summary>Прямоугольник в мировых координатах. dir — куда СПУСКАЕТСЯ рампа: N(+z) S(-z) E(+x) W(-x).</summary>
public class RectDef { public float x0, z0, x1, z1; public char dir; }

public class MapDef
{
    public string name, desc;
    public int theme;               // 0 пустыня, 1 промзона, 2 снег, 3 город
    public float W, D;
    public float wallH = 8f;
    public List<BoxDef> boxes = new List<BoxDef>();
    public List<RectDef> tunnels = new List<RectDef>();
    public List<RectDef> ramps = new List<RectDef>();
    public Vector3 blueSpawn, redSpawn;
    public List<Vector3> points = new List<Vector3>();   // ключевые точки для ботов
    public Vector3 shotOverPos, shotOverLook, shotTunPos, shotTunLook;

    public MapDef Box(float x, float z, float w, float d, float h, string mat = "wall", float y0 = 0, float rot = 0)
    {
        boxes.Add(new BoxDef { pos = new Vector3(x, y0 + h / 2f, z), size = new Vector3(w, h, d), mat = mat, rotY = rot });
        return this;
    }

    public MapDef Crate(float x, float z, float s = 1.6f, float h = -1) => Box(x, z, s, s, h < 0 ? s : h, "crate");
    public MapDef Bag(float x, float z, float w, float d) => Box(x, z, w, d, 1.1f, "bag");

    public MapDef Cont(float x, float z, bool alongX, int color, float y0 = 0) =>
        alongX ? Box(x, z, 6f, 2.5f, 2.6f, "cont" + color, y0) : Box(x, z, 2.5f, 6f, 2.6f, "cont" + color, y0);

    /// <summary>Здание с дверными проёмами (doors: N S E W) и крышей.</summary>
    public MapDef Bld(float cx, float cz, float w, float d, float h, string doors, string mat = "bld", bool roof = true)
    {
        const float t = 0.4f, door = 2.6f, doorH = 2.6f;
        float x0 = cx - w / 2, x1 = cx + w / 2, z0 = cz - d / 2, z1 = cz + d / 2;
        WallX(z1, x0, x1, cx, doors.Contains("N"), h, mat, t, door, doorH);
        WallX(z0, x0, x1, cx, doors.Contains("S"), h, mat, t, door, doorH);
        WallZ(x1, z0, z1, cz, doors.Contains("E"), h, mat, t, door, doorH);
        WallZ(x0, z0, z1, cz, doors.Contains("W"), h, mat, t, door, doorH);
        if (roof) Box(cx, cz, w + 0.4f, d + 0.4f, 0.3f, "roof", h);
        return this;
    }

    void WallX(float z, float xa, float xb, float c, bool door, float h, string mat, float t, float dw, float dh)
    {
        if (!door) { Box((xa + xb) / 2, z, xb - xa + t, t, h, mat); return; }
        float l = c - dw / 2, r = c + dw / 2;
        Box((xa + l) / 2 - t / 4, z, l - xa + t / 2, t, h, mat);
        Box((r + xb) / 2 + t / 4, z, xb - r + t / 2, t, h, mat);
        Box(c, z, dw, t, h - dh, mat, dh);
    }

    void WallZ(float x, float za, float zb, float c, bool door, float h, string mat, float t, float dw, float dh)
    {
        if (!door) { Box(x, (za + zb) / 2, t, zb - za + t, h, mat); return; }
        float l = c - dw / 2, r = c + dw / 2;
        Box(x, (za + l) / 2 - t / 4, t, l - za + t / 2, h, mat);
        Box(x, (r + zb) / 2 + t / 4, t, zb - r + t / 2, h, mat);
        Box(x, c, t, dw, h - dh, mat, dh);
    }

    public MapDef Tree(float x, float z)
    {
        Box(x, z, 0.45f, 0.45f, 2.2f, "trunk");
        Box(x, z, 2.6f, 2.6f, 1.6f, "leaf", 1.8f);
        Box(x, z, 1.8f, 1.8f, 1.3f, "leaf", 3.3f);
        Box(x, z, 0.9f, 0.9f, 1f, "leaf", 4.5f);
        return this;
    }

    public MapDef Tunnel(float x0, float z0, float x1, float z1)
    {
        tunnels.Add(new RectDef { x0 = x0, z0 = z0, x1 = x1, z1 = z1 });
        return this;
    }

    public MapDef Ramp(float x0, float z0, float x1, float z1, char dir)
    {
        ramps.Add(new RectDef { x0 = x0, z0 = z0, x1 = x1, z1 = z1, dir = dir });
        tunnels.Add(new RectDef { x0 = x0, z0 = z0, x1 = x1, z1 = z1 });
        return this;
    }

    public MapDef Pt(float x, float z, float y = 0) { points.Add(new Vector3(x, y, z)); return this; }
}

public static class MapDB
{
    static List<MapDef> all;
    public static List<MapDef> All => all ??= new List<MapDef> { AddBases(Desert()), AddBases(Industrial()), AddBases(Snow()), AddBases(Metro()) };

    public const float BaseDepth = 36f;

    /// <summary>
    /// Пристраивает к карте с обоих торцов по базе глубиной BaseDepth: спавн в глубине, забор с тремя воротами,
    /// казармы, флаги и полоса подхода с укрытиями. Карта становится на 2*BaseDepth длиннее.
    /// </summary>
    static MapDef AddBases(MapDef m)
    {
        float e = m.D / 2, W = m.W;
        m.D += BaseDepth * 2;
        float[] gates = { -W / 4, 0, W / 4 };
        foreach (int s in new[] { -1, 1 })
        {
            float Z(float d) => s * (e + d);
            string fwd = s < 0 ? "N" : "S";   // сторона, смотрящая на поле боя
            int col = s < 0 ? 1 : 0;          // синий / красный контейнер
            float sx = -s;                    // зеркало по X: базы центрально-симметричны

            // забор с тремя воротами по 5 м
            const float gate = 5f, fh = 3.2f;
            float x = -W / 2;
            foreach (float g in gates)
            {
                float a = g - gate / 2;
                m.Box((x + a) / 2, Z(16), a - x, 0.6f, fh, "perim");
                m.Box(a - 0.4f, Z(16), 0.8f, 0.8f, fh + 0.8f, "metal").Box(a + gate + 0.4f, Z(16), 0.8f, 0.8f, fh + 0.8f, "metal");
                x = g + gate / 2;
            }
            m.Box((x + W / 2) / 2, Z(16), W / 2 - x, 0.6f, fh, "perim");

            // внутри базы: казармы, контейнеры, мешки за центральными воротами, ящики со снарягой, флаги
            m.Bld(-W / 2 + 9, Z(27), 12, 8, 3.6f, fwd + "E").Bld(W / 2 - 9, Z(27), 12, 8, 3.6f, fwd + "W");
            m.Cont(-W / 4 - 4, Z(21), true, col).Cont(W / 4 + 4, Z(21), true, col);
            m.Bag(0, Z(20.5f), 4, 1);
            m.Crate(-8, Z(33), 1.4f).Crate(8, Z(33), 1.4f).Crate(-9.4f * sx, Z(33.4f), 1f, 0.8f);
            foreach (float fx in new[] { -5f, 5f })
                m.Box(fx, Z(34), 0.2f, 0.2f, 7f, "metal").Box(fx + 1.1f * sx, Z(34), 2f, 0.1f, 1.2f, "cont" + col, 5.6f);

            // полоса подхода: низкие стенки, мешки и ящики
            m.Box(-W / 8, Z(6), 3, 0.8f, 1.2f, "low").Box(W / 8, Z(6), 3, 0.8f, 1.2f, "low");
            m.Bag(-W * 3 / 8, Z(9), 4, 1).Bag(W * 3 / 8, Z(9), 4, 1);
            foreach (float g in gates) m.Crate(g + 4.5f * sx, Z(11), 1.6f).Crate(g - 4f * sx, Z(4), 1.4f);

            // ключевые точки у ворот — боты будут растекаться по разным выходам
            foreach (float g in gates) m.Pt(g, Z(8));

            var sp = new Vector3(0, 0, Z(30));
            if (s < 0) m.blueSpawn = sp; else m.redSpawn = sp;
        }
        return m;
    }

    // ============ 1. ПЕСЧАНЫЙ СКЛАД ============
    static MapDef Desert()
    {
        var m = new MapDef
        {
            name = "Песчаный склад", desc = "Три линии, ящики, контейнеры и длинный тоннель под серединой карты.",
            theme = 0, W = 80, D = 64,
            blueSpawn = new Vector3(0, 0, -27), redSpawn = new Vector3(0, 0, 27),
            shotOverPos = new Vector3(-36, 34, -38), shotOverLook = new Vector3(2, 0, 2),
            shotTunPos = new Vector3(-24, -2.3f, 0), shotTunLook = new Vector3(10, -2.6f, 0),
        };
        // разделители линий
        m.Box(-14, -11, 1.2f, 14, 5).Box(-14, 11, 1.2f, 14, 5).Box(14, -11, 1.2f, 14, 5).Box(14, 11, 1.2f, 14, 5);
        // центр
        m.Box(0, 0, 4, 4, 3.2f).Box(0, 0, 2, 2, 1.2f, "crate", 3.2f);
        m.Box(-6, -9, 2.4f, 1.2f, 1.1f, "low").Box(6, 9, 2.4f, 1.2f, 1.1f, "low");
        m.Crate(6, -12, 1.5f).Crate(-6, 12, 1.5f).Crate(7.2f, -12.4f, 1f, 0.8f).Crate(-7.2f, 12.4f, 1f, 0.8f);
        m.Box(0, -15, 6, 0.8f, 1.2f, "low").Box(0, 15, 6, 0.8f, 1.2f, "low");
        m.Crate(-9, 3, 1.4f).Crate(9, -3, 1.4f);
        // левая линия — правая, повёрнутая на 180°: карта центрально-симметрична, ни у кого нет форы
        m.Box(-25, 9, 6, 1, 4).Box(-28.5f, 5.5f, 1, 8, 4);
        m.Box(-22, -6, 2, 6, 2.2f, "crate").Crate(-34, -4, 2, 1.2f).Crate(-34, -6.2f, 1.2f, 0.9f);
        m.Box(-30, -17.5f, 6, 1, 4).Crate(-19, 16, 2, 1.8f).Crate(-36, 15, 2, 2.5f).Crate(-36, -18, 2, 1.4f);
        // правая линия: Г-образный домик
        m.Box(25, -9, 6, 1, 4).Box(28.5f, -5.5f, 1, 8, 4);
        m.Box(22, 6, 2, 6, 2.2f, "crate").Crate(34, 4, 2, 1.2f).Crate(34, 6.2f, 1.2f, 0.9f);
        m.Box(30, 17.5f, 6, 1, 4).Crate(19, -16, 2, 1.8f).Crate(36, -15, 2, 2.5f).Crate(36, 18, 2, 1.4f);
        // споты
        m.Crate(-7, 23, 2, 1.4f).Box(9, 24, 3, 1.2f, 1.2f, "low").Cont(-34, 25, false, 0).Cont(32, 26, true, 1);
        m.Crate(7, -23, 2, 1.4f).Box(-9, -24, 3, 1.2f, 1.2f, "low").Cont(34, -25, false, 2).Cont(-32, -26, true, 3);
        // подземка: длинный тоннель + два спуска
        m.Tunnel(-32, -2, 32, 2);
        m.Ramp(-32, -14, -28, -4, 'N').Tunnel(-32, -4, -28, 2);
        m.Ramp(28, 4, 32, 14, 'S').Tunnel(28, -2, 32, 4);
        m.Pt(-30, -10).Pt(-33, 0).Pt(-30, 12).Pt(8, -8).Pt(-8, 8).Pt(-8, 0).Pt(30, -12).Pt(33, 0).Pt(30, 10).Pt(8, 0)
         .Pt(-20, 0, -4).Pt(0, 0, -4).Pt(20, 0, -4);
        return m;
    }

    // ============ 2. ПРОМЗОНА ============
    static MapDef Industrial()
    {
        var m = new MapDef
        {
            name = "Промзона", desc = "Цеха с дверями, лабиринт контейнеров и канализация на всю карту.",
            theme = 1, W = 88, D = 72,
            blueSpawn = new Vector3(0, 0, -31), redSpawn = new Vector3(0, 0, 31),
            shotOverPos = new Vector3(42, 32, -38), shotOverLook = new Vector3(-2, 0, 2),
            shotTunPos = new Vector3(-4, -2.3f, -12), shotTunLook = new Vector3(-4, -2.6f, 20),
        };
        m.Bld(-26, -8, 14, 10, 4, "NSE").Bld(26, 8, 14, 10, 4, "NSW");
        m.Bld(-24, 18, 8, 6, 3.2f, "SE", "bld2").Bld(24, -18, 8, 6, 3.2f, "NW", "bld2");
        m.Crate(-29, -10, 1.4f).Crate(-23, -6, 1.2f).Crate(29, 10, 1.4f).Crate(23, 6, 1.2f);
        m.Cont(-12, -20, false, 0).Cont(10, -22, true, 1).Cont(-34, 8, false, 2).Cont(0, 10, true, 3).Cont(0, 10, true, 1, 2.6f);
        m.Cont(12, -6, true, 0).Cont(-12, 6, false, 1).Cont(36, -24, false, 2).Cont(36, 22, false, 3).Cont(-36, -24, true, 0).Cont(14, 24, true, 2);
        m.Crate(-4, -12, 1.6f).Crate(5, 14, 1.6f).Crate(-20, 0, 1.2f).Crate(19, -4, 1.6f).Crate(-38, 0, 1.6f).Crate(38, 4, 2);
        m.Box(-14, 24, 8, 0.4f, 1.2f, "low").Box(6, -26, 8, 0.4f, 1.2f, "low");
        m.Box(-40, 28, 3, 3, 6, "metal").Box(40, -28, 3, 3, 6, "metal"); // баки
        // канализация
        m.Ramp(-6, -26, -2, -16, 'N').Ramp(-6, 16, -2, 26, 'S').Tunnel(-6, -16, -2, 16);
        m.Tunnel(-2, -2, 26, 2).Ramp(22, -12, 26, -2, 'N');
        m.Pt(-26, -8).Pt(26, 8).Pt(-24, 18).Pt(24, -18).Pt(0, 0).Pt(-20, 10).Pt(20, -10).Pt(-38, -6).Pt(38, 0).Pt(12, 16).Pt(-12, -14)
         .Pt(-4, 0, -4).Pt(12, 0, -4).Pt(-4, -10, -4).Pt(-4, 10, -4);
        return m;
    }

    // ============ 3. ЗИМНИЙ БУНКЕР ============
    static MapDef Snow()
    {
        var m = new MapDef
        {
            name = "Зимний бункер", desc = "Заснеженная база: доты, мешки с песком и подземный командный бункер.",
            theme = 2, W = 80, D = 80,
            blueSpawn = new Vector3(0, 0, -34), redSpawn = new Vector3(0, 0, 34),
            shotOverPos = new Vector3(-38, 30, 38), shotOverLook = new Vector3(2, 0, -2),
            shotTunPos = new Vector3(8, -2.2f, -6), shotTunLook = new Vector3(-6, -2.9f, 5),
        };
        m.Bld(0, 0, 8, 8, 3.5f, "NSEW").Bld(-22, -16, 12, 8, 3.5f, "NE").Bld(22, 16, 12, 8, 3.5f, "SW");
        m.Bag(-10, -26, 6, 1).Bag(10, -24, 6, 1).Bag(-12, 26, 6, 1).Bag(10, 24, 6, 1);
        m.Bag(-30, 10, 1, 6).Bag(30, -10, 1, 6).Bag(-16, 8, 4, 1).Bag(16, -8, 4, 1).Bag(-8, 12, 3, 1).Bag(8, -12, 3, 1);
        m.Tree(-34, -30).Tree(-32, 22).Tree(34, 30).Tree(35, -6).Tree(-36, 4).Tree(28, -32).Tree(14, -33).Tree(-14, 33).Tree(-30, -4).Tree(30, 4);
        m.Crate(-6, -30, 1.4f).Crate(6, 30, 1.4f).Crate(-24, 30, 2).Crate(24, -28, 2).Crate(-34, -12, 2).Crate(34, 12, 2);
        m.Box(-26, 24, 6, 6, 2.4f, "wall").Box(26, -24, 6, 6, 2.4f, "wall"); // доты
        // бункер
        m.Tunnel(-10, -8, 10, 8);
        m.Ramp(-2, -24, 2, -14, 'N').Tunnel(-2, -14, 2, -8);
        m.Ramp(-2, 14, 2, 24, 'S').Tunnel(-2, 8, 2, 14);
        m.Ramp(18, -2, 28, 2, 'W').Tunnel(10, -2, 18, 2);
        m.Ramp(-28, -2, -18, 2, 'E').Tunnel(-18, -2, -10, 2);
        m.Box(0, 0, 3, 1.2f, 1f, "crate", -4).Box(-6, 5, 1.4f, 1.4f, 1.4f, "crate", -4).Box(6, -5, 1.4f, 1.4f, 1.4f, "crate", -4);
        m.Pt(-22, -16).Pt(22, 16).Pt(0, 0).Pt(-30, 0).Pt(30, 0).Pt(-15, 15).Pt(15, -15).Pt(-25, 25).Pt(25, -25)
         .Pt(0, -6, -4).Pt(-14, 0, -4).Pt(14, 0, -4).Pt(0, 6, -4);
        return m;
    }

    // ============ 4. МЕТРО ============
    static MapDef Metro()
    {
        var m = new MapDef
        {
            name = "Метро", desc = "Городские кварталы сверху, станция метро с поездом внизу и 4 входа.",
            theme = 3, W = 84, D = 64,
            blueSpawn = new Vector3(0, 0, -28), redSpawn = new Vector3(0, 0, 28),
            shotOverPos = new Vector3(40, 36, -32), shotOverLook = new Vector3(-2, -2, 2),
            shotTunPos = new Vector3(-22, -2.1f, -6.5f), shotTunLook = new Vector3(10, -2.6f, 3),
        };
        m.Box(-32, 0, 12, 14, 9, "bld").Box(32, 0, 12, 14, 9, "bld");
        m.Box(0, -16, 16, 6, 7, "bld2").Box(0, 16, 16, 6, 7, "bld2");
        m.Box(-12, 0, 6, 6, 6, "bld2").Box(12, 0, 6, 6, 6, "bld2");
        m.Box(-14, -26, 4.2f, 1.9f, 1.4f, "car").Box(16, 26, 4.2f, 1.9f, 1.4f, "car").Box(34, -20, 1.9f, 4.2f, 1.4f, "car")
         .Box(-34, 20, 1.9f, 4.2f, 1.4f, "car").Box(30, 14, 4.2f, 1.9f, 1.4f, "car").Box(-30, -14, 4.2f, 1.9f, 1.4f, "car");
        m.Box(8, -26, 3, 1.5f, 2.4f, "kiosk").Box(-8, 26, 3, 1.5f, 2.4f, "kiosk");
        m.Box(-38, -28, 1, 5, 1.1f, "low").Box(38, 28, 1, 5, 1.1f, "low").Box(-16, 24, 4, 1, 1.1f, "low").Box(16, -24, 4, 1, 1.1f, "low");
        m.Crate(-4, 10, 1.4f).Crate(4, -10, 1.4f).Crate(-20, 28, 1.6f).Crate(20, -28, 1.6f);
        // станция
        m.Tunnel(-24, -8, 24, 8);
        m.Ramp(-24, -20, -20, -8, 'N').Ramp(20, -20, 24, -8, 'N').Ramp(-24, 8, -20, 20, 'S').Ramp(20, 8, 24, 20, 'S');
        m.Box(0, 0, 26, 3, 3, "train", -4);
        foreach (float x in new[] { -18f, -9f, 0f, 9f, 18f }) { m.Box(x, -5, 0.8f, 0.8f, 3.6f, "pillar", -4).Box(x, 5, 0.8f, 0.8f, 3.6f, "pillar", -4); }
        m.Box(-13.5f, -6.6f, 3, 0.6f, 0.5f, "crate", -4).Box(13.5f, 6.6f, 3, 0.6f, 0.5f, "crate", -4);
        m.Pt(-36, -20).Pt(36, -20).Pt(-36, 20).Pt(36, 20).Pt(-20, 0).Pt(20, 0).Pt(0, -23).Pt(0, 23).Pt(-6, -6).Pt(6, 6)
         .Pt(-18, -6.5f, -4).Pt(18, 6.5f, -4).Pt(0, -6.5f, -4).Pt(-20, 5, -4).Pt(20, -5, -4);
        return m;
    }
}
