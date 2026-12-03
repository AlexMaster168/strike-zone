using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum Phase { Menu, Freeze, Live, End, MatchOver }

public class GameSettings
{
    public int map;
    public Team team = Team.Blue;
    public int diff = 1;
    public int teamSize = 5;
    public float sens = 2f;
    public int roundsToWin = 8;
    public float volume = 0.8f, music = 0.5f;
    public bool autopilot;
}

public class KillEntry { public string killer, victim, weapon; public Team kt, vt; public bool hs, self; public float time; }
public class Pickup { public WeaponInst inst; public GameObject go; public Character ignore; public float ignoreUntil; }

public class GameManager : MonoBehaviour
{
    public static GameManager I;
    public GameSettings S = new GameSettings();

    public Phase phase = Phase.Menu;
    public float timer;
    public int round, scoreBlue, scoreRed;
    int lossBlue, lossRed;
    public float liveStart;
    public bool matchOver;

    public List<Character> chars = new List<Character>();
    public Character player;
    public PlayerController pc;
    public MapDef map;
    public Camera cam, vmCam;
    public float baseFov = 78f;

    public bool buyOpen, paused, showScores, forceScores, cameraOverride;
    public Character spectating;
    public List<Pickup> pickups = new List<Pickup>();
    public List<KillEntry> feed = new List<KillEntry>();

    public string centerMsg = "", subMsg = "";
    public float centerMsgT, shake, hitMarkerT, dmgFlashT, dmgDirT, lastDmgYaw, moneyPopT;
    public bool hitHead;
    public int moneyPop;

    public const float FreezeTime = 15f, RoundTime = 115f, BuyWindow = 20f, EndTime = 5f;
    float spotT, menuT;
    Character hiddenModel;

    static readonly string[] Names =
    {
        "Гром", "Шакал", "Филин", "Кобра", "Бизон", "Ворон", "Сокол", "Рысь", "Медведь", "Тень", "Бармалей", "Кабан",
        "Север", "Дизель", "Гюрза", "Пиранья", "Барс", "Скиф", "Енот", "Хасан", "Борщ", "Кефир", "Тайфун", "Ёрш"
    };

    public Character ViewChar => player == null ? null : player.alive ? player : (spectating != null ? spectating : player);
    public bool CursorLocked { get; private set; }
    public bool InMatch => phase == Phase.Freeze || phase == Phase.Live || phase == Phase.End || phase == Phase.MatchOver;

