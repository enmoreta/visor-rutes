using VisorRutes.Models;

namespace VisorRutes.Services;

public static class Geo
{
    private const double Rad = Math.PI / 180, MetresGrau = 6371000 * Rad;

    public static double Metres(Punt a, Punt b)
    {
        double dLat = (b.Lat - a.Lat) * Rad, dLon = (b.Lon - a.Lon) * Rad;
        var h = Math.Pow(Math.Sin(dLat / 2), 2)
            + Math.Cos(a.Lat * Rad) * Math.Cos(b.Lat * Rad) * Math.Pow(Math.Sin(dLon / 2), 2);
        return 2 * 6371000 * Math.Asin(Math.Min(1, Math.Sqrt(h)));
    }

    public static double Llargada(Tracat t) =>
        t.Trams.Sum(tram => tram.Zip(tram.Skip(1), Metres).Sum());

    /// <summary>Només compta les pujades de més de 5 m, perquè el soroll del GPS no l'infli.</summary>
    public static double? Pujada(Tracat t)
    {
        double? referencia = null;
        double pujada = 0;
        foreach (var p in t.Trams.SelectMany(x => x))
        {
            if (p.Ele is not { } e) continue;
            if (referencia is not { } r) { referencia = e; continue; }
            if (e - r >= 5) { pujada += e - r; referencia = e; }
            else if (r - e >= 5) referencia = e;
        }
        return referencia is null ? null : pujada;
    }

    /// <summary>Douglas-Peucker: treu els punts que se separen menys de <paramref name="tolerancia"/> metres de la línia.</summary>
    public static List<Punt> Simplificar(List<Punt> punts, double tolerancia)
    {
        if (punts.Count < 3) return punts;
        var kx = MetresGrau * Math.Cos(punts[0].Lat * Rad);
        var queda = new bool[punts.Count];
        queda[0] = queda[^1] = true;
        var pila = new Stack<(int, int)>();
        pila.Push((0, punts.Count - 1));
        while (pila.TryPop(out var t))
        {
            var (a, b) = t;
            double ax = punts[a].Lon * kx, ay = punts[a].Lat * MetresGrau;
            double dx = punts[b].Lon * kx - ax, dy = punts[b].Lat * MetresGrau - ay;
            double llarg2 = dx * dx + dy * dy, maxim = tolerancia * tolerancia;
            var millor = -1;
            for (var i = a + 1; i < b; i++)
            {
                double px = punts[i].Lon * kx - ax, py = punts[i].Lat * MetresGrau - ay;
                var u = llarg2 == 0 ? 0 : Math.Clamp((px * dx + py * dy) / llarg2, 0, 1);
                double ex = px - u * dx, ey = py - u * dy, d = ex * ex + ey * ey;
                if (d > maxim) { maxim = d; millor = i; }
            }
            if (millor < 0) continue;
            queda[millor] = true;
            pila.Push((a, millor));
            pila.Push((millor, b));
        }
        return punts.Where((_, i) => queda[i]).ToList();
    }

    /// <summary>Diu si el traçat passa per la zona, encara que no hi tingui cap punt a dins.</summary>
    public static bool Passa(Ruta r, Zona z)
    {
        if (!r.Limits.Toca(z)) return false;
        foreach (var t in r.Trams)
            for (var i = 0; i + 3 < t.Length; i += 2)
                if (Creua(t[i + 1] / 1e5, t[i] / 1e5, t[i + 3] / 1e5, t[i + 2] / 1e5, z)) return true;
        return false;
    }

    // Liang-Barsky: retalla el segment amb els quatre costats de la zona
    private static bool Creua(double x1, double y1, double x2, double y2, Zona z)
    {
        double t0 = 0, t1 = 1, dx = x2 - x1, dy = y2 - y1;
        return Costat(-dx, x1 - z.Oest) && Costat(dx, z.Est - x1) && Costat(-dy, y1 - z.Sud) && Costat(dy, z.Nord - y1);

        bool Costat(double p, double q)
        {
            if (p == 0) return q >= 0;
            var t = q / p;
            if (p < 0) { if (t > t1) return false; if (t > t0) t0 = t; }
            else { if (t < t0) return false; if (t < t1) t1 = t; }
            return true;
        }
    }
}
