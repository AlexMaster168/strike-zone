using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

/// <summary>ИИ бота. Управляет Character так же, как игрок: поворот, движение, TryFire.</summary>
public class BotBrain : MonoBehaviour
{
    struct Diff { public float react, err, minErr, decay, turn, head, comp; public int bMin, bMax; }
    static readonly Diff[] D =
    {
        new Diff { react = 0.6f,  err = 7f,   minErr = 1.4f, decay = 1.4f, turn = 260f, head = 0.08f, comp = 0.2f, bMin = 2, bMax = 4 },
        new Diff { react = 0.36f, err = 4f,   minErr = 0.6f, decay = 2.6f, turn = 460f, head = 0.25f, comp = 0.5f, bMin = 3, bMax = 6 },
        new Diff { react = 0.2f,  err = 2.2f, minErr = 0.25f, decay = 4.5f, turn = 760f, head = 0.45f, comp = 0.8f, bMin = 3, bMax = 8 },
    };

    Character c;
    public Character target;
    float senseT, reactT, errYaw, errPitch, burstPause, strafeT, repathT, stuckT, nadeT, holdT, alertT;
    int burstLeft, strafeDir, stuckCount, routeIdx;
    bool aimHead, crouchPref, wantedMove;
    Vector3 lastSeen, alertPos, lastPos, pathGoal = new Vector3(9999, 0, 9999);
    public float lastSeenT = -99;
    NavMeshPath path;
    Vector3[] corners = new Vector3[0];
    int cornerIdx;
    readonly List<Vector3> route = new List<Vector3>();
    float aggr;

    void Awake()
    {
        c = GetComponent<Character>();
        path = new NavMeshPath();
    }

    public void OnRoundStart()
    {
        target = null;
        lastSeenT = -99;
        alertT = 0;
        corners = new Vector3[0];
        pathGoal = new Vector3(9999, 0, 9999);
        aggr = Random.value;
        holdT = Random.value < 0.35f ? Random.Range(4f, 16f) : 0;
        crouchPref = Random.value < 0.4f;
        nadeT = Random.Range(2f, 5f);
        BuildRoute();
        if (c.Controlled) Buy();
    }

    void BuildRoute()
    {
        route.Clear();
        var pts = GameManager.I.map.points;
        int n = Random.Range(1, 3);
        for (int i = 0; i < n; i++) route.Add(U.Pick(pts));
        route.Add(GameManager.I.SpawnCenter(U.Other(c.team)) + new Vector3(Random.Range(-6f, 6f), 0, 0));
        routeIdx = 0;
    }

    // ================== ЗАКУПКА ==================
    void Buy()
    {
        var gm = GameManager.I;
        if (c.slots[0] == null)
        {
            // АК и M4 доступны обеим командам: раньше АК был только у красных, это давало им фору
            float r = Random.value;
            string rifle = Random.value < 0.5f ? "ak47" : "m4";
            if (c.money < WeaponDB.Get(rifle).price + 1000) rifle = "ak47";
            if (c.money >= 4750 + 1000 && r < 0.2f) c.Buy(WeaponDB.Get("awm"));
            else if (c.money >= 5200 + 1500 && r < 0.3f) c.Buy(WeaponDB.Get("m249"));
            else if (c.money >= WeaponDB.Get(rifle).price + 1000) c.Buy(WeaponDB.Get(rifle));
            else if (c.money >= 2000 + 650 && r < 0.6f) c.Buy(WeaponDB.Get("g36"));
            else if (c.money >= 1700 + 650 && r < 0.3f) c.Buy(WeaponDB.Get("scout"));
            else if (c.money >= 2350 + 650 && r < 0.4f) c.Buy(WeaponDB.Get("p90"));
            else if (c.money >= 1500 + 650) c.Buy(WeaponDB.Get(r < 0.3f ? "shot" : "mp5"));
            // форс-бай после проигрыша: ПП/дробовик + броник, а не пистолет против винтовок
            else if (c.money >= 1100 + 650 && gm.round > 1) c.Buy(WeaponDB.Get(c.money >= 1500 + 650 && r > 0.35f ? "mp5" : "shot"));
            else if (c.money >= 700 && gm.round > 1 && r < 0.5f) c.Buy(WeaponDB.Get("d50"));
        }
        if (c.money >= 1000 && !c.helmet) c.Buy(WeaponDB.Get("kevhelm"));
        else if (c.money >= 650 && c.armor < 50) c.Buy(WeaponDB.Get("kevlar"));
        if (c.money >= 1200 && Random.value < 0.4f) c.Buy(WeaponDB.Get("medkit"));
        string[] nn = { "he", "flash", "smoke", "molotov" };
        for (int i = 0; i < 3 && c.money >= 400; i++)
            if (Random.value < 0.55f) c.Buy(WeaponDB.Get(U.Pick(nn)));
        c.SwitchTo(c.BestSlot(), true);
    }

