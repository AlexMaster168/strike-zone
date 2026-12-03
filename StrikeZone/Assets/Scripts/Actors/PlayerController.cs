using UnityEngine;

/// <summary>Управление игроком + вьюмодель (оружие от первого лица).</summary>
public class PlayerController : MonoBehaviour
{
    Character ch;
    GameManager gm;
    Transform vmRoot, gunHold;
    GameObject vmGun, vmFlash;
    WeaponDef vmDef;
    float bob, kick, knifeSwing;
    Vector2 sway, mouse;
    Vector3 basePos;
    Quaternion baseRot;

    public void Init(Character c)
    {
        ch = c;
        gm = GameManager.I;
        vmRoot = new GameObject("VM").transform;
        vmRoot.SetParent(gm.vmCam.transform, false);
        gunHold = new GameObject("Hold").transform;
        gunHold.SetParent(vmRoot, false);
    }

    void OnDestroy()
    {
        if (vmRoot) Destroy(vmRoot.gameObject);
    }

    void Update()
    {
        mouse = Vector2.zero;
        if (ch == null || !ch.alive || ch.autopilot) return;
        if (gm.paused || gm.phase == Phase.Menu || gm.phase == Phase.MatchOver) return;
        float dt = Time.deltaTime;
        bool frozen = gm.phase == Phase.Freeze;
        bool look = gm.CursorLocked;

        if (look)
        {
            float s = gm.S.sens * (ch.scoped ? gm.cam.fieldOfView / gm.baseFov : 1f);
            mouse = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            ch.yaw += mouse.x * s;
            ch.pitch = Mathf.Clamp(ch.pitch + mouse.y * s, -88f, 88f);
        }

        Vector3 f = Quaternion.Euler(0, ch.yaw, 0) * Vector3.forward, r = Quaternion.Euler(0, ch.yaw, 0) * Vector3.right;
        Vector3 wish = Vector3.zero;
        if (Input.GetKey(KeyCode.W)) wish += f;
        if (Input.GetKey(KeyCode.S)) wish -= f;
        if (Input.GetKey(KeyCode.D)) wish += r;
        if (Input.GetKey(KeyCode.A)) wish -= r;
        wish = frozen ? Vector3.zero : wish.normalized;
        bool jump = !frozen && Input.GetKeyDown(KeyCode.Space);
        bool crouch = Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.LeftControl);
        bool walk = Input.GetKey(KeyCode.LeftShift);
        ch.Move(wish, jump, walk, crouch, dt);

