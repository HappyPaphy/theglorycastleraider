using UnityEngine;

/// <summary>Something made a noise: every unaware enemy that hears it turns there and goes to have a look.</summary>
public static class StealthNoise
{
    private static float hushedUntil;

    /// <summary>For this long noises carry only a quarter as far (a sneak attack is quiet, but not next to another enemy).</summary>
    public static void Hush(float seconds) => hushedUntil = Time.time + seconds;

    public static void Make(Vector3 position, float radius)
    {
        if (Time.time < hushedUntil) { radius *= 0.25f; }
        if (radius <= 0f) { return; }
        if (Coop.IsClient) { CoopNet.ToHost(CoopMsg.Noise, w => { w.V3(position); w.Write(radius); }); return; } // the enemies listen on the host's PC

        for (int i = EnemyStealth.All.Count - 1; i >= 0; i--) { EnemyStealth.All[i].Hear(position, radius); }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetOnPlay() => hushedUntil = 0f;
}