    // ================== СОБЫТИЯ ==================
    public void OnHurt(Character atk)
    {
        if (atk == null || target != null) return;
        alertPos = atk.Pos;
        alertT = 4f;
        lastSeen = atk.Pos;
        lastSeenT = Time.time - 0.5f;
    }

    public void OnHear(Character src, float alert)
    {
        if (target != null) return;
        alertPos = src.Pos + Random.insideUnitSphere * 2f;
        alertPos.y = src.Pos.y;
        alertT = Mathf.Max(alertT, alert);
    }

    // ================== UPDATE ==================
    void Update()
    {
        if (!c.alive || !c.Controlled) return;
        var gm = GameManager.I;
        if (gm.phase != Phase.Live && gm.phase != Phase.Freeze && gm.phase != Phase.End) return;
        float dt = Time.deltaTime;
        bool frozen = gm.phase == Phase.Freeze;
        var d = D[Mathf.Clamp(gm.S.diff, 0, 2)];

        // ---- восприятие ----
        senseT -= dt;
        if (senseT <= 0)
        {
            senseT = Random.Range(0.08f, 0.14f);
            var t = c.flashT > 0.4f ? null : FindTarget();
            if (t != target && t != null)
            {
                reactT = d.react * Random.Range(0.75f, 1.3f) * (Time.time - c.lastHurtTime < 1.5f || alertT > 0 ? 0.65f : 1f);
                errYaw = Random.Range(-1f, 1f) * d.err;
                errPitch = Random.Range(-1f, 1f) * d.err * 0.5f;
                aimHead = Random.value < d.head;
                burstLeft = Random.Range(d.bMin, d.bMax + 1);
                // дым между нами, если цель далеко
                if (!frozen && c.nades.Contains(NadeKind.Smoke) && Vector3.Distance(c.Pos, t.Pos) > 22f && Random.value < 0.25f)
                    ThrowAt(NadeKind.Smoke, Vector3.Lerp(c.Pos, t.Pos, 0.45f));
            }
            target = t;
            if (target != null) { lastSeen = target.Pos; lastSeenT = Time.time; target.spottedTime = Time.time; }
        }
        if (target != null && !target.alive) target = null;
        alertT -= dt;

        ManageWeapon();
        if (target == null && c.medkits > 0 && c.hp < 55 && Time.time - lastSeenT > 1f) c.UseMedkit();
        var def = c.CurDef;

        // ---- прицеливание ----
        float wantYaw = c.yaw, wantPitch = 0f, trueYaw = 0, truePitch = 0, dist = 0;
        Vector3 eye = c.EyePos;
        if (target != null)
        {
            Vector3 aim = aimHead ? target.Head : target.Chest;
            aim += target.hVel * 0.05f;
            dist = Vector3.Distance(eye, aim);
            errYaw *= Mathf.Exp(-dt * d.decay);
            errPitch *= Mathf.Exp(-dt * d.decay);
            trueYaw = U.YawTo(eye, aim);
            truePitch = U.PitchTo(eye, aim);
            float jit = d.minErr;
            if (c.flashT > 0) jit += 15f;
            wantYaw = trueYaw + errYaw + Random.Range(-jit, jit) - c.punchY * d.comp;
            wantPitch = truePitch + errPitch + Random.Range(-jit, jit) * 0.5f - c.punchP * d.comp;
        }
        else if (Time.time - lastSeenT < 3f) { wantYaw = U.YawTo(c.Pos, lastSeen); wantPitch = U.PitchTo(eye, lastSeen + Vector3.up * 1.4f) * 0.5f; }
        else if (alertT > 0) wantYaw = U.YawTo(c.Pos, alertPos);
        else if (c.hVel.sqrMagnitude > 1f) wantYaw = Mathf.Atan2(c.hVel.x, c.hVel.z) * Mathf.Rad2Deg + Mathf.Sin(Time.time * 0.9f + aggr * 10) * 25f;

        float maxTurn = d.turn * dt * (c.flashT > 0 ? 0.3f : 1f);
        c.yaw += Mathf.Clamp(Mathf.DeltaAngle(c.yaw, wantYaw) * Mathf.Min(1, dt * 14f), -maxTurn, maxTurn);
        c.pitch += Mathf.Clamp((wantPitch - c.pitch) * Mathf.Min(1, dt * 14f), -maxTurn, maxTurn);
        c.pitch = Mathf.Clamp(c.pitch, -80, 80);

        // ---- стрельба ----
        reactT -= dt;
        burstPause -= dt;
        if (target != null && !frozen && reactT <= 0 && c.flashT < 0.5f && def != null)
        {
            float off = Mathf.Abs(Mathf.DeltaAngle(c.yaw + c.punchY, trueYaw)) + Mathf.Abs(c.pitch + c.punchP - truePitch);
            float tol = Mathf.Atan2(0.3f, dist) * Mathf.Rad2Deg + 0.6f;
            if (def.IsSniper) tol *= 0.6f;
            if (def.type == WType.Shotgun) tol *= 1.6f;
            if (def.type == WType.Knife)
            {
                if (dist < 2.1f && off < 30f) c.TryFire(true);
            }
            else if (def.IsSniper)
            {
                if (!c.scoped && c.reloadT <= 0 && c.switchT <= 0) { c.scoped = true; c.scopeLevel = 1; }
                if (off < tol && c.hVel.magnitude < 1.2f) c.TryFire(true);
            }
            else if (off < tol && burstPause <= 0)
            {
                if (c.TryFire(true))
                {
                    if (def.auto)
                    {
                        if (--burstLeft <= 0)
                        {
                            burstPause = dist > 22 ? Random.Range(0.3f, 0.55f) : dist > 10 ? Random.Range(0.15f, 0.3f) : Random.Range(0.04f, 0.12f);
                            burstLeft = Random.Range(d.bMin, d.bMax + 1) * (dist < 8 ? 2 : 1);
                        }
                    }
                    else burstPause = Random.Range(0.05f, 0.2f) + (def.type == WType.Deagle ? 0.25f : 0);
                }
            }
        }
        if (target == null && c.scoped && Time.time - lastSeenT > 3f) c.scoped = false;

        // ---- гранаты ----
        nadeT -= dt;
        if (nadeT <= 0)
        {
            nadeT = Random.Range(1.5f, 3f);
            if (!frozen && target == null && c.nades.Count > 0 && Time.time - lastSeenT > 1f && Time.time - lastSeenT < 8f)
            {
                float dd = Vector3.Distance(c.Pos, lastSeen);
                if (dd > 7f && dd < 32f && Random.value < 0.5f)
                {
                    NadeKind k = NadeKind.None;
                    foreach (var p in new[] { NadeKind.HE, NadeKind.Molotov, NadeKind.Flash })
                        if (c.nades.Contains(p) && (k == NadeKind.None || Random.value < 0.4f)) k = p;
                    if (k != NadeKind.None) ThrowAt(k, lastSeen);
                }
            }
        }

        // ---- движение ----
        Vector3 wish = Vector3.zero;
        bool walk = false, crouch = false, jump = false;
        wantedMove = false;
        if (!frozen)
        {
            if (target != null)
            {
                float hd = U.HDist(c.Pos, target.Pos);
                bool smg = def != null && (def.type == WType.SMG || def.type == WType.P90 || def.type == WType.Shotgun || def.type == WType.Pistol);
                if (def != null && def.type == WType.Knife) { wish = PathDir(target.Pos, dt); wantedMove = true; }
                else if (def != null && (def.IsSniper || (hd > 16f && !smg))) crouch = crouchPref && hd > 14f;
                else
                {
                    strafeT -= dt;
                    if (strafeT <= 0) { strafeT = Random.Range(0.25f, 0.7f); strafeDir = Random.Range(-1, 2); }
                    Vector3 to = target.Pos - c.Pos; to.y = 0; to.Normalize();
                    Vector3 side = Vector3.Cross(Vector3.up, to);
                    wish = side * strafeDir;
                    if (def != null && def.type == WType.Shotgun && hd > 7f) wish += to * 0.8f;
                    walk = strafeDir == 0;
                }
            }
            else
            {
                Vector3 goal;
                bool hunt = gm.phase == Phase.Live && (gm.timer < 50f || gm.Alive(U.Other(c.team)) <= 1);
                if (Time.time - lastSeenT < 7f && aggr > 0.3f) goal = lastSeen;
                else if (alertT > 0 && aggr > 0.35f) goal = alertPos;
                else if (NeedItem(out var itemPos)) goal = itemPos;
                else if (hunt && Nearest(out var e)) goal = e.Pos;
                else
                {
                    if (routeIdx < route.Count && U.HDist(c.Pos, route[routeIdx]) < 2.5f)
                    {
                        if (routeIdx == 0 && holdT > 0) holdT -= dt;
                        else routeIdx++;
                    }
                    if (routeIdx >= route.Count) route.Add(U.Pick(gm.map.points));
                    goal = route[routeIdx];
                }
                wish = PathDir(goal, dt);
                wantedMove = wish.sqrMagnitude > 0.01f;
                walk = Time.time - lastSeenT < 6f && aggr < 0.5f;
            }
            // уходим из огня
            foreach (var f in FireArea.All)
                if (f && U.HDist(c.Pos, f.transform.position) < f.radius + 0.6f && Mathf.Abs(c.Pos.y - f.transform.position.y) < 2f)
                {
                    var away = c.Pos - f.transform.position; away.y = 0;
                    wish = away.normalized; wantedMove = true; walk = false;
                }
            // не толпиться
            foreach (var o in gm.chars)
            {
                if (o == c || !o.alive || o.team != c.team) continue;
                var dv = c.Pos - o.Pos; dv.y = 0;
                float m = dv.magnitude;
                if (m < 1.2f && m > 0.01f) wish += dv / m * (1.2f - m);
            }
        }

        // застревание
        stuckT += dt;
        if (stuckT > 1f)
        {
            if (wantedMove && (c.Pos - lastPos).magnitude < 0.4f)
            {
                jump = true;
                repathT = 0;
                if (++stuckCount > 3) { stuckCount = 0; routeIdx++; lastSeenT = -99; alertT = 0; }
            }
            else stuckCount = 0;
            lastPos = c.Pos;
            stuckT = 0;
        }
        c.Move(wish, jump, walk, crouch, dt);
    }

