using System.Collections.Generic;
using UnityEngine;

public class WeaponInst
{
    public WeaponDef def;
    public int mag, reserve;
    public WeaponInst(WeaponDef d) { def = d; mag = d.mag; reserve = d.reserve; }
}

/// <summary>Боец: игрок или бот. Вся механика оружия, движения и урона.</summary>
public class Character : MonoBehaviour
{
    public Team team;
    public string displayName;
    public bool isBot, isPlayer, autopilot;

    public float hp = 100, armor;
    public bool helmet, heavy, alive = true;
    public int medkits;
    public float healT;
    public float MaxArmor => heavy ? 200f : 100f;
    public int money = 800, kills, deaths, roundKills, headshots;

    public WeaponInst[] slots = new WeaponInst[3];
    public List<NadeKind> nades = new List<NadeKind>();
    public int curSlot = 1, lastSlot = 2, nadeIdx;

    public float yaw, pitch, punchP, punchY;
    public Vector3 hVel;
    public float vy;
    public bool crouch, onGround = true, scoped;
    public int scopeLevel;
    bool rescope; int rescopeLevel;

    public float fireCD, reloadT, switchT, recoilSpread, flashT, flashMax, knifeT;
    int spray;
    public float lastShotTime = -99, spottedTime = -99, lastHurtTime = -99, lastStepTime = -99;
    public Character lastAttacker;

    public CharacterController cc;
    public CharacterModel model;
    public BotBrain brain;
    public float eyeH = 1.65f;
    float stepAcc;

    public const float BaseSpeed = 6f;
    static readonly RaycastHit[] buf = new RaycastHit[48];

    public WeaponInst Cur => curSlot < 3 ? slots[curSlot] : null;

    public WeaponDef CurDef
    {
        get
        {
            if (curSlot < 3) return slots[curSlot]?.def;
            if (nades.Count == 0) return null;
            return WeaponDB.NadeDef(nades[Mathf.Clamp(nadeIdx, 0, nades.Count - 1)]);
        }
    }

    public Vector3 Pos => transform.position;
    public Vector3 EyePos => transform.position + Vector3.up * eyeH;
    public Vector3 Chest => transform.position + Vector3.up * (crouch ? 0.9f : 1.25f);
    public Vector3 Head => transform.position + Vector3.up * (crouch ? 1.33f : 1.68f);
    public Quaternion AimRot => Quaternion.Euler(-(pitch + punchP), yaw + punchY, 0);
    public Vector3 AimDir => AimRot * Vector3.forward;
    public float MaxSpeed => BaseSpeed * (CurDef?.speed ?? 1f) * (heavy ? 0.85f : 1f);
    public bool Controlled => isBot || autopilot;

    public void Setup(Team t, string n, bool bot, bool player)
    {
        team = t; displayName = n; isBot = bot; isPlayer = player;
        gameObject.layer = Layers.Character;
        cc = gameObject.AddComponent<CharacterController>();
        cc.height = 1.8f; cc.radius = 0.35f; cc.center = new Vector3(0, 0.9f, 0);
        cc.stepOffset = 0.45f; cc.slopeLimit = 50; cc.skinWidth = 0.04f; cc.minMoveDistance = 0;
        model = CharacterModel.Build(this);
        brain = gameObject.AddComponent<BotBrain>();
    }

    // ================== РАУНД ==================
    public void ResetForRound(Vector3 pos, float faceYaw, bool keepGear)
    {
        if (!keepGear)
        {
            slots[0] = null;
            slots[1] = new WeaponInst(WeaponDB.Get("p9"));
            nades.Clear();
            armor = 0; helmet = false; heavy = false; medkits = 0;
        }
        slots[2] = new WeaponInst(WeaponDB.Get("knife"));
        hp = 100; alive = true;
        cc.enabled = false;
        transform.position = pos;
        cc.enabled = true;
        yaw = faceYaw; pitch = 0; punchP = punchY = 0;
        hVel = Vector3.zero; vy = 0;
        SetCrouch(false);
        healT = 0;
        reloadT = 0; switchT = 0.3f; fireCD = 0; scoped = false; rescope = false; flashT = 0; recoilSpread = 0;
        roundKills = 0; lastAttacker = null;
        curSlot = slots[0] != null ? 0 : 1;
        model.ResetAlive();
        model.RefreshGear();
        model.SetWeapon(CurDef);
    }

