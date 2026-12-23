using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>Una vegada que una ruta fa un camí sencer. Temps és null si el fitxer no porta hores.</summary>
public sealed record Passada(DateTime? Inici, TimeSpan? Temps, double Metres, double DesviacioMitjana);

/// <summary>
/// Troba les passades d'un camí dins d'una ruta: comença a prop de l'inici, el segueix sencer
/// sense sortir del marge (tret de petites errades del GPS) i arriba al final, en el mateix sentit.
/// </summary>
public sealed class CercadorCamins
{
    private const double MetresGrau = 6371000 * Math.PI / 180;
    private const double Pas = 5;              // les rutes es miren cada 5 m com a molt
    private const double ForaSeguits = 60;     // metres seguits que es pot sortir del marge
    private const double ForaTotal = 0.10;     // part del camí que es pot fer fora del marge

    public const double GairebeTot = 0.85;     // qui arriba fins aquí i no acaba, «gairebé» ha fet el camí

    private const double SaltMaxim = 150;      // tros de camí que es pot saltar de cop (p. ex. una anada i tornada curta)

    private readonly double lat0, lon0, kx, marge;
    private readonly double[] cx, cy, cs;      // el camí en metres, i la distància des de l'inici
    private readonly (double X, double Y) gairebeFinal;

    public double Llargada => cs[^1];

    public CercadorCamins(IReadOnlyList<Punt> cami, double margeMetres = 25)
    {
        if (cami.Count < 2) throw new ArgumentException("El camí ha de tenir com a mínim dos punts");
        marge = margeMetres;
        (lat0, lon0) = (cami[0].Lat, cami[0].Lon);
        kx = MetresGrau * Math.Cos(lat0 * Math.PI / 180);
        List<(double X, double Y, double S)> p = [(0, 0, 0)];
        foreach (var q in cami.Skip(1))
        {
            var (x, y) = Pla(q);
            var d = Distancia(x, y, p[^1].X, p[^1].Y);
            if (d >= 1) p.Add((x, y, p[^1].S + d));
        }
        if (p.Count < 2) throw new ArgumentException("El camí no té llargada");
        cx = [.. p.Select(q => q.X)];
        cy = [.. p.Select(q => q.Y)];
        cs = [.. p.Select(q => q.S)];
        var k = 1;
        while (k < cs.Length - 1 && cs[k] < Llargada * GairebeTot) k++;
        gairebeFinal = (cx[k], cy[k]);
    }

    /// <summary>
    /// Mira, amb el traçat simplificat, si la ruta passa per l'inici i a la vora de gairebé el final.
    /// No exigeix el final: així també se sap quantes es perden als últims metres.
    /// </summary>
    public bool PotPassar(Ruta ruta) => Passa(ruta, 0, 0, marge + 10) && Passa(ruta, gairebeFinal.X, gairebeFinal.Y, marge + SaltMaxim);

    private bool Passa(Ruta ruta, double x, double y, double metres)
    {
        double lat = lat0 + y / MetresGrau, lon = lon0 + x / kx, gLat = metres / MetresGrau, gLon = metres / kx;
        if (!ruta.Limits.Toca(new Zona(lat - gLat, lon - gLon, lat + gLat, lon + gLon))) return false;
        foreach (var t in ruta.Trams)
            for (var i = 0; i + 1 < t.Length; i += 2)
            {
                var (bx, by) = Pla(new Punt(t[i] / 1e5, t[i + 1] / 1e5, null, null));
                var (ax, ay) = i == 0 ? (bx, by) : Pla(new Punt(t[i - 2] / 1e5, t[i - 1] / 1e5, null, null));
                double dx = bx - ax, dy = by - ay, llarg2 = dx * dx + dy * dy;
                var u = llarg2 == 0 ? 0 : Math.Clamp(((x - ax) * dx + (y - ay) * dy) / llarg2, 0, 1);
                if (Distancia(x, y, ax + u * dx, ay + u * dy) <= metres) return true;
            }
        return false;
    }

    public List<Passada> Buscar(Tracat ruta) => Buscar(ruta, out _);

    /// <param name="finsOn">Fins a quin metre del camí ha arribat la ruta que més l'ha seguit.</param>
    public List<Passada> Buscar(Tracat ruta, out double finsOn)
    {
        finsOn = 0;
        List<Passada> passades = [];
        foreach (var tram in ruta.Trams)
        {
            var r = Preparar(tram);
            for (var i = 0; i < r.Length; i++)
            {
                if (Distancia(r[i].X, r[i].Y, 0, 0) > marge) continue;
                // De tota l'estona que és a prop de l'inici, el moment que hi passa més a la vora
                var inici = i;
                for (; i < r.Length && Distancia(r[i].X, r[i].Y, 0, 0) <= marge; i++)
                    if (Distancia(r[i].X, r[i].Y, 0, 0) <= Distancia(r[inici].X, r[inici].Y, 0, 0)) inici = i;
                if (Seguir(r, inici, ref finsOn) is not { } f) continue;
                passades.Add(f.Passada);
                // Un camí circular acaba on comença: el final d'una volta pot ser l'inici de la següent
                i = Math.Max(inici, f.Final - (int)(2 * marge / Pas) - 1);
                while (i < f.Final && Distancia(r[i].X, r[i].Y, 0, 0) > marge) i++;
                i--;
            }
        }
        return passades;
    }