    void ManageWeapon()
    {
        var w = c.Cur;
        if (c.curSlot == 3 || w == null) { c.SwitchTo(c.BestSlot()); return; }
        if (w.def.type == WType.Knife) { int b = c.BestSlot(); if (b != 2) c.SwitchTo(b); return; }
        if (w.mag == 0 && c.reloadT <= 0)
        {
            if (target != null && c.curSlot == 0 && c.slots[1] != null && c.slots[1].mag > 0 && U.HDist(c.Pos, target.Pos) < 12f) c.SwitchTo(1);
            else if (w.reserve > 0) c.StartReload();
            else c.SwitchTo(c.BestSlot());
        }
        else if (target == null && w.mag < w.def.mag * 0.5f && w.reserve > 0 && Time.time - lastSeenT > 2f) c.StartReload();
        else if (target == null && c.curSlot == 1 && c.slots[0] != null && c.slots[0].mag + c.slots[0].reserve > 0) c.SwitchTo(0);
    }

    Character FindTarget()
    {
        Character best = null;
        float bd = 1e9f;
        Vector3 eye = c.EyePos;
        foreach (var e in GameManager.I.chars)
        {
            if (!e.alive || e.team == c.team) continue;
            float d = Vector3.Distance(eye, e.Chest);
            if (d > 120f) continue;
            float ang = Mathf.Abs(Mathf.DeltaAngle(c.yaw, U.YawTo(eye, e.Chest)));
            bool loud = Time.time - e.lastShotTime < 0.3f && d < 30f;
            if (ang > 65f && d > 3f && e != target && !loud) continue;
            if (!CanSee(eye, e)) continue;
            float s = d * (e == target ? 0.7f : 1f);
            if (s < bd) { bd = s; best = e; }
        }
        return best;
    }

