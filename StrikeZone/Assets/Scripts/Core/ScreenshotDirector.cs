using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Служебный режим. Запуск билда с аргументами:
///   -shots &lt;папка&gt;   — пройти все карты на автопилоте и наснимать скриншоты;
///   -autotest &lt;сек&gt;  — гонять матч на автопилоте с ускорением и писать статистику в лог.
/// </summary>
public class ScreenshotDirector : MonoBehaviour
{
    public string dir;
    public float autotest;
    int errors;

    void OnEnable() => Application.logMessageReceived += OnLog;
    void OnDisable() => Application.logMessageReceived -= OnLog;

    void OnLog(string msg, string st, LogType t)
    {
        if (t == LogType.Exception || t == LogType.Error) errors++;
    }

    IEnumerator Start()
    {
        var gm = GameManager.I;
        yield return null;
        if (autotest > 0) { yield return AutoTest(gm); yield break; }

        Directory.CreateDirectory(dir);
        gm.S.diff = 1; gm.S.teamSize = 5; gm.S.team = Team.Blue;
        yield return new WaitForSeconds(2.5f);
        yield return Shot("01_menu.png");
        var hud = GetComponent<HUD>();
        hud.menuTab = 1;
        yield return new WaitForSeconds(0.3f);
        yield return Shot("04_arsenal.png");
        hud.menuTab = 0;

        for (int i = 0; i < MapDB.All.Count; i++)
        {
            var m = MapDB.All[i];
            gm.S.map = i;
            gm.S.autopilot = true;
            string oldG = Profile.gunSkin, oldC = Profile.charSkin;
            if (i == 3) { Profile.gunSkin = "neon"; Profile.charSkin = "cyber"; }
            gm.StartMatch();
            yield return new WaitForSeconds(1.5f);
            if (i == 0)
            {
                gm.buyOpen = true;
                yield return new WaitForSeconds(0.3f);
                yield return Shot("02_buy_menu.png");
                gm.buyOpen = false;
            }
            // обзор сверху
            gm.cameraOverride = true;
            gm.cam.transform.position = m.shotOverPos;
            gm.cam.transform.LookAt(m.shotOverLook);
            gm.cam.fieldOfView = 60;
            yield return new WaitForSeconds(0.4f);
            yield return Shot($"map{i + 1}_overview.png");
            // подземка
            gm.cam.transform.position = m.shotTunPos;
            gm.cam.transform.LookAt(m.shotTunLook);
            gm.cam.fieldOfView = 75;
            yield return new WaitForSeconds(0.3f);
            yield return Shot($"map{i + 1}_tunnel.png");
            gm.cameraOverride = false;

            // ждём замес от первого лица
            float t0 = Time.time;
            while (gm.phase == Phase.Freeze) yield return null;
            if (i == 3)
            {
                Profile.gunSkin = "neon";
                gm.player.slots[0] = new WeaponInst(WeaponDB.Get("akx"));
                gm.player.SwitchTo(0, true);
            }
            while (Time.time - t0 < 30f)
            {
                var p = gm.player;
                if (p.alive && p.brain.target != null && Time.time - gm.liveStart > 4f) { yield return new WaitForSeconds(0.25f); break; }
                if (!p.alive && gm.spectating != null && gm.spectating.brain.target != null) break;
                yield return null;
            }
            gm.buyOpen = false;
            yield return Shot($"map{i + 1}_fps.png");
            if (i == 1)
            {
                gm.forceScores = true;
                yield return null;
                yield return Shot("03_scoreboard.png");
                gm.forceScores = false;
            }
            // экшен от третьего лица: камера за спиной бойца в бою
            yield return new WaitForSeconds(2f);
            Character hero = null;
            foreach (var c in gm.chars) if (c.alive && c.brain.target != null) { hero = c; break; }
            if (hero == null) foreach (var c in gm.chars) if (c.alive) { hero = c; break; }
            if (hero != null)
            {
                gm.cameraOverride = true;
                Vector3 back = Quaternion.Euler(0, hero.yaw, 0) * new Vector3(0.9f, 0.6f, -3.2f);
                gm.cam.transform.position = hero.EyePos + back;
                gm.cam.transform.LookAt(hero.EyePos + Quaternion.Euler(0, hero.yaw, 0) * Vector3.forward * 8f);
                gm.cam.fieldOfView = 70;
                hero.model.SetFirstPersonHidden(false);
                yield return null;
                yield return Shot($"map{i + 1}_action.png");
                gm.cameraOverride = false;
            }
            Profile.gunSkin = oldG; Profile.charSkin = oldC;
        }
        Debug.Log("SHOTS DONE errors=" + errors);
        Application.Quit();
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
        yield return null;
        yield return null;
        Debug.Log("SHOT " + name);
    }

    IEnumerator AutoTest(GameManager gm)
    {
        float end = Time.realtimeSinceStartup + autotest;
        int mapIdx = 0;
        while (Time.realtimeSinceStartup < end)
        {
            gm.S.map = mapIdx % MapDB.All.Count;
            gm.S.autopilot = true;
            gm.S.roundsToWin = 3;
            gm.S.teamSize = 5;
            gm.StartMatch();
            Time.timeScale = 3f;
            float start = Time.realtimeSinceStartup;
            while (gm.phase != Phase.MatchOver && Time.realtimeSinceStartup < end) yield return null;
            int k = 0; foreach (var c in gm.chars) k += c.kills;
            Debug.Log($"AUTOTEST map={gm.map.name} rounds={gm.round} score={gm.scoreBlue}:{gm.scoreRed} kills={k} sec={Time.realtimeSinceStartup - start:0} errors={errors}");
            mapIdx++;
        }
        Debug.Log("AUTOTEST DONE errors=" + errors);
        Application.Quit();
    }
}
