namespace VisorRutes.Services;

/// <summary>Com s'escriuen els temps i els ritmes.</summary>
public static class Text
{
    public static string Temps(TimeSpan t)
    {
        t = TimeSpan.FromSeconds(Math.Round(t.TotalSeconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t:mm\\:ss}" : t.ToString("m\\:ss");
    }

    /// <summary>En bicicleta i amb esquís de baixada, km/h; la resta, minuts per quilòmetre.</summary>
    public static string Ritme(TimeSpan t, double metres, string tipus) =>
        t <= TimeSpan.Zero || metres <= 0 ? ""
        : tipus.Contains("Ride") || tipus == "Alpine Ski" ? $"{metres / 1000 / t.TotalHours:N1} km/h"
        : $"{Temps(t / (metres / 1000))} /km";
}