    // ================== UPDATE ==================
    void Update()
    {
        float dt = Time.deltaTime;
        if (!alive) { model.AnimateDead(dt); return; }
        fireCD -= dt; switchT -= dt; knifeT -= dt;
        if (reloadT > 0) { reloadT -= dt; if (reloadT <= 0) FinishReload(); }
        recoilSpread *= Mathf.Exp(-dt * 5f);
        bool firing = Time.time - lastShotTime < 0.2f;
        float pd = Mathf.Exp(-dt * (firing ? 2.2f : 7f));
        punchP *= pd; punchY *= pd;
        if (!firing) spray = 0;
        flashT -= dt;
        if (healT > 0)
        {
            healT -= dt;
            if (healT <= 0) { hp = Mathf.Min(100f, hp + 50f); GameManager.I.OnHealed(this, 50); }
        }
        eyeH = Mathf.MoveTowards(eyeH, crouch ? 1.2f : 1.65f, dt * 4.5f);
        if (rescope && fireCD <= 0 && reloadT <= 0 && curSlot == 0) { scoped = true; scopeLevel = rescopeLevel; rescope = false; }
        transform.rotation = Quaternion.Euler(0, yaw, 0);
        model.Animate(dt);
        if (transform.position.y < -15f) { cc.enabled = false; transform.position = GameManager.I.SpawnCenter(team) + Vector3.up; cc.enabled = true; }
    }

    // ================== ДВИЖЕНИЕ ==================
    public void Move(Vector3 wish, bool jump, bool walk, bool wantCrouch, float dt)
    {
        if (!alive || !cc.enabled) return;
        if (wantCrouch != crouch) { if (wantCrouch) SetCrouch(true); else if (CanStand()) SetCrouch(false); }
        float max = MaxSpeed * (walk ? 0.52f : 1f) * (crouch ? 0.36f : 1f) * (scoped ? 0.7f : 1f);
        Vector3 target = Vector3.ClampMagnitude(wish, 1f) * max;
        float k = onGround ? 13f : 1.2f;
        hVel = Vector3.Lerp(hVel, target, 1 - Mathf.Exp(-k * dt));
        if (jump && onGround) { vy = 5.2f; onGround = false; }
        vy -= 16f * dt;
        var flags = cc.Move((hVel + Vector3.up * vy) * dt);
        onGround = (flags & CollisionFlags.Below) != 0;
        if (onGround && vy < 0) vy = -1.5f;
        if ((flags & CollisionFlags.Above) != 0 && vy > 0) vy = 0;
        // шаги
        if (onGround && hVel.magnitude > 3.6f && !walk && !crouch)
        {
            stepAcc += hVel.magnitude * dt;
            if (stepAcc > 2.3f)
            {
                stepAcc = 0;
                lastStepTime = Time.time;
                GameManager.I.OnStep(this);
            }
        }
    }

    void SetCrouch(bool c)
    {
        crouch = c;
        cc.height = c ? 1.25f : 1.8f;
        cc.center = new Vector3(0, cc.height / 2, 0);
    }

    bool CanStand()
    {
        var p = transform.position;
        return !Physics.CheckCapsule(p + Vector3.up * 1.0f, p + Vector3.up * 1.45f, 0.33f, Layers.WorldMask, QueryTriggerInteraction.Ignore);
    }

    // ================== ОРУЖИЕ ==================
    public int BestSlot()
    {
        if (Has(0)) return 0;
        if (Has(1)) return 1;
        return 2;
    }

    bool Has(int s) => slots[s] != null && (slots[s].mag + slots[s].reserve > 0);

