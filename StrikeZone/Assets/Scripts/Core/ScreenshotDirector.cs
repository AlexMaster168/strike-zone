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
            // база синих: с угла за спавном в сторону ворот
            gm.cam.transform.position = m.blueSpawn + new Vector3(-16, 11, -5);
            gm.cam.transform.LookAt(m.blueSpawn + new Vector3(0, 0, 13));
            gm.cam.fieldOfView = 65;
            yield return new WaitForSeconds(0.3f);
            yield return Shot($"map{i + 1}_base.png");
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
            while (Time.time - t0 < 60f)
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

    static int Kills(GameManager gm) { int k = 0; foreach (var c in gm.chars) k += c.kills; return k; }

    IEnumerator AutoTest(GameManager gm)
    {
        float end = Time.realtimeSinceStartup + autotest;
        int mapIdx = 0;
        // -atteam red — игрок на автопилоте играет за красных (проверка, не даёт ли он перекос)
        var args = System.Environment.GetCommandLineArgs();
        Team pTeam = System.Array.IndexOf(args, "-atteam") >= 0 && System.Array.IndexOf(args, "red") >= 0 ? Team.Red : Team.Blue;
        int rB = 0, rR = 0, pB = 0, pR = 0, mB = 0, mR = 0; int pistolWonMatch = 0, rTot = 0;
        while (Time.realtimeSinceStartup < end)
        {
            gm.S.map = mapIdx % MapDB.All.Count;
            gm.S.autopilot = true;
            gm.S.roundsToWin = 3;
            gm.S.teamSize = 5;
            gm.S.team = pTeam;
            gm.StartMatch();
            Time.timeScale = 3f;
            float start = Time.realtimeSinceStartup;
            int lastRound = -1, killsAtStart = 0; bool got = false;
            int sb = 0, sr = 0; bool pistolBlue = false;
            float fkSum = 0; int fkN = 0;
            while (gm.phase != Phase.MatchOver && Time.realtimeSinceStartup < end)
            {
                if (gm.phase == Phase.Live)
                {
                    if (gm.round != lastRound) { lastRound = gm.round; killsAtStart = Kills(gm); got = false; }
                    if (!got && Kills(gm) > killsAtStart) { got = true; fkSum += Time.time - gm.liveStart; fkN++; }
                }
                if (gm.scoreBlue != sb || gm.scoreRed != sr)
                {
                    bool blueWon = gm.scoreBlue > sb;
                    if (blueWon) rB++; else rR++;
                    if (sb + sr == 0) { pistolBlue = blueWon; if (blueWon) pB++; else pR++; }
                    rTot++;
                    sb = gm.scoreBlue; sr = gm.scoreRed;
                }
                yield return null;
            }
            if (gm.phase == Phase.MatchOver)
            {
                bool bw = gm.scoreBlue > gm.scoreRed;
                if (bw) mB++; else mR++;
                if (bw == pistolBlue) pistolWonMatch++;
            }
            int mt = mB + mR;
            Debug.Log($"AUTOSTATS player={pTeam} matches={mB}:{mR} rounds={rB}:{rR} pistol={pB}:{pR} pistolWinnerWonMatch={pistolWonMatch}/{mt} roundsPerMatch={(mt > 0 ? (float)rTot / mt : 0):0.00}");
            int k = Kills(gm);
            string fk = fkN > 0 ? (fkSum / fkN).ToString("0.0") : "-";
            Debug.Log($"AUTOTEST map={gm.map.name} size={gm.map.W}x{gm.map.D} rounds={gm.round} score={gm.scoreBlue}:{gm.scoreRed} kills={k} firstKill={fk}s sec={Time.realtimeSinceStartup - start:0} errors={errors}");
            mapIdx++;
        }
        Debug.Log("AUTOTEST DONE errors=" + errors);
        Application.Quit();
    }
}
