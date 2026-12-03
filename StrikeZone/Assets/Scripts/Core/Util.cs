using System.Collections.Generic;
using UnityEngine;

public enum Team { Blue, Red }

public static class Layers
{
    public const int Default = 0, Character = 8, Hitbox = 9, Smoke = 10, ViewModel = 11, Grenade = 12, Pickup = 13;
    public const int ShotMask = (1 << Default) | (1 << Hitbox);
    public const int WorldMask = 1 << Default;
    public const int SightMask = (1 << Default) | (1 << Smoke);
}

public static class U
{
    public static Team Other(Team t) => t == Team.Blue ? Team.Red : Team.Blue;
    public static string TeamName(Team t) => t == Team.Blue ? "Синие" : "Красные";
    public static Color TeamColor(Team t) => t == Team.Blue ? new Color(0.4f, 0.65f, 1f) : new Color(1f, 0.45f, 0.3f);

    public static void SetLayer(GameObject g, int layer)
    {
        foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
    }

    public static float YawTo(Vector3 from, Vector3 to)
    {
        var d = to - from;
        return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
    }

    public static float PitchTo(Vector3 from, Vector3 to)
    {
        var d = to - from;
        return Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
    }

    public static float HDist(Vector3 a, Vector3 b)
    {
        a.y = 0; b.y = 0;
        return Vector3.Distance(a, b);
    }

    public static T Pick<T>(IList<T> l) => l[Random.Range(0, l.Count)];

    public static void Shuffle<T>(IList<T> l)
    {
        for (int i = l.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (l[i], l[j]) = (l[j], l[i]);
        }
    }

    public static string Time(float t)
    {
        t = Mathf.Max(0, t);
        int s = Mathf.CeilToInt(t);
        return (s / 60) + ":" + (s % 60).ToString("00");
    }
}

public class RayDistComparer : IComparer<RaycastHit>
{
    public static readonly RayDistComparer I = new RayDistComparer();
    public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
}
