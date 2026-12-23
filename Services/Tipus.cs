namespace VisorRutes.Services;

/// <summary>Nom i color de cada tipus d'activitat.</summary>
public static class Tipus
{
    private static readonly Dictionary<string, (string Nom, string Color)> Coneguts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Run"] = ("Córrer", "#d9480f"),
        ["Trail Run"] = ("Trail", "#a61e4d"),
        ["Walk"] = ("Caminar", "#2b8a3e"),
        ["Hike"] = ("Excursió", "#5c7a00"),
        ["Ride"] = ("Bicicleta", "#1864ab"),
        ["Virtual Ride"] = ("Bici virtual", "#6741d9"),
        ["Backcountry Ski"] = ("Esquí de muntanya", "#0b7285"),
        ["Alpine Ski"] = ("Esquí alpí", "#9c36b5"),
        ["Snowshoe"] = ("Raquetes", "#495057"),
        ["Swim"] = ("Nedar", "#1098ad"),
        ["Workout"] = ("Entrenament", "#343a40"),
        [Altres] = ("Altres", "#343a40"),
    };

    public const string Altres = "Altres";

    public static IEnumerable<string> Tots => Coneguts.Keys;

    public static string Nom(string t) => Coneguts.TryGetValue(t, out var c) ? c.Nom : t;
    public static string Color(string t) => Coneguts.TryGetValue(t, out var c) ? c.Color : Coneguts[Altres].Color;

    /// <summary>Passa els noms que posen els rellotges als de Strava.</summary>
    public static string Normalitzar(string? t) => t?.ToLowerInvariant() switch
    {
        null or "" or "other" => Altres,
        "running" => "Run",
        "trail_running" => "Trail Run",
        "walking" => "Walk",
        "hiking" => "Hike",
        "biking" or "cycling" => "Ride",
        "swimming" => "Swim",
        _ => t,
    };
}