        if (look && !frozen)
        {
            if (Input.GetMouseButton(0)) ch.TryFire(Input.GetMouseButtonDown(0));
            if (Input.GetMouseButtonDown(1)) ch.AltFire();
        }
        if (Input.GetKeyDown(KeyCode.R)) ch.StartReload();
        if (Input.GetKeyDown(KeyCode.Alpha1)) ch.SwitchTo(0);
        if (Input.GetKeyDown(KeyCode.Alpha2)) ch.SwitchTo(1);
        if (Input.GetKeyDown(KeyCode.Alpha3)) ch.SwitchTo(2);
        if (Input.GetKeyDown(KeyCode.Alpha4)) ch.SwitchTo(3);
        if (Input.GetKeyDown(KeyCode.Q)) ch.SwitchTo(ch.lastSlot);
        float wheel = Input.mouseScrollDelta.y;
        if (look && Mathf.Abs(wheel) > 0.1f)
        {
            int s = ch.curSlot;
            for (int i = 0; i < 4; i++)
            {
                s = (s + (wheel < 0 ? 1 : 3)) % 4;
                if ((s < 3 && ch.slots[s] != null) || (s == 3 && ch.nades.Count > 0)) { ch.SwitchTo(s); break; }
            }
        }
        if (Input.GetKeyDown(KeyCode.G) && ch.curSlot < 2) gm.DropWeapon(ch, ch.curSlot, true);
        if (Input.GetKeyDown(KeyCode.E)) gm.TryUse(ch);
        if (Input.GetKeyDown(KeyCode.H)) ch.UseMedkit();
    }

    // ================== ВЬЮМОДЕЛЬ ==================
    public void OnShot(WeaponDef d)
    {
        if (d.type == WType.Knife) { knifeSwing = 1f; return; }
        kick = Mathf.Min(1.6f, kick + 0.35f + d.kick * 0.15f);
        if (vmFlash && d.IsGun)
        {
            vmFlash.SetActive(true);
            vmFlash.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0, 360));
            flashT = 0.045f;
        }
    }

    float flashT;

    void LateUpdate()
    {
        if (vmRoot == null) return;
        var d = ch != null ? ch.CurDef : null;
        bool show = ch != null && ch.alive && !ch.scoped && d != null && gm.phase != Phase.Menu && !gm.cameraOverride && gm.ViewChar == ch;
        vmRoot.gameObject.SetActive(show);
        if (!show) return;
        if (d != vmDef) Rebuild(d);
        float dt = Time.deltaTime;

        float spd = ch.hVel.magnitude;
        if (ch.onGround) bob += dt * spd * 1.6f;
        float amt = Mathf.Clamp01(spd / 6f);
        Vector3 pos = basePos + new Vector3(Mathf.Cos(bob) * 0.011f * amt, -Mathf.Abs(Mathf.Sin(bob)) * 0.013f * amt, 0);
        if (!ch.onGround) pos.y += Mathf.Clamp(-ch.vy * 0.004f, -0.03f, 0.03f);
        if (ch.crouch) pos += new Vector3(-0.015f, 0.01f, 0);
        sway = Vector2.Lerp(sway, mouse, 1 - Mathf.Exp(-dt * 10f));
        pos.x -= Mathf.Clamp(sway.x * 0.004f, -0.03f, 0.03f);
        pos.y -= Mathf.Clamp(sway.y * 0.004f, -0.03f, 0.03f);

        kick = Mathf.Lerp(kick, 0, 1 - Mathf.Exp(-dt * 14f));
        pos.z -= kick * 0.05f;
        pos.y += kick * 0.008f;
        Quaternion rot = baseRot * Quaternion.Euler(-kick * 5f, 0, 0);

        if (ch.reloadT > 0 && d.IsGun)
        {
            float p = 1 - ch.reloadT / d.reload;
            float dip = Mathf.Sin(Mathf.Clamp01(p) * Mathf.PI);
            pos.y -= 0.09f * dip;
            rot *= Quaternion.Euler(22 * dip, 0, -28 * dip);
        }
        if (ch.switchT > 0) pos.y -= Mathf.Clamp01(ch.switchT / 0.45f) * 0.25f;
        if (knifeSwing > 0)
        {
            knifeSwing -= dt * 4f;
            float k = Mathf.Sin(Mathf.Clamp01(1 - knifeSwing) * Mathf.PI);
            rot *= Quaternion.Euler(10 * k, -50 * k, 30 * k);
            pos += new Vector3(-0.08f * k, 0.02f * k, 0.1f * k);
        }
        gunHold.localPosition = pos;
        gunHold.localRotation = rot;

        flashT -= dt;
        if (vmFlash && flashT <= 0) vmFlash.SetActive(false);
    }

    void Rebuild(WeaponDef d)
    {
        vmDef = d;
        if (vmGun) Destroy(vmGun);
        foreach (Transform t in gunHold) Destroy(t.gameObject);
        vmFlash = null;
        if (d == null) return;
        vmGun = GunModel.Build(d, Layers.ViewModel, Profile.GunSkin);
        vmGun.transform.SetParent(gunHold, false);

        bool pistol = d.type == WType.Pistol || d.type == WType.Deagle;
        bool knife = d.type == WType.Knife, nade = d.type == WType.Grenade;
        basePos = pistol ? new Vector3(0.13f, -0.15f, 0.3f) : knife ? new Vector3(0.17f, -0.17f, 0.26f) : nade ? new Vector3(0.15f, -0.17f, 0.28f)
                : d.type == WType.Sniper || d.type == WType.LMG ? new Vector3(0.15f, -0.19f, 0.2f) : new Vector3(0.15f, -0.18f, 0.24f);
        baseRot = knife ? Quaternion.Euler(-5, -12, -10) : Quaternion.Euler(0, -1.5f, 0);

        // руки
        var sleeve = Mats.Std(ch.team == Team.Blue ? new Color(0.22f, 0.3f, 0.42f) : new Color(0.5f, 0.42f, 0.28f));
        var glove = Mats.Std(new Color(0.12f, 0.12f, 0.12f), null, 0.2f);
        var arms = vmGun.transform;
        Vector3 rh = new Vector3(0.005f, -0.04f, 0.0f);
        MeshUtil.Part(arms, rh, new Vector3(0.06f, 0.07f, 0.08f), glove);
        MeshUtil.Limb(arms, rh + new Vector3(0, -0.02f, -0.03f), new Vector3(0.07f, -0.2f, -0.35f), 0.075f, sleeve);
        MeshUtil.Limb(arms, new Vector3(0.07f, -0.2f, -0.35f), new Vector3(0.12f, -0.32f, -0.6f), 0.09f, sleeve);
        if (!knife)
        {
            Vector3 lh = pistol ? new Vector3(-0.025f, -0.05f, 0.01f) : nade ? new Vector3(-0.09f, -0.06f, -0.02f)
                       : new Vector3(-0.005f, 0.0f, d.type == WType.SMG || d.type == WType.P90 ? 0.26f : 0.4f);
            MeshUtil.Part(arms, lh, new Vector3(0.065f, 0.06f, 0.09f), glove);
            Vector3 elbow = new Vector3(-0.17f, -0.17f, lh.z - 0.25f);
            MeshUtil.Limb(arms, lh + new Vector3(-0.02f, -0.02f, -0.02f), elbow, 0.075f, sleeve);
            MeshUtil.Limb(arms, elbow, new Vector3(-0.2f, -0.35f, -0.45f), 0.09f, sleeve);
        }
        var muzzle = vmGun.transform.Find("Muzzle");
        if (muzzle && d.IsGun) vmFlash = CharacterModel.MakeFlash(muzzle, Layers.ViewModel);
        foreach (var r in vmGun.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
        }
        U.SetLayer(vmGun, Layers.ViewModel);
    }
}
