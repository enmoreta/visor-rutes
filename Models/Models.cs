namespace VisorRutes.Models;

public readonly record struct Punt(double Lat, double Lon, double? Ele, DateTime? Hora);

/// <summary>El que surt de llegir un fitxer. Cada tram és una línia contínua.</summary>
public sealed class Tracat
{
    public List<List<Punt>> Trams { get; } = [];
    public string? Nom { get; set; }
    public string? Tipus { get; set; }
}

public sealed class Ruta
{
    public required int Id { get; init; }
    public required string Fitxer { get; init; }
    public required string Nom { get; init; }
    public required string Tipus { get; init; }
    public DateTime? Data { get; init; }
    public double Metres { get; init; }
    public double? Pujada { get; init; }
    public TimeSpan? Temps { get; init; }

    /// <summary>Traçat simplificat: per a cada tram, lat, lon, lat, lon… en graus × 100.000.</summary>
    public required int[][] Trams { get; init; }
    public required Zona Limits { get; init; }
}

public readonly record struct Zona(double Sud, double Oest, double Nord, double Est)
{
    public bool Toca(Zona z) => Sud <= z.Nord && Nord >= z.Sud && Oest <= z.Est && Est >= z.Oest;
}
