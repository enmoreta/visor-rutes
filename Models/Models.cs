namespace VisorRutes.Models;

public readonly record struct Punt(double Lat, double Lon, double? Ele, DateTime? Hora);

/// <summary>El que surt de llegir un fitxer. Cada tram és una línia contínua.</summary>
public sealed class Tracat
{
    public List<List<Punt>> Trams { get; } = [];
    public string? Nom { get; set; }
    public string? Tipus { get; set; }
}

public sealed record Ruta
{
    public required int Id { get; init; }
    public required string Fitxer { get; init; }
    public long Mida { get; init; }
    public required string Nom { get; init; }
    public required string Tipus { get; init; }
    public DateTime? Data { get; init; }
    public double Metres { get; init; }
    public double? Pujada { get; init; }
    public TimeSpan? Temps { get; init; }
    public string Notes { get; init; } = "";

    /// <summary>Si està desada a Supabase, el seu identificador. Si és un fitxer obert, null.</summary>
    public Guid? NuvolId { get; init; }

    /// <summary>SHA-256 del fitxer, només a les desades.</summary>
    public string? Empremta { get; init; }

    /// <summary>Ja s'hi han buscat els camins. Només a les desades.</summary>
    public bool Buscada { get; set; }

    /// <summary>Traçat simplificat: per a cada tram, lat, lon, lat, lon… en graus × 100.000.</summary>
    public required int[][] Trams { get; init; }
    public required Zona Limits { get; init; }
}

public readonly record struct Zona(double Sud, double Oest, double Nord, double Est)
{
    public static Zona De(int[][] trams)
    {
        int s = int.MaxValue, o = int.MaxValue, n = int.MinValue, e = int.MinValue;
        foreach (var t in trams)
            for (var i = 0; i + 1 < t.Length; i += 2)
                (s, n, o, e) = (Math.Min(s, t[i]), Math.Max(n, t[i]), Math.Min(o, t[i + 1]), Math.Max(e, t[i + 1]));
        return new Zona(s / 1e5, o / 1e5, n / 1e5, e / 1e5);
    }

    public bool Toca(Zona z) => Sud <= z.Nord && Nord >= z.Sud && Oest <= z.Est && Est >= z.Oest;
}