    public void SwitchTo(int s, bool force = false)
    {
        if (s == 3)
        {
            if (nades.Count == 0) return;
            if (curSlot == 3) { nadeIdx = (nadeIdx + 1) % nades.Count; model.SetWeapon(CurDef); return; }
        }
        else if (s < 0 || s > 2 || slots[s] == null) return;
        if (s == curSlot && !force) return;
        if (curSlot != s) lastSlot = curSlot;
        curSlot = s;
        if (s == 3) nadeIdx = Mathf.Clamp(nadeIdx, 0, nades.Count - 1);
        reloadT = 0; scoped = false; rescope = false;
        var d = CurDef;
        switchT = d != null && d.IsSniper ? 0.9f : 0.45f;
        model.SetWeapon(d);
    }

    public void StartReload()
    {
        var w = Cur;
        if (w == null || !w.def.IsGun || reloadT > 0 || w.mag >= w.def.mag || w.reserve <= 0) return;
        reloadT = w.def.reload;
        scoped = false; rescope = false;
        GameManager.I.OnReload(this);
    }

    void FinishReload()
    {
        var w = Cur;
        if (w == null || !w.def.IsGun) return;
        int take = Mathf.Min(w.def.mag - w.mag, w.reserve);
        w.mag += take; w.reserve -= take;
    }

    public float CurrentSpread(WeaponDef d)
    {
        float s = d.IsSniper ? (scoped ? d.spread : d.unscopedSpread) : d.spread;
        float move = Mathf.Clamp01((hVel.magnitude / MaxSpeed - 0.3f) / 0.7f);
        s += d.moveSpread * move;
        if (!onGround) s += d.jumpSpread;
        if (crouch) s *= 0.75f;
        if (d.type != WType.Shotgun) s += recoilSpread;
        return s;
    }

    /// <summary>Нажатие/удержание ЛКМ. pressed — первый кадр нажатия.</summary>
    public bool TryFire(bool pressed)
    {
        if (!alive || switchT > 0 || fireCD > 0 || healT > 0) return false;
        if (curSlot == 3)
        {
            if (pressed && nades.Count > 0) { ThrowNade(nades[Mathf.Clamp(nadeIdx, 0, nades.Count - 1)], AimDir * 15f + Vector3.up * 2.5f + hVel * 0.5f); return true; }
            return false;
        }
        var w = Cur;
        if (w == null) return false;
        var d = w.def;
        if (d.type == WType.Knife) { KnifeAttack(false); return true; }
        if (reloadT > 0)
        {
            if (d.type == WType.Shotgun && w.mag > 0) reloadT = 0;
            else return false;
        }
        if (!d.auto && !pressed) return false;
        if (w.mag <= 0)
        {
            if (pressed) GameManager.I.OnEmpty(this);
            fireCD = 0.25f;
            StartReload();
            return false;
        }

        w.mag--;
        fireCD = d.rate;
        lastShotTime = Time.time;
        spray++;
        float sp = CurrentSpread(d);
        Vector3 o = EyePos;
        Quaternion rot = AimRot;
        Vector3 muzzle = MuzzlePos();
        for (int i = 0; i < d.pellets; i++)
        {
            Vector2 r = Random.insideUnitCircle * sp;
            Vector3 dir = (rot * new Vector3(r.x, r.y, 1f)).normalized;
            FireRay(o, dir, d, muzzle, i == 0 || i % 3 == 0);
        }
        recoilSpread = Mathf.Min(recoilSpread + d.recoil, 0.09f);
        punchP += d.kick * Random.Range(0.75f, 1.15f);
        float side = spray > 5 ? Mathf.Sin(spray * 0.55f) * 1.3f : Random.Range(-0.5f, 0.5f);
        punchY += d.kick * 0.4f * side;
        if (d.IsSniper && scoped) { scoped = false; rescope = true; rescopeLevel = scopeLevel; }
        GameManager.I.OnShot(this, d);
        return true;
    }

    /// <summary>ПКМ: прицел у снайперок / тяжёлый удар ножом.</summary>
    public void AltFire()
    {
        var d = CurDef;
        if (d == null || !alive) return;
        if (d.type == WType.Knife) { if (fireCD <= 0 && switchT <= 0) KnifeAttack(true); return; }
        if (d.IsSniper && reloadT <= 0 && switchT <= 0)
        {
            rescope = false;
            if (!scoped) { scoped = true; scopeLevel = 1; }
            else if (scopeLevel == 1) scopeLevel = 2;
            else { scoped = false; scopeLevel = 0; }
            GameManager.I.OnScope(this);
        }
    }

