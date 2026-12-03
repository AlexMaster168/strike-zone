using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Весь интерфейс на IMGUI, в виртуальных координатах 1080p.</summary>
public class HUD : MonoBehaviour
{
    GameManager gm;
    Texture2D white, scopeTex, arrowTex, circleTex;
    readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();
    int buyCat = 2;
    public int menuTab;
    string arsenalMsg = ""; float arsenalMsgT;
    static readonly Color Crystal = new Color(0.55f, 0.85f, 1f);
    const float VH = 1080f;
    float VW, sc;
    Matrix4x4 baseM;

    static readonly Color Panel = new Color(0.05f, 0.06f, 0.08f, 0.78f);
    static readonly Color Accent = new Color(1f, 0.72f, 0.2f);
    static readonly Color Blue = new Color(0.45f, 0.68f, 1f), Red = new Color(1f, 0.45f, 0.32f), Green = new Color(0.45f, 0.95f, 0.45f);

    GUIStyle St(int size, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false)
    {
        string k = size + "_" + a + bold;
        if (styles.TryGetValue(k, out var s)) return s;
        s = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = a, fontStyle = bold ? FontStyle.Bold : FontStyle.Normal, wordWrap = false, richText = true, clipping = TextClipping.Overflow };
        s.padding = new RectOffset(0, 0, 0, 0);
        styles[k] = s;
        return s;
    }

    void Fill(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, white); GUI.color = o; }

    void Txt(Rect r, string s, GUIStyle st, Color c, bool shadow = true)
    {
        if (shadow)
        {
            st.normal.textColor = new Color(0, 0, 0, c.a * 0.75f);
            GUI.Label(new Rect(r.x + 2, r.y + 2, r.width, r.height), s, st);
        }
        st.normal.textColor = c;
        GUI.Label(r, s, st);
    }

    bool Btn(Rect r, string label, bool selected = false, bool enabled = true, int size = 26)
    {
        bool hover = enabled && r.Contains(Event.current.mousePosition);
        Color bg = !enabled ? new Color(0.15f, 0.15f, 0.15f, 0.7f) : selected ? new Color(Accent.r, Accent.g, Accent.b, 0.92f) : hover ? new Color(0.3f, 0.33f, 0.38f, 0.92f) : new Color(0.16f, 0.18f, 0.22f, 0.9f);
        Fill(r, bg);
        if (selected) Fill(new Rect(r.x, r.yMax - 4, r.width, 4), new Color(1, 1, 1, 0.6f));
        Txt(r, label, St(size, TextAnchor.MiddleCenter, true), !enabled ? new Color(0.5f, 0.5f, 0.5f) : selected ? Color.black : Color.white, false);
        GUI.enabled = enabled;
        bool c = GUI.Button(r, GUIContent.none, GUIStyle.none);
        GUI.enabled = true;
        return c;
    }

    void Rotated(Vector2 pivot, float ang, System.Action draw)
    {
        var m = GUI.matrix;
        GUI.matrix = m * Matrix4x4.TRS(pivot, Quaternion.Euler(0, 0, ang), Vector3.one) * Matrix4x4.TRS(-pivot, Quaternion.identity, Vector3.one);
        draw();
        GUI.matrix = m;
    }

    void OnGUI()
    {
        gm = GameManager.I;
        if (gm == null) return;
        if (!white) { white = Tex.Solid(Color.white); scopeTex = Tex.Scope(); arrowTex = Tex.Arrow(); circleTex = Tex.Circle(); }
        sc = Screen.height / VH;
        VW = Screen.width / sc;
        baseM = Matrix4x4.Scale(new Vector3(sc, sc, 1));
        GUI.matrix = baseM;

        if (gm.phase == Phase.Menu) { DrawMenu(); return; }
        DrawGame();
        if (gm.buyOpen) DrawBuy();
        if (gm.showScores || gm.forceScores || gm.phase == Phase.MatchOver) DrawScores(gm.phase == Phase.MatchOver ? 300 : 160);
        if (gm.phase == Phase.MatchOver) DrawMatchOver();
        if (gm.paused) DrawPause();
    }

    // ================== ГЛАВНОЕ МЕНЮ ==================
    void DrawMenu()
    {
        Fill(new Rect(0, 0, VW, VH), new Color(0.02f, 0.03f, 0.05f, 0.45f));
        float cx = VW / 2;
        Txt(new Rect(0, 50, VW, 110), "STRIKE ZONE", St(104, TextAnchor.MiddleCenter, true), Accent);
        Txt(new Rect(0, 150, VW, 40), "тактический шутер 5 на 5 с ботами  •  закупка  •  гранаты  •  подземка", St(26, TextAnchor.MiddleCenter), new Color(1, 1, 1, 0.85f));
        Txt(new Rect(VW - 460, 30, 430, 50), "◆ " + Profile.crystals.ToString("N0"), St(40, TextAnchor.MiddleRight, true), Crystal);
        if (Btn(new Rect(30, 30, 200, 54), "ИГРА", menuTab == 0, true, 24)) menuTab = 0;
        if (Btn(new Rect(240, 30, 230, 54), "◆ АРСЕНАЛ", menuTab == 1, true, 24)) menuTab = 1;
        if (menuTab == 1) { DrawArsenal(); return; }

        // карты
        var maps = MapDB.All;
        float cw = 400, ch = 130, gap = 22, tw = maps.Count * cw + (maps.Count - 1) * gap;
        float x0 = cx - tw / 2, y = 215;
        Txt(new Rect(x0, y, 400, 36), "КАРТА", St(24, TextAnchor.MiddleLeft, true), new Color(1, 1, 1, 0.7f));
        y += 40;
        for (int i = 0; i < maps.Count; i++)
        {
            var r = new Rect(x0 + i * (cw + gap), y, cw, ch);
            bool sel = gm.S.map == i;
            bool hover = r.Contains(Event.current.mousePosition);
            Fill(r, sel ? new Color(0.22f, 0.18f, 0.08f, 0.95f) : hover ? new Color(0.18f, 0.2f, 0.25f, 0.92f) : Panel);
            if (sel) { Fill(new Rect(r.x, r.y, r.width, 5), Accent); }
            Txt(new Rect(r.x + 18, r.y + 18, cw - 36, 40), (i + 1) + ". " + maps[i].name, St(30, TextAnchor.UpperLeft, true), sel ? Accent : Color.white);
            var ds = St(19, TextAnchor.UpperLeft); ds.wordWrap = true;
            Txt(new Rect(r.x + 18, r.y + 64, cw - 36, 80), maps[i].desc, ds, new Color(1, 1, 1, 0.8f));
            ds.wordWrap = false;
            if (GUI.Button(r, GUIContent.none, GUIStyle.none) && !sel) gm.PreviewMap(i);
        }
        y += ch + 40;

        float lw = 260, bw = 190, bh = 46;
        float rx = cx - 560;
        Row(ref y, rx, lw, "Команда", new[] { "Синие", "Красные" }, (int)gm.S.team, v => gm.S.team = (Team)v, bw, bh);
        Row(ref y, rx, lw, "Боты", new[] { "Лёгкие", "Нормальные", "Жёсткие" }, gm.S.diff, v => gm.S.diff = v, bw, bh);
        int[] sizes = { 2, 3, 5 };
        Row(ref y, rx, lw, "Формат", new[] { "2 на 2", "3 на 3", "5 на 5" }, System.Array.IndexOf(sizes, gm.S.teamSize), v => gm.S.teamSize = sizes[v], bw, bh);
        int[] rounds = { 5, 8, 13 };
        Row(ref y, rx, lw, "До побед", new[] { "5", "8", "13" }, System.Array.IndexOf(rounds, gm.S.roundsToWin), v => gm.S.roundsToWin = rounds[v], bw, bh);

        Txt(new Rect(rx, y, lw, bh), "Чувствительность", St(26, TextAnchor.MiddleLeft, true), Color.white);
        gm.S.sens = GUI.HorizontalSlider(new Rect(rx + lw, y + 20, 400, 30), gm.S.sens, 0.3f, 6f);
        Txt(new Rect(rx + lw + 420, y, 100, bh), gm.S.sens.ToString("0.0"), St(26, TextAnchor.MiddleLeft, true), Accent);
        y += bh + 10;
        Txt(new Rect(rx, y, lw, bh), "Громкость", St(26, TextAnchor.MiddleLeft, true), Color.white);
        float nv = GUI.HorizontalSlider(new Rect(rx + lw, y + 20, 400, 30), gm.S.volume, 0f, 1f);
        if (Mathf.Abs(nv - gm.S.volume) > 0.001f) { gm.S.volume = nv; Sfx.volume = nv; }
        Txt(new Rect(rx + lw + 420, y, 100, bh), Mathf.RoundToInt(gm.S.volume * 100) + "%", St(26, TextAnchor.MiddleLeft, true), Accent);
        y += bh + 10;
        Txt(new Rect(rx, y, lw, bh), "Музыка", St(26, TextAnchor.MiddleLeft, true), Color.white);
        float nm = GUI.HorizontalSlider(new Rect(rx + lw, y + 20, 400, 30), gm.S.music, 0f, 1f);
        if (Mathf.Abs(nm - gm.S.music) > 0.001f) { gm.S.music = nm; Music.volume = nm; }
        Txt(new Rect(rx + lw + 420, y, 100, bh), Mathf.RoundToInt(gm.S.music * 100) + "%", St(26, TextAnchor.MiddleLeft, true), Accent);

        // управление
        var cr = new Rect(cx + 340, 470, 420, 400);
        Fill(cr, Panel);
        Txt(new Rect(cr.x + 20, cr.y + 14, 380, 34), "УПРАВЛЕНИЕ", St(24, TextAnchor.MiddleLeft, true), Accent);
        string ctl = "WASD — бег      Shift — шаг\nПробел — прыжок   C / Ctrl — присед\nЛКМ — огонь   ПКМ — прицел/нож\nR — перезарядка   Q — прошлое\n1-4, колесо — оружие / гранаты\nB — магазин   E — подобрать\nH — аптечка   G — выкинуть\nTab — счёт   Esc — пауза";
        var cs = St(21, TextAnchor.UpperLeft);
        Txt(new Rect(cr.x + 20, cr.y + 58, 380, 330), ctl, cs, new Color(1, 1, 1, 0.9f));

        if (Btn(new Rect(cx - 220, VH - 150, 440, 90), "В БОЙ", true, true, 44)) gm.StartMatch();
        Txt(new Rect(0, VH - 45, VW, 30), "Настройки сохраняются сами  •  Esc в бою — пауза", St(18, TextAnchor.MiddleCenter), new Color(1, 1, 1, 0.4f));
    }

    void DrawArsenal()
    {
        float x0 = 60, y0 = 245, colW = (VW - 120 - 40) / 3f;
        var tw = St(19, TextAnchor.MiddleLeft); 
        Txt(new Rect(x0, y0 - 40, 1500, 30), "Кристаллы ◆ капают за игру: килл +" + Profile.RewardKill + ", хедшот +" + Profile.RewardHS + ", раунд +" + Profile.RewardRound + ", победа в матче +" + Profile.RewardWin + ".", tw, new Color(1, 1, 1, 0.7f));

        // 1. премиум
        float x = x0, y = y0;
        Txt(new Rect(x, y, colW, 40), "ПРЕМИУМ-СНАРЯГА", St(28, TextAnchor.MiddleLeft, true), Accent);
        Txt(new Rect(x, y + 34, colW, 26), "Открываешь навсегда, покупаешь в раунде за $", St(17, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.55f));
        y += 70;
        foreach (var (id, price) in Profile.Premium)
        {
            var d = WeaponDB.Get(id);
            bool own = Profile.Owns(id);
            if (ArsenalCard(new Rect(x, y, colW, 104), d.name, d.desc, price, own, false, out bool click) && click && !own)
                TryUnlock(id, price, d.name);
            y += 112;
        }
        // 2. скины оружия
        x = x0 + colW + 20; y = y0;
        Txt(new Rect(x, y, colW, 40), "СКИНЫ ОРУЖИЯ", St(28, TextAnchor.MiddleLeft, true), Accent);
        Txt(new Rect(x, y + 34, colW, 26), "Красят все твои стволы", St(17, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.55f));
        y += 70;
        foreach (var sk in Profile.GunSkins)
        {
            bool own = Profile.Owns("gs_" + sk.id), eq = Profile.gunSkin == sk.id;
            if (ArsenalCard(new Rect(x, y, colW, 92), sk.name, sk.desc, sk.price, own, eq, out bool click, sk) && click)
            {
                if (!own) TryUnlock("gs_" + sk.id, sk.price, sk.name);
                else { Profile.gunSkin = eq ? "" : sk.id; Profile.Save(); }
            }
            y += 98;
        }
        // 3. скины персонажа
        x = x0 + (colW + 20) * 2; y = y0;
        Txt(new Rect(x, y, colW, 40), "СКИНЫ БОЙЦА", St(28, TextAnchor.MiddleLeft, true), Accent);
        Txt(new Rect(x, y + 34, colW, 26), "Форма и броня твоего бойца", St(17, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.55f));
        y += 70;
        foreach (var sk in Profile.CharSkins)
        {
            bool own = Profile.Owns("cs_" + sk.id), eq = Profile.charSkin == sk.id;
            if (ArsenalCard(new Rect(x, y, colW, 92), sk.name, sk.desc, sk.price, own, eq, out bool click, sk) && click)
            {
                if (!own) TryUnlock("cs_" + sk.id, sk.price, sk.name);
                else { Profile.charSkin = eq ? "" : sk.id; Profile.Save(); }
            }
            y += 98;
        }
        // накрутка
        var cr = new Rect(x, y + 20, colW, 70);
        if (Btn(cr, "НАКРУТИТЬ +" + Profile.CheatAmount.ToString("N0") + " ◆", false, true, 26)) { Profile.Cheat(); Sfx.Play2D("buy", 0.7f); arsenalMsg = "Накручено. Читер :)"; arsenalMsgT = 2f; }
        Txt(new Rect(x, y + 94, colW, 24), "чит-кнопка для тестов, по-честному копи в матчах", St(16, TextAnchor.MiddleCenter), new Color(1, 1, 1, 0.4f));

        arsenalMsgT -= Time.unscaledDeltaTime;
        if (arsenalMsgT > 0) Txt(new Rect(0, VH - 70, VW, 50), arsenalMsg, St(30, TextAnchor.MiddleCenter, true), new Color(1, 1, 1, Mathf.Clamp01(arsenalMsgT)));
    }

    void TryUnlock(string id, int price, string name)
    {
        if (Profile.Unlock(id, price)) { arsenalMsg = "Открыто: " + name; Sfx.Play2D("win", 0.6f); }
        else { arsenalMsg = "Не хватает " + (price - Profile.crystals).ToString("N0") + " ◆"; Sfx.Play2D("empty", 0.6f); }
        arsenalMsgT = 2.5f;
    }

    bool ArsenalCard(Rect r, string name, string desc, int price, bool own, bool equipped, out bool click, SkinDef sk = null)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        bool afford = Profile.crystals >= price;
        Fill(r, equipped ? new Color(0.2f, 0.17f, 0.06f, 0.95f) : hover ? new Color(0.2f, 0.23f, 0.28f, 0.95f) : Panel);
        if (equipped) Fill(new Rect(r.x, r.y, 5, r.height), Accent);
        float tx = r.x + 18;
        if (sk != null)
        {
            Fill(new Rect(r.x + 14, r.y + 16, 30, 60), new Color(Mathf.Clamp01(sk.a.r), Mathf.Clamp01(sk.a.g), Mathf.Clamp01(sk.a.b)));
            Fill(new Rect(r.x + 44, r.y + 16, 30, 60), new Color(Mathf.Clamp01(sk.b.r), Mathf.Clamp01(sk.b.g), Mathf.Clamp01(sk.b.b)));
            tx = r.x + 92;
        }
        Txt(new Rect(tx, r.y + 10, r.width - (tx - r.x) - 170, 36), name, St(25, TextAnchor.MiddleLeft, true), Color.white);
        var ds = St(17, TextAnchor.UpperLeft); ds.wordWrap = true;
        Txt(new Rect(tx, r.y + 46, r.width - (tx - r.x) - 20, r.height - 50), desc, ds, new Color(1, 1, 1, 0.65f));
        ds.wordWrap = false;
        string right = equipped ? "НАДЕТО" : own ? (sk != null ? "НАДЕТЬ" : "ОТКРЫТО") : "◆ " + price.ToString("N0");
        Color rc = equipped ? Accent : own ? Green : afford ? Crystal : Red;
        Txt(new Rect(r.xMax - 190, r.y + 10, 172, 36), right, St(23, TextAnchor.MiddleRight, true), rc);
        click = GUI.Button(r, GUIContent.none, GUIStyle.none);
        return true;
    }

    void Row(ref float y, float x, float lw, string label, string[] opts, int sel, System.Action<int> set, float bw, float bh)
    {
        Txt(new Rect(x, y, lw, bh), label, St(26, TextAnchor.MiddleLeft, true), Color.white);
        for (int i = 0; i < opts.Length; i++)
            if (Btn(new Rect(x + lw + i * (bw + 10), y, bw, bh), opts[i], sel == i, true, 22)) set(i);
        y += bh + 10;
    }

    // ================== ИГРОВОЙ HUD ==================
    void DrawGame()
    {
        var v = gm.ViewChar;
        if (v == null) return;
        float cx = VW / 2, cy = VH / 2;
        var def = v.CurDef;

        if (v.alive && v.scoped && def != null && def.IsSniper) DrawScope();
        else if (v.alive && !gm.buyOpen) DrawCrosshair(v, def);

        if (gm.hitMarkerT > 0)
        {
            Color hc = gm.hitHead ? new Color(1f, 0.3f, 0.2f, gm.hitMarkerT * 4) : new Color(1, 1, 1, gm.hitMarkerT * 4);
            for (int i = 0; i < 4; i++)
                Rotated(new Vector2(cx, cy), 45 + i * 90, () => Fill(new Rect(cx - 1.5f, cy - 22, 3, 11), hc));
        }

        DrawTeammateTags(v);
        DrawTopBar();
        DrawRadar(v);
        DrawFeed();

        // ---- низ слева: деньги, хп, броня ----
        float by = VH - 130;
        Fill(new Rect(24, by, 380, 106), Panel);
        Txt(new Rect(44, by + 8, 60, 60), "✚", St(46, TextAnchor.MiddleLeft, true), v.hp > 30 ? Color.white : Red);
        Txt(new Rect(100, by + 6, 130, 64), Mathf.CeilToInt(v.hp).ToString(), St(54, TextAnchor.MiddleLeft, true), v.hp > 30 ? Color.white : Red);
        Fill(new Rect(44, by + 78, 150, 8), new Color(1, 1, 1, 0.15f));
        Fill(new Rect(44, by + 78, 150 * v.hp / 100f, 8), v.hp > 30 ? Color.white : Red);
        Txt(new Rect(225, by + 8, 60, 60), "⛨", St(42, TextAnchor.MiddleLeft, true), v.armor > 0 ? Blue : new Color(1, 1, 1, 0.3f));
        Txt(new Rect(275, by + 6, 120, 64), Mathf.CeilToInt(v.armor).ToString(), St(54, TextAnchor.MiddleLeft, true), v.armor > 0 ? Color.white : new Color(1, 1, 1, 0.35f));
        Fill(new Rect(225, by + 78, 150, 8), new Color(1, 1, 1, 0.15f));
        Fill(new Rect(225, by + 78, 150 * Mathf.Clamp01(v.armor / v.MaxArmor), 8), Blue);
        if (v.helmet) Txt(new Rect(225, by + 86, 150, 18), v.heavy ? "ТЯЖЁЛАЯ + ШЛЕМ" : "+ ШЛЕМ", St(16, TextAnchor.MiddleLeft, true), Blue);
        if (v.medkits > 0 && v.healT <= 0) Txt(new Rect(410, by + 60, 260, 40), "✚ АПТЕЧКА  [H]", St(22, TextAnchor.MiddleLeft, true), Red);
        if (v.healT > 0)
        {
            Fill(new Rect(cx - 150, cy + 80, 300, 10), new Color(0, 0, 0, 0.5f));
            Fill(new Rect(cx - 150, cy + 80, 300 * (1 - v.healT / 1.2f), 10), Green);
            Txt(new Rect(cx - 150, cy + 94, 300, 30), "ЛЕЧЕНИЕ...", St(20, TextAnchor.MiddleCenter, true), Green);
        }
        if (v == gm.player || v.team == gm.player.team)
        {
            Txt(new Rect(28, by - 52, 300, 46), "$ " + v.money, St(40, TextAnchor.MiddleLeft, true), Green);
            if (gm.moneyPopT > 0 && v == gm.player)
                Txt(new Rect(200, by - 52, 200, 46), "+$" + gm.moneyPop, St(32, TextAnchor.MiddleLeft, true), new Color(Green.r, Green.g, Green.b, Mathf.Clamp01(gm.moneyPopT)));
        }

        // ---- низ справа: патроны ----
        if (def != null && v.alive)
        {
            float rx = VW - 404;
            Fill(new Rect(rx, by, 380, 106), Panel);
            Txt(new Rect(rx + 20, by + 6, 340, 30), def.name.ToUpper(), St(22, TextAnchor.MiddleLeft, true), Accent);
            var w = v.Cur;
            if (w != null && def.IsGun)
            {
                Txt(new Rect(rx + 20, by + 34, 160, 66), w.mag.ToString(), St(60, TextAnchor.MiddleLeft, true), w.mag <= def.mag * 0.2f ? Red : Color.white);
                Txt(new Rect(rx + 150, by + 52, 200, 40), "/ " + w.reserve, St(32, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.65f));
                if (v.reloadT > 0)
                {
                    float p = 1 - v.reloadT / def.reload;
                    Fill(new Rect(rx + 20, by + 96, 340, 5), new Color(1, 1, 1, 0.2f));
                    Fill(new Rect(rx + 20, by + 96, 340 * p, 5), Accent);
                }
            }
            else if (def.type == WType.Grenade)
                Txt(new Rect(rx + 20, by + 40, 340, 56), "ЛКМ — бросок", St(30, TextAnchor.MiddleLeft, true), Color.white);
            else Txt(new Rect(rx + 20, by + 40, 340, 56), "∞", St(52, TextAnchor.MiddleLeft, true), Color.white);

            // слоты
            float sy = by - 200;
            string[] lbl = new string[4];
            for (int i = 0; i < 3; i++) lbl[i] = v.slots[i] != null ? v.slots[i].def.name : null;
            lbl[3] = v.nades.Count > 0 ? string.Join(" ", v.nades.Select(n => NadeShort(n))) : null;
            for (int i = 0; i < 4; i++)
            {
                if (lbl[i] == null) continue;
                bool cur = v.curSlot == i;
                var r = new Rect(VW - 330, sy + i * 46, 306, 40);
                Fill(r, cur ? new Color(Accent.r, Accent.g, Accent.b, 0.25f) : new Color(0, 0, 0, 0.35f));
                Txt(new Rect(r.x + 12, r.y, 30, 40), (i + 1).ToString(), St(22, TextAnchor.MiddleLeft, true), cur ? Accent : new Color(1, 1, 1, 0.5f));
                Txt(new Rect(r.x + 44, r.y, 260, 40), lbl[i], St(22, TextAnchor.MiddleLeft, cur), cur ? Color.white : new Color(1, 1, 1, 0.65f));
            }
        }

        // ---- центр: сообщения ----
        if (gm.centerMsgT > 0)
        {
            float a = Mathf.Clamp01(gm.centerMsgT * 2);
            if (!string.IsNullOrEmpty(gm.centerMsg)) Txt(new Rect(0, 230, VW, 90), gm.centerMsg, St(64, TextAnchor.MiddleCenter, true), new Color(1, 1, 1, a));
            if (!string.IsNullOrEmpty(gm.subMsg)) Txt(new Rect(0, 310, VW, 40), gm.subMsg, St(26, TextAnchor.MiddleCenter), new Color(1, 1, 1, a * 0.9f));
        }

        // ---- подсказки ----
        string hint = null;
        if (gm.player != null && gm.player.alive)
        {
            var pk = gm.UsablePickup(gm.player);
            if (pk != null) hint = "E — подобрать " + pk.inst.def.name;
            else if (gm.CanBuy(gm.player) && !gm.buyOpen)
            {
                float left = gm.phase == Phase.Freeze ? gm.timer + GameManager.BuyWindow : GameManager.BuyWindow - (Time.time - gm.liveStart);
                hint = "B — магазин (" + Mathf.CeilToInt(left) + " сек)";
            }
        }
        else if (gm.spectating != null) hint = "Наблюдение: " + gm.spectating.displayName + "   (ЛКМ — следующий)";
        if (hint != null) Txt(new Rect(0, VH - 220, VW, 36), hint, St(26, TextAnchor.MiddleCenter, true), new Color(1, 1, 1, 0.9f));
        if (gm.player != null && !gm.player.alive) Txt(new Rect(0, VH - 260, VW, 40), "ТЫ УБИТ", St(34, TextAnchor.MiddleCenter, true), Red);

        // ---- индикатор урона ----
        if (gm.dmgDirT > 0 && v.alive)
        {
            float ang = Mathf.DeltaAngle(v.yaw, gm.lastDmgYaw);
            var c = new Color(1f, 0.15f, 0.1f, Mathf.Clamp01(gm.dmgDirT));
            Rotated(new Vector2(cx, cy), ang, () => { Fill(new Rect(cx - 50, cy - 190, 100, 10), c); Fill(new Rect(cx - 25, cy - 200, 50, 10), c); });
        }
        if (gm.dmgFlashT > 0)
        {
            var c = new Color(0.8f, 0, 0, gm.dmgFlashT * 0.9f);
            Fill(new Rect(0, 0, VW, 26), c); Fill(new Rect(0, VH - 26, VW, 26), c);
            Fill(new Rect(0, 0, 26, VH), c); Fill(new Rect(VW - 26, 0, 26, VH), c);
        }
        // ---- флешка ----
        if (v.flashT > 0)
        {
            float a = Mathf.Clamp01(v.flashT / 1.2f);
            Fill(new Rect(0, 0, VW, VH), new Color(1, 1, 1, a));
        }
    }

    static string NadeShort(NadeKind k) => k == NadeKind.HE ? "HE" : k == NadeKind.Flash ? "ФЛЕШ" : k == NadeKind.Smoke ? "ДЫМ" : "МОЛОТОВ";

    void DrawCrosshair(Character v, WeaponDef def)
    {
        float cx = VW / 2, cy = VH / 2;
        if (def == null) return;
        if (def.IsSniper || def.type == WType.Grenade || def.type == WType.Knife)
        {
            Fill(new Rect(cx - 2, cy - 2, 4, 4), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(cx - 1, cy - 1, 2, 2), Green);
            if (def.IsSniper) return;
        }
        float spread = def.IsGun ? v.CurrentSpread(def) : 0.01f;
        float fov = gm.cam.fieldOfView * Mathf.Deg2Rad;
        float gap = 5 + spread / Mathf.Tan(fov / 2) * (VH / 2);
        gap = Mathf.Min(gap, 160);
        float len = 11, th = 2;
        Color o = new Color(0, 0, 0, 0.7f);
        void L(Rect r) { Fill(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), o); Fill(r, Green); }
        L(new Rect(cx - th / 2, cy - gap - len, th, len));
        L(new Rect(cx - th / 2, cy + gap, th, len));
        L(new Rect(cx - gap - len, cy - th / 2, len, th));
        L(new Rect(cx + gap, cy - th / 2, len, th));
    }

    void DrawScope()
    {
        float cx = VW / 2;
        float s = VH;
        Fill(new Rect(0, 0, cx - s / 2 + 1, VH), Color.black);
        Fill(new Rect(cx + s / 2 - 1, 0, VW - cx - s / 2 + 1, VH), Color.black);
        GUI.DrawTexture(new Rect(cx - s / 2, 0, s, s), scopeTex);
        Fill(new Rect(cx - s / 2, VH / 2 - 0.5f, s, 1), Color.black);
        Fill(new Rect(cx - 0.5f, 0, 1, VH), Color.black);
        Fill(new Rect(cx - s / 2 + 60, VH / 2 - 1.5f, s / 2 - 120, 3), Color.black);
        Fill(new Rect(cx + 60, VH / 2 - 1.5f, s / 2 - 120, 3), Color.black);
    }

    void DrawTeammateTags(Character v)
    {
        if (gm.player == null || gm.cam == null) return;
        foreach (var c in gm.chars)
        {
            if (!c.alive || c == v || c.team != gm.player.team) continue;
            Vector3 sp = gm.cam.WorldToScreenPoint(c.Pos + Vector3.up * 2.15f);
            if (sp.z <= 0) continue;
            float x = sp.x / sc, y = (Screen.height - sp.y) / sc;
            float a = Mathf.Clamp01(1.4f - sp.z / 60f);
            var col = c.team == Team.Blue ? Blue : Red; col.a = a;
            Txt(new Rect(x - 100, y - 20, 200, 24), c.displayName, St(18, TextAnchor.MiddleCenter, true), col);
            Fill(new Rect(x - 4, y + 4, 8, 8), col);
        }
    }

    void DrawTopBar()
    {
        float cx = VW / 2;
        var r = new Rect(cx - 230, 14, 460, 74);
        Fill(r, Panel);
        Fill(new Rect(r.x, r.y, 120, r.height), new Color(Blue.r * 0.35f, Blue.g * 0.35f, Blue.b * 0.4f, 0.85f));
        Fill(new Rect(r.xMax - 120, r.y, 120, r.height), new Color(Red.r * 0.4f, Red.g * 0.3f, Red.b * 0.3f, 0.85f));
        Txt(new Rect(r.x, r.y, 120, r.height), gm.scoreBlue.ToString(), St(48, TextAnchor.MiddleCenter, true), Blue);
        Txt(new Rect(r.xMax - 120, r.y, 120, r.height), gm.scoreRed.ToString(), St(48, TextAnchor.MiddleCenter, true), Red);
        string t = gm.phase == Phase.Freeze ? U.Time(gm.timer) : gm.phase == Phase.Live ? U.Time(gm.timer) : "—";
        Color tc = gm.phase == Phase.Freeze ? Accent : (gm.phase == Phase.Live && gm.timer < 20 ? Red : Color.white);
        Txt(new Rect(cx - 110, r.y + 2, 220, 50), t, St(40, TextAnchor.MiddleCenter, true), tc);
        Txt(new Rect(cx - 110, r.y + 48, 220, 22), gm.phase == Phase.Freeze ? "ЗАКУПКА" : "РАУНД " + gm.round, St(16, TextAnchor.MiddleCenter, true), new Color(1, 1, 1, 0.6f));
        // живые
        int nb = gm.chars.Count(c => c.team == Team.Blue), nr = gm.chars.Count(c => c.team == Team.Red);
        int ab = gm.Alive(Team.Blue), ar = gm.Alive(Team.Red);
        for (int i = 0; i < nb; i++) Fill(new Rect(r.x + 120 - (i + 1) * 22, r.yMax + 6, 16, 22), i < ab ? Blue : new Color(1, 1, 1, 0.15f));
        for (int i = 0; i < nr; i++) Fill(new Rect(r.xMax - 120 + 6 + i * 22, r.yMax + 6, 16, 22), i < ar ? Red : new Color(1, 1, 1, 0.15f));
    }

    void DrawRadar(Character v)
    {
        var tex = MapBuilder.radar;
        if (tex == null) return;
        float size = 270, x0 = 20, y0 = 20;
        var r = new Rect(x0, y0, size, size);
        Fill(new Rect(x0 - 4, y0 - 4, size + 8, size + 8), Panel);
        GUI.DrawTexture(r, tex);
        float M = Mathf.Max(gm.map.W, gm.map.D);
        Vector2 P(Vector3 w) => new Vector2(x0 + (w.x + M / 2) / M * size, y0 + size - (w.z + M / 2) / M * size);
        foreach (var c in gm.chars)
        {
            if (!c.alive) continue;
            bool ally = gm.player != null && c.team == gm.player.team;
            if (!ally && Time.time - c.spottedTime > 1.5f) continue;
            var p = P(c.Pos);
            float s = c.Pos.y < -2 ? 9 : 12;
            var col = c.team == Team.Blue ? Blue : Red;
            if (c.Pos.y < -2) col *= 0.75f;
            if (c == v)
            {
                Rotated(p, c.yaw, () => { GUI.color = Color.white; GUI.DrawTexture(new Rect(p.x - 9, p.y - 11, 18, 22), arrowTex); GUI.color = Color.white; });
                continue;
            }
            GUI.color = Color.black;
            GUI.DrawTexture(new Rect(p.x - s / 2 - 1.5f, p.y - s / 2 - 1.5f, s + 3, s + 3), circleTex);
            GUI.color = col;
            GUI.DrawTexture(new Rect(p.x - s / 2, p.y - s / 2, s, s), circleTex);
            GUI.color = Color.white;
        }
        foreach (var s in SmokeCloud.All) { if (!s) continue; var p = P(s.transform.position); GUI.color = new Color(0.8f, 0.8f, 0.8f, 0.5f); GUI.DrawTexture(new Rect(p.x - 13, p.y - 13, 26, 26), circleTex); }
        foreach (var f in FireArea.All) { if (!f) continue; var p = P(f.transform.position); GUI.color = new Color(1f, 0.5f, 0.1f, 0.55f); GUI.DrawTexture(new Rect(p.x - 10, p.y - 10, 20, 20), circleTex); }
        GUI.color = Color.white;
        Txt(new Rect(x0, y0 + size + 6, size, 24), gm.map.name + (v.Pos.y < -2 ? "  •  ПОДЗЕМКА" : ""), St(18, TextAnchor.MiddleLeft, true), new Color(1, 1, 1, 0.75f));
    }

    void DrawFeed()
    {
        float y = 20;
        var st = St(21, TextAnchor.MiddleLeft, true);
        foreach (var k in gm.feed)
        {
            string w = "[" + k.weapon + "]" + (k.hs ? " ✦" : "");
            float wk = k.self ? 0 : st.CalcSize(new GUIContent(k.killer)).x;
            float ww = st.CalcSize(new GUIContent(w)).x;
            float wv = st.CalcSize(new GUIContent(k.victim)).x;
            float total = wk + ww + wv + 40;
            float x = VW - 20 - total;
            bool mine = gm.player != null && (k.killer == gm.player.displayName || k.victim == gm.player.displayName);
            Fill(new Rect(x, y, total, 36), mine ? new Color(0.35f, 0.08f, 0.06f, 0.85f) : Panel);
            if (mine) Fill(new Rect(x, y, 3, 36), Red);
            float cx = x + 12;
            if (!k.self) { Txt(new Rect(cx, y, wk, 36), k.killer, st, k.kt == Team.Blue ? Blue : Red); cx += wk + 8; }
            Txt(new Rect(cx, y, ww, 36), w, st, k.hs ? Accent : new Color(1, 1, 1, 0.85f)); cx += ww + 8;
            Txt(new Rect(cx, y, wv, 36), k.victim, st, k.vt == Team.Blue ? Blue : Red);
            y += 42;
        }
    }

    // ================== МАГАЗИН ==================
    const int CheatMoney = 10000, MaxCheatMoney = 99999;

    void DrawBuy()
    {
        float w = 1320, h = 720;
        var r = new Rect(VW / 2 - w / 2, VH / 2 - h / 2 + 20, w, h);
        Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.35f));
        Fill(r, new Color(0.05f, 0.06f, 0.08f, 0.95f));
        Fill(new Rect(r.x, r.y, w, 4), Accent);
        Txt(new Rect(r.x + 30, r.y + 18, 500, 50), "МАГАЗИН", St(42, TextAnchor.MiddleLeft, true), Color.white);
        Txt(new Rect(r.xMax - 430, r.y + 18, 400, 50), "$ " + gm.player.money, St(42, TextAnchor.MiddleRight, true), Green);
        float left = gm.phase == Phase.Freeze ? gm.timer + GameManager.BuyWindow : GameManager.BuyWindow - (Time.time - gm.liveStart);
        Txt(new Rect(r.x + 280, r.y + 22, 500, 44), "осталось " + Mathf.CeilToInt(left) + " сек   •   B / Esc — закрыть", St(22, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.6f));

        for (int i = 0; i < WeaponDB.ShopCats.Length; i++)
            if (Btn(new Rect(r.x + 30, r.y + 95 + i * 72, 300, 62), WeaponDB.ShopCats[i], buyCat == i, true, 24)) buyCat = i;
        if (Btn(new Rect(r.x + 30, r.y + 101 + WeaponDB.ShopCats.Length * 72, 300, 56), "НАКРУТИТЬ +$" + CheatMoney.ToString("N0"), false, true, 22))
        {
            gm.player.money = Mathf.Min(MaxCheatMoney, gm.player.money + CheatMoney);
            Sfx.Play2D("buy", 0.7f);
        }

        var items = WeaponDB.Shop[buyCat];
        float ix = r.x + 360, iy = r.y + 95, iw = 450, ih = 162;
        for (int i = 0; i < items.Length; i++)
        {
            var d = WeaponDB.Get(items[i]);
            var ir = new Rect(ix + (i % 2) * (iw + 20), iy + (i / 2) * (ih + 14), iw, ih);
            int price = gm.player.Cost(d);
            bool locked = gm.player.Locked(d);
            bool owned = !locked && ((d.IsGun && gm.player.slots[d.slot]?.def == d) || (d.type == WType.Gear && price <= 0));
            bool afford = gm.player.money >= price && !owned && !locked;
            bool hover = ir.Contains(Event.current.mousePosition);
            Fill(ir, owned ? new Color(0.12f, 0.25f, 0.12f, 0.9f) : !afford ? new Color(0.12f, 0.12f, 0.12f, 0.9f) : hover ? new Color(0.25f, 0.28f, 0.33f, 0.95f) : new Color(0.15f, 0.17f, 0.21f, 0.95f));
            if (hover && afford) Fill(new Rect(ir.x, ir.y, 4, ih), Accent);
            Color tc = afford || owned ? Color.white : new Color(1, 1, 1, 0.4f);
            Txt(new Rect(ir.x + 20, ir.y + 12, iw - 160, 40), d.name, St(30, TextAnchor.MiddleLeft, true), tc);
            if (locked) Txt(new Rect(ir.xMax - 260, ir.y + 12, 240, 40), "◆ АРСЕНАЛ", St(24, TextAnchor.MiddleRight, true), Crystal);
            else Txt(new Rect(ir.xMax - 160, ir.y + 12, 140, 40), owned ? "ЕСТЬ" : "$" + price, St(30, TextAnchor.MiddleRight, true), owned ? Green : afford ? Green : Red);
            if (d.id == "kevlar" && !owned && gm.player.armor > 0) Txt(new Rect(ir.x + 20, ir.yMax - 34, 300, 26), "докупка до " + (int)gm.player.MaxArmor, St(18, TextAnchor.MiddleLeft, true), Blue);
            var ds = St(18, TextAnchor.UpperLeft); ds.wordWrap = true;
            Txt(new Rect(ir.x + 20, ir.y + 52, iw - 40, 44), d.desc ?? "", ds, new Color(tc.r, tc.g, tc.b, tc.a * 0.8f));
            ds.wordWrap = false;
            if (d.IsGun)
            {
                StatBar(ir.x + 20, ir.y + 96, "Урон", d.damage * d.pellets / 150f, tc);
                StatBar(ir.x + 20, ir.y + 116, "Темп", Mathf.Clamp01(0.1f / d.rate * 0.6f), tc);
                StatBar(ir.x + 20, ir.y + 136, "Точность", Mathf.Clamp01(1f - d.spread * 60f - d.recoil * 25f), tc);
                Txt(new Rect(ir.xMax - 180, ir.y + 110, 160, 40), d.mag + " / " + d.reserve, St(22, TextAnchor.MiddleRight, true), new Color(tc.r, tc.g, tc.b, 0.7f));
            }
            if (GUI.Button(ir, GUIContent.none, GUIStyle.none) && afford) gm.BuyItem(d.id);
        }
        // что есть
        string inv = "Сейчас: " + string.Join(", ", gm.player.slots.Where(s => s != null).Select(s => s.def.name)) +
                     (gm.player.nades.Count > 0 ? ", " + string.Join(" ", gm.player.nades.Select(NadeShort)) : "") +
                     (gm.player.armor > 0 ? ", броня " + Mathf.CeilToInt(gm.player.armor) : "") + (gm.player.helmet ? " + шлем" : "");
        Txt(new Rect(r.x + 30, r.yMax - 50, w - 60, 34), inv, St(20, TextAnchor.MiddleLeft), new Color(1, 1, 1, 0.7f));
    }

    void StatBar(float x, float y, string name, float v, Color tc)
    {
        Txt(new Rect(x, y, 110, 20), name, St(16, TextAnchor.MiddleLeft), new Color(tc.r, tc.g, tc.b, tc.a * 0.7f));
        Fill(new Rect(x + 110, y + 6, 160, 8), new Color(1, 1, 1, 0.12f));
        Fill(new Rect(x + 110, y + 6, 160 * Mathf.Clamp01(v), 8), new Color(Accent.r, Accent.g, Accent.b, tc.a));
    }

    // ================== СЧЁТ ==================
    void DrawScores(float top)
    {
        float w = 1100;
        float x = VW / 2 - w / 2, y = top;
        foreach (var t in new[] { Team.Blue, Team.Red })
        {
            var list = gm.chars.Where(c => c.team == t).OrderByDescending(c => c.kills).ThenBy(c => c.deaths).ToList();
            var tc = t == Team.Blue ? Blue : Red;
            float h = 56 + list.Count * 40;
            Fill(new Rect(x, y, w, h), new Color(0.04f, 0.05f, 0.07f, 0.92f));
            Fill(new Rect(x, y, 6, h), tc);
            Txt(new Rect(x + 24, y + 8, 400, 40), U.TeamName(t).ToUpper() + "  " + (t == Team.Blue ? gm.scoreBlue : gm.scoreRed), St(28, TextAnchor.MiddleLeft, true), tc);
            var hs = St(18, TextAnchor.MiddleCenter, true);
            string[] cols = { "УБ", "СМ", "ХС", "ДЕНЬГИ" };
            float[] cx = { x + 640, x + 740, x + 840, x + 970 };
            for (int i = 0; i < cols.Length; i++) Txt(new Rect(cx[i] - 60, y + 14, 120, 30), cols[i], hs, new Color(1, 1, 1, 0.5f));
            float ry = y + 52;
            foreach (var c in list)
            {
                bool me = c == gm.player;
                if (me) Fill(new Rect(x + 6, ry, w - 6, 38), new Color(1, 1, 1, 0.07f));
                Color nc = c.alive ? Color.white : new Color(1, 1, 1, 0.35f);
                Txt(new Rect(x + 24, ry, 400, 38), c.displayName + (me ? "  (ты)" : "") + (c.alive ? "" : "  ☠"), St(22, TextAnchor.MiddleLeft, me), nc);
                var vs = St(22, TextAnchor.MiddleCenter, true);
                Txt(new Rect(cx[0] - 60, ry, 120, 38), c.kills.ToString(), vs, nc);
                Txt(new Rect(cx[1] - 60, ry, 120, 38), c.deaths.ToString(), vs, nc);
                Txt(new Rect(cx[2] - 60, ry, 120, 38), c.headshots.ToString(), vs, nc);
                bool showMoney = gm.player != null && c.team == gm.player.team;
                Txt(new Rect(cx[3] - 60, ry, 120, 38), showMoney ? "$" + c.money : "—", vs, showMoney ? Green : nc);
                ry += 40;
            }
            y += h + 18;
        }
    }

    void DrawMatchOver()
    {
        bool win = gm.player != null && (gm.player.team == Team.Blue ? gm.scoreBlue > gm.scoreRed : gm.scoreRed > gm.scoreBlue);
        Fill(new Rect(0, 0, VW, 280), new Color(0, 0, 0, 0.6f));
        Txt(new Rect(0, 70, VW, 120), win ? "ПОБЕДА!" : "ПОРАЖЕНИЕ", St(110, TextAnchor.MiddleCenter, true), win ? Green : Red);
        Txt(new Rect(0, 190, VW, 60), gm.scoreBlue + " : " + gm.scoreRed + (Profile.matchEarned > 0 ? "      +" + Profile.matchEarned + " ◆" : ""), St(48, TextAnchor.MiddleCenter, true), Color.white);
        if (Btn(new Rect(VW / 2 - 330, VH - 130, 300, 80), "РЕВАНШ", true, true, 32)) gm.StartMatch();
        if (Btn(new Rect(VW / 2 + 30, VH - 130, 300, 80), "В МЕНЮ", false, true, 32)) gm.ToMenu();
    }

    void DrawPause()
    {
        Fill(new Rect(0, 0, VW, VH), new Color(0, 0, 0, 0.6f));
        float cx = VW / 2;
        Txt(new Rect(0, 220, VW, 100), "ПАУЗА", St(80, TextAnchor.MiddleCenter, true), Accent);
        if (Btn(new Rect(cx - 200, 380, 400, 70), "ПРОДОЛЖИТЬ", true, true, 28)) gm.SetPause(false);
        if (Btn(new Rect(cx - 200, 470, 400, 70), "ЗАНОВО", false, true, 28)) gm.StartMatch();
        if (Btn(new Rect(cx - 200, 560, 400, 70), "В МЕНЮ", false, true, 28)) gm.ToMenu();
        if (Btn(new Rect(cx - 200, 650, 400, 70), "ВЫХОД", false, true, 28)) Application.Quit();
        Txt(new Rect(cx - 300, 760, 260, 40), "Чувствительность", St(22, TextAnchor.MiddleLeft, true), Color.white);
        gm.S.sens = GUI.HorizontalSlider(new Rect(cx - 30, 775, 260, 30), gm.S.sens, 0.3f, 6f);
        Txt(new Rect(cx + 250, 760, 80, 40), gm.S.sens.ToString("0.0"), St(22, TextAnchor.MiddleLeft, true), Accent);
    }
}