    // ================== ИНИЦИАЛИЗАЦИЯ ==================
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindFirstObjectByType<GameManager>() == null) new GameObject("Game").AddComponent<GameManager>();
    }

    void Awake()
    {
        if (I != null && I != this) { Destroy(gameObject); return; }
        I = this;
        QualitySettings.shadowDistance = 75f;
        QualitySettings.pixelLightCount = 8;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.antiAliasing = 4;
        QualitySettings.vSyncCount = 1;
        Physics.autoSyncTransforms = true;
        Physics.IgnoreLayerCollision(Layers.Grenade, Layers.Character);
        Physics.IgnoreLayerCollision(Layers.Grenade, Layers.Hitbox);
        Physics.IgnoreLayerCollision(Layers.Grenade, Layers.Smoke);
        Physics.IgnoreLayerCollision(Layers.Grenade, Layers.Grenade);
        Physics.IgnoreLayerCollision(Layers.Character, Layers.Smoke);

        LoadPrefs();
        Profile.Load();
        Mats.Init();
        Sfx.Init(transform);
        Sfx.volume = S.volume;
        gameObject.AddComponent<FX>();
        gameObject.AddComponent<HUD>();

        var cg = new GameObject("Main Camera");
        cg.tag = "MainCamera";
        cam = cg.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 400f;
        cam.fieldOfView = baseFov;
        cam.cullingMask = ~(1 << Layers.ViewModel);
        cam.clearFlags = CameraClearFlags.Skybox;
        cg.AddComponent<AudioListener>();
        var vg = new GameObject("VM Camera");
        vg.transform.SetParent(cg.transform, false);
        vmCam = vg.AddComponent<Camera>();
        vmCam.clearFlags = CameraClearFlags.Depth;
        vmCam.cullingMask = 1 << Layers.ViewModel;
        vmCam.depth = 1;
        vmCam.fieldOfView = 62f;
        vmCam.nearClipPlane = 0.01f;
        vmCam.farClipPlane = 5f;
        var og = new GameObject("Output Camera");
        var outCam = og.AddComponent<Camera>();
        outCam.cullingMask = 0;
        outCam.clearFlags = CameraClearFlags.SolidColor;
        outCam.backgroundColor = Color.black;
        outCam.depth = 10;
        outCam.allowHDR = false;
        outCam.allowMSAA = false;
        og.AddComponent<PostFX>().Init(this);
        Music.volume = S.music;
        gameObject.AddComponent<Music>();

        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-shots" && i + 1 < args.Length) { var d = gameObject.AddComponent<ScreenshotDirector>(); d.dir = args[i + 1]; }
            if (args[i] == "-autotest" && i + 1 < args.Length) { var d = gameObject.AddComponent<ScreenshotDirector>(); d.autotest = float.Parse(args[i + 1]); }
        }

        map = MapDB.All[Mathf.Clamp(S.map, 0, MapDB.All.Count - 1)];
        MapBuilder.Build(map);
    }

    void LoadPrefs()
    {
        S.map = PlayerPrefs.GetInt("map", 0);
        S.team = (Team)PlayerPrefs.GetInt("team", 0);
        S.diff = PlayerPrefs.GetInt("diff", 1);
        S.teamSize = PlayerPrefs.GetInt("size", 5);
        S.sens = PlayerPrefs.GetFloat("sens", 2f);
        S.roundsToWin = PlayerPrefs.GetInt("rounds", 8);
        S.volume = PlayerPrefs.GetFloat("vol", 0.8f);
        S.music = PlayerPrefs.GetFloat("music", 0.5f);
    }

    public void SavePrefs()
    {
        PlayerPrefs.SetInt("map", S.map);
        PlayerPrefs.SetInt("team", (int)S.team);
        PlayerPrefs.SetInt("diff", S.diff);
        PlayerPrefs.SetInt("size", S.teamSize);
        PlayerPrefs.SetFloat("sens", S.sens);
        PlayerPrefs.SetInt("rounds", S.roundsToWin);
        PlayerPrefs.SetFloat("vol", S.volume);
        PlayerPrefs.SetFloat("music", S.music);
        Music.volume = S.music;
        PlayerPrefs.Save();
        Sfx.volume = S.volume;
    }

    // ================== МАТЧ ==================
    public void PreviewMap(int i)
    {
        S.map = i;
        map = MapDB.All[i];
        MapBuilder.Build(map);
    }

    public void StartMatch()
    {
        Cleanup();
        SavePrefs();
        matchOver = false;
        paused = false;
        Time.timeScale = 1f;
        map = MapDB.All[Mathf.Clamp(S.map, 0, MapDB.All.Count - 1)];
        MapBuilder.Build(map);
        SpawnMapItems();
        Profile.matchEarned = 0;

        var names = Names.ToList();
        U.Shuffle(names);
        int ni = 0;
        player = CreateChar(S.team, "Лёха", false, true);
        player.autopilot = S.autopilot;
        pc = player.gameObject.AddComponent<PlayerController>();
        pc.Init(player);
        for (int i = 0; i < S.teamSize - 1; i++) CreateChar(S.team, names[ni++], true, false);
        for (int i = 0; i < S.teamSize; i++) CreateChar(U.Other(S.team), names[ni++], true, false);

        round = 0; scoreBlue = scoreRed = 0; lossBlue = lossRed = 0;
        feed.Clear();
        foreach (var c in chars) { c.money = 800; c.kills = c.deaths = c.headshots = 0; c.alive = false; }
        StartRound();
    }

    Character CreateChar(Team t, string n, bool bot, bool isPlayer)
    {
        var go = new GameObject(n);
        var c = go.AddComponent<Character>();
        c.Setup(t, n, bot, isPlayer);
        chars.Add(c);
        return c;
    }

    public void ToMenu()
    {
        Cleanup();
        SetPause(false);
        phase = Phase.Menu;
        matchOver = false;
        buyOpen = false;
        S.autopilot = false;
    }

    public void Cleanup()
    {
        foreach (var c in chars) if (c) Destroy(c.gameObject);
        chars.Clear();
        player = null; pc = null; spectating = null; hiddenModel = null;
        ClearRoundStuff();
    }

    void ClearRoundStuff()
    {
        foreach (var p in pickups) if (p.go) Destroy(p.go);
        pickups.Clear();
        foreach (var g in Grenade.All.ToArray()) if (g) Destroy(g.gameObject);
        foreach (var s in SmokeCloud.All.ToArray()) if (s) Destroy(s.gameObject);
        foreach (var f in FireArea.All.ToArray()) if (f) Destroy(f.gameObject);
        FX.ClearAll();
    }

    void SpawnMapItems()
    {
        var pts = map.points;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 p = pts[i];
            if (i % 2 == 0) MapItem.Spawn(ItemKind.Medkit, p + new Vector3(1.4f, 0, 0.6f), 50, false, true);
            if (i % 3 == 1) MapItem.Spawn(ItemKind.Armor, p + new Vector3(-1.4f, 0, -0.6f), 100, false, true);
        }
    }

    /// <summary>Бонус за проигранный раунд: 1900, +500 за каждое поражение подряд, максимум 3400. Чтобы после пистолетки можно было отыграться.</summary>
    public const int LossBonus = 1900, MaxLossBonus = 3400;

    public Vector3 SpawnCenter(Team t) => t == Team.Blue ? map.blueSpawn : map.redSpawn;

    void StartRound()
    {
        round++;
        ClearRoundStuff();
        foreach (var it in MapItem.All.ToArray()) if (it) it.Reset();
        foreach (var t in new[] { Team.Blue, Team.Red })
        {
            var list = chars.Where(c => c.team == t).ToList();
            Vector3 center = SpawnCenter(t);
            float yaw = U.YawTo(center, Vector3.zero);
            for (int i = 0; i < list.Count; i++)
            {
                var c = list[i];
                Vector3 p = center + new Vector3((i - (list.Count - 1) / 2f) * 2.5f, 0.1f, 0);
                bool keep = c.alive && round > 1;
                c.ResetForRound(p, yaw, keep);
            }
        }
        foreach (var c in chars) c.brain.OnRoundStart();
        phase = Phase.Freeze;
        timer = FreezeTime;
        buyOpen = false;
        spectating = null;
        Msg("РАУНД " + round, "Закупка — B   |   " + U.TeamName(Team.Blue) + " " + scoreBlue + " : " + scoreRed + " " + U.TeamName(Team.Red), 3f);
    }

    void EndRound(Team w, string reason)
    {
        if (phase != Phase.Live) return;
        phase = Phase.End;
        timer = EndTime;
        if (w == Team.Blue) { scoreBlue++; lossBlue = 0; lossRed++; } else { scoreRed++; lossRed = 0; lossBlue++; }
        foreach (var c in chars)
        {
            int bonus = c.team == w ? 3250 : Mathf.Min(LossBonus + 500 * ((c.team == Team.Blue ? lossBlue : lossRed) - 1), MaxLossBonus);
            c.money = Mathf.Max(c.money, Mathf.Min(16000, c.money + bonus));
        }
        bool pw = player != null && w == player.team;
        if (pw && !S.autopilot) Profile.Earn(Profile.RewardRound);
        Msg(pw ? "РАУНД ВЗЯЛИ!" : "РАУНД ПРОИГРАН", U.TeamName(w) + " — " + reason, EndTime);
        Sfx.Play2D(pw ? "win" : "lose", 0.8f);
        if (scoreBlue >= S.roundsToWin || scoreRed >= S.roundsToWin)
        {
            matchOver = true;
            bool won = player != null && (player.team == Team.Blue ? scoreBlue > scoreRed : scoreRed > scoreBlue);
            if (!S.autopilot) Profile.Earn(won ? Profile.RewardWin : Profile.RewardLoss);
        }
    }

    public int Alive(Team t)
    {
        int n = 0;
        foreach (var c in chars) if (c.alive && c.team == t) n++;
        return n;
    }

    public void Msg(string a, string b, float t)
    {
        centerMsg = a; subMsg = b; centerMsgT = t;
    }

    // ================== UPDATE ==================
    void Update()
    {
        float dt = Time.deltaTime;
        HandleKeys();
        UpdateCursor();
        if (phase == Phase.Menu || paused) return;

        timer -= dt;
        shake = Mathf.Max(0, shake - dt * 2f);
        centerMsgT -= dt; hitMarkerT -= dt; dmgFlashT -= dt; dmgDirT -= dt; moneyPopT -= dt;

        switch (phase)
        {
            case Phase.Freeze:
                if (timer <= 0) { phase = Phase.Live; timer = RoundTime; liveStart = Time.time; Msg("В БОЙ!", "", 1.2f); Sfx.Play2D("go", 0.6f); }
                break;
            case Phase.Live:
                int ab = Alive(Team.Blue), ar = Alive(Team.Red);
                if (ab == 0 || ar == 0) EndRound(ab == 0 ? Team.Red : Team.Blue, "противник уничтожен");
                else if (timer <= 0)
                {
                    float hb = chars.Where(c => c.alive && c.team == Team.Blue).Sum(c => c.hp), hr = chars.Where(c => c.alive && c.team == Team.Red).Sum(c => c.hp);
                    EndRound(ab != ar ? (ab > ar ? Team.Blue : Team.Red) : (hb >= hr ? Team.Blue : Team.Red), "время вышло, у них больше живых");
                }
                break;
            case Phase.End:
                if (timer <= 0)
                {
                    if (matchOver) { phase = Phase.MatchOver; Sfx.Play2D(player != null && (player.team == Team.Blue ? scoreBlue > scoreRed : scoreRed > scoreBlue) ? "win" : "lose"); }
                    else StartRound();
                }
                break;
        }
        if (buyOpen && (player == null || !CanBuy(player))) buyOpen = false;
        UpdatePickups();
        UpdateSpotting(dt);
        feed.RemoveAll(k => Time.time - k.time > 7f);
    }

    void HandleKeys()
    {
        if (phase == Phase.Menu) return;
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (buyOpen) buyOpen = false;
            else if (phase != Phase.MatchOver) SetPause(!paused);
        }
        if (paused) return;
        showScores = Input.GetKey(KeyCode.Tab);
        if (Input.GetKeyDown(KeyCode.B) && player != null)
        {
            if (buyOpen) buyOpen = false;
            else if (CanBuy(player)) buyOpen = true;
            else Msg("", "Закупка недоступна: только на спавне и в первые " + (int)BuyWindow + " сек раунда", 1.5f);
        }
        if (player != null && !player.alive && Input.GetMouseButtonDown(0)) NextSpectate();
    }

    public void SetPause(bool p)
    {
        paused = p;
        Time.timeScale = p ? 0f : 1f;
    }

    void UpdateCursor()
    {
        bool lockIt = (phase == Phase.Freeze || phase == Phase.Live || phase == Phase.End) && !paused && !buyOpen && !S.autopilot && Application.isFocused;
        CursorLocked = lockIt;
        Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !lockIt;
    }

    public bool CanBuy(Character c)
    {
        if (c == null || !c.alive) return false;
        bool time = phase == Phase.Freeze || (phase == Phase.Live && Time.time - liveStart < BuyWindow);
        return time && U.HDist(c.Pos, SpawnCenter(c.team)) < 14f && Mathf.Abs(c.Pos.y) < 2f;
    }

    public void BuyItem(string id)
    {
        if (!CanBuy(player)) return;
        if (player.Buy(WeaponDB.Get(id))) Sfx.Play2D("buy", 0.6f);
        else Sfx.Play2D("empty", 0.5f);
    }

    void UpdateSpotting(float dt)
    {
        spotT -= dt;
        if (spotT > 0 || player == null || !player.alive) return;
        spotT = 0.2f;
        Vector3 eye = player.EyePos;
        foreach (var e in chars)
        {
            if (!e.alive || e.team == player.team) continue;
            float ang = Mathf.Abs(Mathf.DeltaAngle(player.yaw, U.YawTo(eye, e.Chest)));
            if (ang > 60f) continue;
            if (!Physics.Linecast(eye, e.Chest, Layers.SightMask, QueryTriggerInteraction.Collide)) e.spottedTime = Time.time;
        }
    }

    // ================== ПОДБОР / ДРОП ==================
    public void DropWeapon(Character c, int slot, bool thrown)
    {
        var w = c.slots[slot];
        if (w == null || slot >= 2) return;
        c.slots[slot] = null;
        var go = GunModel.Build(w.def, Layers.Pickup);
        Vector3 from = c.Chest;
        Vector3 p = from;
        if (thrown)
        {
            Vector3 dir = c.AimDir; dir.y = Mathf.Max(dir.y, -0.2f);
            p = Physics.Raycast(from, dir, out var hw, 1.6f, Layers.WorldMask) ? hw.point - dir * 0.3f : from + dir * 1.6f;
        }
        if (Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out var h, 8f, Layers.WorldMask)) p = h.point + Vector3.up * 0.06f;
        go.transform.position = p;
        go.transform.rotation = Quaternion.Euler(0, Random.Range(0, 360f), 90f);
        pickups.Add(new Pickup { inst = w, go = go, ignore = c, ignoreUntil = Time.time + 1.5f });
        if (c.curSlot == slot && c.alive) c.SwitchTo(c.BestSlot(), true);
    }

    void UpdatePickups()
    {
        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            var p = pickups[i];
            if (!p.go) { pickups.RemoveAt(i); continue; }
            foreach (var c in chars)
            {
                if (!c.alive || (c == p.ignore && Time.time < p.ignoreUntil)) continue;
                int slot = p.inst.def.slot;
                if (c.slots[slot] != null) continue;
                if (U.HDist(c.Pos, p.go.transform.position) > 1.1f || Mathf.Abs(c.Pos.y - p.go.transform.position.y) > 1.6f) continue;
                c.slots[slot] = p.inst;
                Destroy(p.go);
                pickups.RemoveAt(i);
                if (c == player) Sfx.Play2D("pickup");
                if (slot < c.curSlot || c.Cur == null || c.curSlot == 2) c.SwitchTo(slot, true);
                break;
            }
        }
    }

    public Pickup UsablePickup(Character c)
    {
        Pickup best = null;
        float bd = 2.4f;
        foreach (var p in pickups)
        {
            if (!p.go) continue;
            Vector3 to = p.go.transform.position - c.EyePos;
            float d = to.magnitude;
            if (d < bd && Vector3.Dot(to.normalized, c.AimDir) > 0.55f) { bd = d; best = p; }
        }
        return best;
    }

    public void TryUse(Character c)
    {
        var p = UsablePickup(c);
        if (p == null) return;
        int slot = p.inst.def.slot;
        if (c.slots[slot] != null) DropWeapon(c, slot, false);
        c.slots[slot] = p.inst;
        Destroy(p.go);
        pickups.Remove(p);
        c.SwitchTo(slot, true);
        Sfx.Play2D("pickup");
    }

    // ================== СОБЫТИЯ ==================
    public void OnShot(Character c, WeaponDef d)
    {
        bool fp = c == ViewChar;
        if (fp) Sfx.Play2D(d.snd, d.type == WType.Knife ? 0.6f : 0.75f, Random.Range(0.96f, 1.04f));
        else Sfx.Play(d.snd, c.MuzzlePos(), d.type == WType.Knife ? 0.5f : 1f, 0.05f, d.type == WType.Knife ? 15f : 130f);
        if (d.IsGun) c.model.MuzzleFlash();
        if (c == player && pc) pc.OnShot(d);
        float hear = d.type == WType.Knife ? 6f : 45f;
        foreach (var b in chars)
            if (b.alive && b.team != c.team && b.brain && (b.Pos - c.Pos).sqrMagnitude < hear * hear) b.brain.OnHear(c, 5f);
    }

    public void OnBulletPass(Character shooter, Vector3 a, Vector3 b)
    {
        // пули, свистящие мимо, тоже выдают стрелка
        foreach (var e in chars)
        {
            if (!e.alive || e.team == shooter.team || !e.brain) continue;
            Vector3 p = e.EyePos;
            Vector3 ab = b - a;
            float t = Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
            if ((a + ab * t - p).sqrMagnitude < 9f) e.brain.OnHear(shooter, 4f);
        }
    }

    public void OnStep(Character c)
    {
        if (c == ViewChar) Sfx.Play2D("step", 0.18f, Random.Range(0.9f, 1.1f));
        else Sfx.Play("step", c.Pos, 0.6f, 0.1f, 22f);
        foreach (var b in chars)
            if (b.alive && b.team != c.team && b.brain && (b.Pos - c.Pos).sqrMagnitude < 14f * 14f) b.brain.OnHear(c, 2f);
    }

    public void OnReload(Character c)
    {
        if (c == ViewChar) Sfx.Play2D("reload", 0.5f);
        else Sfx.Play("reload", c.Pos, 0.6f, 0.05f, 15f);
    }

    public void OnHealStart(Character c)
    {
        if (c == ViewChar) Sfx.Play2D("pickup", 0.6f, 0.8f);
    }

    public void OnHealed(Character c, int amount)
    {
        if (c == ViewChar) { Sfx.Play2D("buy", 0.5f, 1.3f); Msg("", "+" + amount + " HP", 1f); }
    }

    public void OnItemTaken(Character c, MapItem it)
    {
        if (c == ViewChar)
        {
            Sfx.Play2D("pickup", 0.7f);
            Msg("", it.kind == ItemKind.Medkit ? "+" + (int)it.amount + " HP" : "Броня " + Mathf.CeilToInt(c.armor) + (it.helmet ? " + шлем" : ""), 1.2f);
        }
        else Sfx.Play("pickup", c.Pos, 0.6f, 0.05f, 20f);
    }

    public void OnEmpty(Character c) { if (c == ViewChar) Sfx.Play2D("empty", 0.6f); }
    public void OnScope(Character c) { if (c == ViewChar) Sfx.Play2D("scope", 0.6f); }
    public void OnThrow(Character c) { if (c == ViewChar) Sfx.Play2D("throw", 0.6f); else Sfx.Play("throw", c.Pos, 0.6f, 0.1f, 20f); }

    public void OnDamage(Character v, Character atk, float dmg, HitPart part, WeaponDef w, Vector3 dir)
    {
        if (atk == player && v != player && player != null)
        {
            hitMarkerT = 0.25f;
            hitHead = part == HitPart.Head && w.type != WType.Knife && w.type != WType.Grenade;
            Sfx.Play2D(hitHead ? "headshot" : "hit", hitHead ? 0.5f : 0.6f);
        }
        if (v == ViewChar)
        {
            dmgFlashT = 0.35f;
            shake = Mathf.Max(shake, 0.25f);
            if (atk != null && atk != v) { lastDmgYaw = U.YawTo(v.Pos, atk.Pos); dmgDirT = 1.3f; }
        }
        Sfx.Play("flesh", v.Chest, 0.7f, 0.1f, 30f);
    }

    public void OnKill(Character v, Character k, WeaponDef w, bool hs)
    {
        feed.Add(new KillEntry { killer = k ? k.displayName : "", victim = v.displayName, weapon = w.name, kt = k ? k.team : v.team, vt = v.team, hs = hs, self = k == v || k == null, time = Time.time });
        if (feed.Count > 6) feed.RemoveAt(0);
        if (k != null && k != v && k.team != v.team)
        {
            k.kills++;
            k.roundKills++;
            if (hs) k.headshots++;
            k.money = Mathf.Max(k.money, Mathf.Min(16000, k.money + w.reward));
            if (k == player)
            {
                Sfx.Play2D("kill", 0.6f); moneyPop = w.reward; moneyPopT = 1.5f;
                if (!S.autopilot) Profile.Earn(Profile.RewardKill + (hs ? Profile.RewardHS : 0));
            }
        }
        int ds = v.slots[0] != null ? 0 : (v.slots[1] != null ? 1 : -1);
        if (ds >= 0) DropWeapon(v, ds, false);
        // с трупа падает его броник (сколько осталось) и аптечка
        if (v.armor > 1f) MapItem.Spawn(ItemKind.Armor, v.Pos + new Vector3(0.6f, 0, 0.4f), v.armor, v.helmet, false);
        if (v.medkits > 0) MapItem.Spawn(ItemKind.Medkit, v.Pos + new Vector3(-0.6f, 0, -0.4f), 50, false, false);
        Sfx.Play("death", v.Chest, 0.8f, 0.1f, 40f);
        if (v == player) { buyOpen = false; spectating = null; NextSpectate(); }
        if (spectating == v) NextSpectate();
    }

    void NextSpectate()
    {
        if (player == null) return;
        var list = chars.Where(c => c.alive && c != player && c.team == player.team).ToList();
        if (list.Count == 0) list = chars.Where(c => c.alive && c != player).ToList();
        if (list.Count == 0) { spectating = null; return; }
        int i = spectating != null ? list.IndexOf(spectating) : -1;
        spectating = list[(i + 1) % list.Count];
    }

    // ================== КАМЕРА ==================
    void LateUpdate()
    {
        if (cameraOverride) return;
        if (phase == Phase.Menu || player == null)
        {
            menuT += Time.unscaledDeltaTime * 0.06f;
            float r = Mathf.Max(map.W, map.D) * 0.62f;
            cam.transform.position = new Vector3(Mathf.Cos(menuT) * r, 26f, Mathf.Sin(menuT) * r);
            cam.transform.LookAt(new Vector3(0, -2, 0));
            cam.fieldOfView = 60f;
            SetHidden(null);
            return;
        }
        if (!player.alive && (spectating == null || !spectating.alive)) NextSpectate();
        var v = ViewChar;
        SetHidden(v);
        Vector3 shakeOff = shake > 0 ? Random.insideUnitSphere * shake * 0.06f : Vector3.zero;
        cam.transform.position = v.EyePos + shakeOff;
        cam.transform.rotation = v.AimRot;
        float fov = baseFov;
        var d = v.CurDef;
        if (v.alive && v.scoped && d != null && d.IsSniper) fov = d.scopeFov[Mathf.Clamp(v.scopeLevel - 1, 0, d.scopeFov.Length - 1)];
        cam.fieldOfView = fov;
    }

    void SetHidden(Character c)
    {
        if (hiddenModel == c) return;
        if (hiddenModel) hiddenModel.model.SetFirstPersonHidden(false);
        hiddenModel = c;
        if (c) c.model.SetFirstPersonHidden(true);
    }

    void OnApplicationQuit() => SavePrefs();
}
