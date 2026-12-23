namespace VisorRutes.Models;

/// <summary>Un tros de recorregut per comparar-hi les vegades que s'hi passa.</summary>
public sealed record Cami
{
    public required Guid Id { get; init; }
    public required string Nom { get; init; }

    /// <summary>La ruta d'on ha sortit, sencera. El camí va del punt Primer a l'Ultim.</summary>
    public required List<Punt> Punts { get; init; }
    public required int Primer { get; init; }
    public required int Ultim { get; init; }

    /// <summary>Metres que una ruta se'n pot separar.</summary>
    public required int Marge { get; init; }

    /// <summary>Ja s'ha buscat a totes les rutes que hi havia.</summary>
    public bool Revisat { get; set; }

    public List<Punt> Tros => Punts.GetRange(Primer, Ultim - Primer + 1);
}

/// <summary>Una passada desada. Ordre és 0 si la ruta només fa el camí un cop. Inici és hora local.</summary>
public sealed record PassadaDesada(Guid CamiId, Guid RutaId, int Ordre, DateTime? Inici, TimeSpan? Temps, double Metres);