    static bool CanSee(Vector3 eye, Character e)
    {
        return !Physics.Linecast(eye, e.Chest, Layers.SightMask, QueryTriggerInteraction.Collide)
            || !Physics.Linecast(eye, e.Head, Layers.SightMask, QueryTriggerInteraction.Collide);
    }

    bool NeedItem(out Vector3 pos)
    {
        pos = Vector3.zero;
        ItemKind want;
        float range;
        if (c.hp < 60) { want = ItemKind.Medkit; range = 30f; }
        else if (c.armor < 30) { want = ItemKind.Armor; range = 18f; }
        else return false;
        float bd = range * range;
        bool found = false;
        foreach (var it in MapItem.All)
        {
            if (!it || !it.Active || it.kind != want || !it.Wants(c)) continue;
            float d = (it.transform.position - c.Pos).sqrMagnitude;
            if (d < bd) { bd = d; pos = it.transform.position; found = true; }
        }
        return found;
    }

    bool Nearest(out Character best)
    {
        best = null;
        float bd = 1e9f;
        foreach (var e in GameManager.I.chars)
        {
            if (!e.alive || e.team == c.team) continue;
            float d = (e.Pos - c.Pos).sqrMagnitude;
            if (d < bd) { bd = d; best = e; }
        }
        return best != null;
    }