    private readonly record struct Mostra(double X, double Y, double S, DateTime? Hora);

    private (Passada Passada, int Final)? Seguir(Mostra[] r, int inici, ref double finsOn)
    {
        double s = 0, fora = 0, foraTotal = 0, desviacio = 0;
        var tros = 0;
        var n = 0;
        for (var i = inici; i < r.Length; i++)
        {
            var moguts = i == inici ? 0 : r[i].S - r[i - 1].S;
            if (r[i].S - r[inici].S > Llargada * 1.3 + 4 * marge) return null;

            // Només es mira el tros de camí on pot ser ara: així no salta a un altre tros que passi a la vora
            var (d, on) = Projectar(r[i].X, r[i].Y, s - 10, s + 15 + 1.5 * (moguts + fora), ref tros);
            if (d > marge)
            {
                // Potser la ruta s'ha saltat un tros curt del camí: el que se salta compta com a fora
                var (lluny, onLluny) = Projectar(r[i].X, r[i].Y, s, s + SaltMaxim, ref tros);
                if (lluny <= marge)
                {
                    foraTotal += onLluny - s;
                    if (foraTotal > Math.Max(ForaSeguits, Llargada * ForaTotal)) return null;
                    (d, on) = (lluny, onLluny);
                }
            }
            if (d <= marge)
            {
                s = Math.Max(s, on);
                finsOn = Math.Max(finsOn, s);
                fora = 0;
                desviacio += d;
                n++;
            }
            else
            {
                fora += moguts;
                foraTotal += moguts;
                if (fora > ForaSeguits || foraTotal > Math.Max(ForaSeguits, Llargada * ForaTotal)) return null;
            }

            if (s < Llargada - marge) continue;
            // Ja hi és: el final és el punt més proper a l'últim punt del camí
            var final = i;
            for (var j = i; j < r.Length && r[j].S - r[i].S <= 3 * marge; j++)
                if (AlFinal(r[j]) < AlFinal(r[final])) final = j;
            if (AlFinal(r[final]) > marge) continue;
            return (new Passada(r[inici].Hora, r[final].Hora - r[inici].Hora, r[final].S - r[inici].S, desviacio / n), final);
        }
        return null;
    }

    private double AlFinal(Mostra m) => Distancia(m.X, m.Y, cx[^1], cy[^1]);

    /// <summary>El punt més proper del camí entre dues distàncies des de l'inici.</summary>
    private (double Distancia, double S) Projectar(double x, double y, double desDe, double finsA, ref int tros)
    {
        while (tros > 0 && cs[tros] > desDe) tros--;
        while (tros < cs.Length - 2 && cs[tros + 1] < desDe) tros++;
        double millor = double.MaxValue, on = desDe;
        for (var k = tros; k < cs.Length - 1 && cs[k] <= finsA; k++)
        {
            double dx = cx[k + 1] - cx[k], dy = cy[k + 1] - cy[k], llarg = cs[k + 1] - cs[k];
            var u = ((x - cx[k]) * dx + (y - cy[k]) * dy) / (llarg * llarg);
            u = Math.Clamp(u, Math.Clamp((desDe - cs[k]) / llarg, 0, 1), Math.Clamp((finsA - cs[k]) / llarg, 0, 1));
            var d = Distancia(x, y, cx[k] + u * dx, cy[k] + u * dy);
            if (d < millor) (millor, on) = (d, cs[k] + u * llarg);
        }
        return (millor, on);
    }

    // Passa la ruta a metres i hi afegeix punts on n'hi ha pocs, amb l'hora que hi tocaria
    private Mostra[] Preparar(List<Punt> tram)
    {
        List<Mostra> r = [];
        foreach (var p in tram)
        {
            var (x, y) = Pla(p);
            if (r.Count == 0) { r.Add(new Mostra(x, y, 0, p.Hora)); continue; }
            var a = r[^1];
            var d = Distancia(x, y, a.X, a.Y);
            var trossos = d > 2000 ? 1 : Math.Max(1, (int)Math.Ceiling(d / Pas));
            for (var k = 1; k <= trossos; k++)
            {
                var u = (double)k / trossos;
                r.Add(new Mostra(a.X + u * (x - a.X), a.Y + u * (y - a.Y), a.S + u * d, a.Hora + u * (p.Hora - a.Hora)));
            }
        }
        return [.. r];
    }

    private (double X, double Y) Pla(Punt p) => ((p.Lon - lon0) * kx, (p.Lat - lat0) * MetresGrau);

    private static double Distancia(double x1, double y1, double x2, double y2) =>
        Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
}