    public Vector3 MuzzlePos()
    {
        if (!Controlled && isPlayer) return EyePos + AimRot * new Vector3(0.13f, -0.13f, 0.6f);
        if (model.muzzle) return model.muzzle.position;
        return EyePos;
    }

    void FireRay(Vector3 o, Vector3 dir, WeaponDef d, Vector3 muzzle, bool tracer)
    {
        int n = Physics.RaycastNonAlloc(o, dir, buf, d.range, Layers.ShotMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(buf, 0, n, RayDistComparer.I);
        Vector3 end = o + dir * d.range;
        int walls = 0;
        float dmgMul = 1f;
        for (int i = 0; i < n; i++)
        {
            var h = buf[i];
            if (h.collider.gameObject.layer == Layers.Hitbox)
            {
                var hb = h.collider.GetComponent<Hitbox>();
                if (hb == null || hb.owner == this || !hb.owner.alive || hb.owner.team == team) continue;
                hb.owner.TakeDamage(d.damage * dmgMul * Mathf.Pow(d.falloff, h.distance / 10f), d.armorPen, hb.part, this, d, dir);
                FX.Blood(h.point, dir);
                end = h.point;
                if (d.pierce > 0) continue;
                break;
            }
            if (h.collider.isTrigger) continue;
            FX.Impact(h.point, h.normal);
            end = h.point;
            if (walls < d.pierce) { walls++; dmgMul *= 0.8f; continue; }
            break;
        }
        if (tracer) FX.Tracer(muzzle, end);
        GameManager.I.OnBulletPass(this, o, end);
    }

    void KnifeAttack(bool heavy)
    {
        fireCD = heavy ? 1.0f : 0.45f;
        knifeT = 0.25f;
        lastShotTime = Time.time;
        var d = Cur.def;
        Vector3 o = EyePos, dir = AimDir;
        int n = Physics.SphereCastNonAlloc(o, 0.25f, dir, buf, d.range, Layers.ShotMask, QueryTriggerInteraction.Collide);
        System.Array.Sort(buf, 0, n, RayDistComparer.I);
        for (int i = 0; i < n; i++)
        {
            var h = buf[i];
            if (h.collider.gameObject.layer == Layers.Hitbox)
            {
                var hb = h.collider.GetComponent<Hitbox>();
                if (hb == null || hb.owner == this || !hb.owner.alive || hb.owner.team == team) continue;
                // удар в спину — смертельнее
                bool back = Vector3.Dot(hb.owner.transform.forward, dir) > 0.5f;
                float dmg = heavy ? (back ? 180 : 65) : (back ? 90 : 40);
                hb.owner.TakeDamage(dmg, 0.85f, HitPart.Body, this, d, dir);
                FX.Blood(h.point, dir);
                break;
            }
            if (h.collider.isTrigger) continue;
            if (h.point != Vector3.zero) FX.Impact(h.point, h.normal);
            break;
        }
        GameManager.I.OnShot(this, d);
    }

    public void ThrowNade(NadeKind k, Vector3 vel)
    {
        if (!alive || !nades.Remove(k)) return;
        Grenade.Spawn(k, EyePos + AimDir * 0.4f + Vector3.down * 0.1f, vel, this);
        fireCD = 0.6f;
        lastShotTime = Time.time;
        nadeIdx = 0;
        GameManager.I.OnThrow(this);
        if (curSlot == 3)
        {
            if (nades.Count == 0) SwitchTo(lastSlot < 3 && slots[lastSlot] != null ? lastSlot : BestSlot(), true);
            else model.SetWeapon(CurDef);
        }
    }

    // ================== УРОН ==================
    public void TakeDamage(float dmg, float pen, HitPart part, Character atk, WeaponDef w, Vector3 dir)
    {
        if (!alive) return;
        bool special = w.type == WType.Knife || w.type == WType.Grenade;
        float mult = special ? 1f : part == HitPart.Head ? 4f : part == HitPart.Legs ? 0.75f : 1f;
        float d = dmg * mult;
        bool armored = armor > 0 && (part == HitPart.Body || (part == HitPart.Head && helmet));
        if (armored)
        {
            float hpD = d * pen * (heavy ? 0.6f : 1f);
            float aD = (d - hpD) * 0.5f;
            if (aD > armor) { hpD += (aD - armor) * 2f; armor = 0; }
            else armor -= aD;
            d = hpD;
            if (armor <= 0) { armor = 0; }
        }
        hp -= d;
        lastAttacker = atk;
        lastHurtTime = Time.time;
        punchP += Mathf.Min(d * 0.05f, 3f);
        if (armor <= 0) { armor = 0; }
        model.RefreshGear();
        GameManager.I.OnDamage(this, atk, d, part, w, dir);
        if (hp <= 0) Die(atk, w, part == HitPart.Head && !special);
        else if (brain) brain.OnHurt(atk);
    }

    void Die(Character atk, WeaponDef w, bool hs)
    {
        hp = 0;
        alive = false;
        deaths++;
        scoped = false;
        cc.enabled = false;
        model.Die();
        GameManager.I.OnKill(this, atk, w, hs);
    }

    public void Flash(float dur)
    {
        if (dur <= flashT) return;
        flashT = dur;
        flashMax = dur;
    }

    // ================== ПОКУПКА ==================
    /// <summary>Сколько стоит предмет именно сейчас (броня — только недостающее). 0 = уже есть.</summary>
    public int Cost(WeaponDef d)
    {
        switch (d.id)
        {
            case "kevlar": return Mathf.CeilToInt((MaxArmor - armor) * 6.5f / 10f) * 10;
            case "kevhelm":
            {
                int a = Mathf.CeilToInt((MaxArmor - armor) * 6.5f / 10f) * 10;
                return a + (helmet ? 0 : 350);
            }
            case "heavy": return heavy && armor >= 200 ? 0 : d.price;
            case "medkit": return medkits >= 1 ? 0 : d.price;
        }
        return d.price;
    }

    public bool Locked(WeaponDef d) => d.premium && !(isPlayer && Profile.Owns(d.id));

    public bool Buy(WeaponDef d)
    {
        if (!alive || Locked(d)) return false;
        int cost = Cost(d);
        if (d.type == WType.Gear)
        {
            if (cost <= 0 || money < cost) return false;
            switch (d.id)
            {
                case "kevlar": armor = MaxArmor; break;
                case "kevhelm": armor = MaxArmor; helmet = true; break;
                case "heavy": heavy = true; armor = 200; helmet = true; break;
                case "medkit": medkits = 1; break;
            }
            money -= cost;
            model.RefreshGear();
            return true;
        }
        if (money < cost) return false;
        if (d.type == WType.Grenade)
        {
            int same = 0;
            foreach (var n in nades) if (n == d.nade) same++;
            int lim = d.nade == NadeKind.Flash ? 2 : 1;
            if (same >= lim || nades.Count >= 4) return false;
            nades.Add(d.nade);
            money -= cost;
            if (curSlot == 3) model.SetWeapon(CurDef);
            return true;
        }
        var cur = slots[d.slot];
        if (cur != null && cur.def == d) return false;
        if (cur != null) GameManager.I.DropWeapon(this, d.slot, false);
        slots[d.slot] = new WeaponInst(d);
        money -= cost;
        SwitchTo(d.slot, true);
        return true;
    }

    public void UseMedkit()
    {
        if (!alive || medkits <= 0 || hp >= 100 || healT > 0) return;
        medkits--;
        healT = 1.2f;
        scoped = false;
        GameManager.I.OnHealStart(this);
    }

    /// <summary>Подобрать броник/аптечку с карты или с трупа.</summary>
    public bool TakeItem(ItemKind k, float amount, bool helm)
    {
        if (!alive) return false;
        if (k == ItemKind.Medkit)
        {
            if (hp >= 100) return false;
            hp = Mathf.Min(100, hp + amount);
            return true;
        }
        float target = Mathf.Min(amount, MaxArmor);
        if (armor >= target && (!helm || helmet)) return false;
        armor = Mathf.Max(armor, target);
        if (helm) helmet = true;
        model.RefreshGear();
        return true;
    }
}