    Vector3 PathDir(Vector3 goal, float dt)
    {
        repathT -= dt;
        if (repathT <= 0 || (goal - pathGoal).sqrMagnitude > 4f)
        {
            repathT = 1.5f;
            pathGoal = goal;
            corners = new Vector3[0];
            if (NavMesh.SamplePosition(c.Pos, out var a, 2.5f, NavMesh.AllAreas) &&
                NavMesh.SamplePosition(goal, out var b, 3f, NavMesh.AllAreas) &&
                NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid)
            {
                corners = path.corners;
                cornerIdx = 1;
            }
        }
        Vector3 tgt;
        if (corners.Length == 0 || cornerIdx >= corners.Length) tgt = goal;
        else
        {
            tgt = corners[cornerIdx];
            if (U.HDist(c.Pos, tgt) < 0.6f && cornerIdx < corners.Length - 1) { cornerIdx++; tgt = corners[cornerIdx]; }
        }
        Vector3 dv = tgt - c.Pos; dv.y = 0;
        return dv.magnitude > 0.5f ? dv.normalized : Vector3.zero;
    }

    void ThrowAt(NadeKind k, Vector3 p)
    {
        Vector3 from = c.EyePos;
        Vector3 to = p + Vector3.up * 0.3f;
        Vector3 hd = to - from; float dy = hd.y; hd.y = 0;
        float dist = hd.magnitude;
        if (dist < 1f) return;
        float g = Mathf.Abs(Physics.gravity.y);
        float th = 35f * Mathf.Deg2Rad;
        float denom = 2f * Mathf.Cos(th) * Mathf.Cos(th) * (dist * Mathf.Tan(th) - dy);
        if (denom <= 0.01f) { th = 55f * Mathf.Deg2Rad; denom = 2f * Mathf.Cos(th) * Mathf.Cos(th) * (dist * Mathf.Tan(th) - dy); }
        if (denom <= 0.01f) return;
        float v = Mathf.Min(Mathf.Sqrt(g * dist * dist / denom), 22f);
        Vector3 dir = hd.normalized * Mathf.Cos(th) + Vector3.up * Mathf.Sin(th);
        c.yaw = U.YawTo(from, to);
        c.ThrowNade(k, dir * v);
    }
}
