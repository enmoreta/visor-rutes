using System.IO.Compression;
using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>
/// Desa tots els punts d'una ruta en pocs bytes: posició (10 cm), altitud (10 cm) i hora (1 s).
/// De cada columna es guarden les diferències amb el punt anterior, tot comprimit i en base 64.
/// </summary>
public static class Compacte
{
    private const byte Versio = 1;

    public static string Codificar(Tracat t)
    {
        using var sortida = new MemoryStream();
        using (var gzip = new GZipStream(sortida, CompressionLevel.Optimal))
        using (var b = new BinaryWriter(gzip))
        {
            b.Write(Versio);
            b.Write7BitEncodedInt(t.Trams.Count);
            foreach (var tram in t.Trams)
            {
                var ele = Omplir(tram.Select(p => p.Ele is { } e ? (long?)Math.Round(e * 10) : null));
                var hores = Omplir(tram.Select(p => p.Hora is { } h ? (long?)Math.Round((h - DateTime.UnixEpoch).TotalSeconds) : null));
                b.Write7BitEncodedInt(tram.Count);
                b.Write((byte)((ele != null ? 1 : 0) | (hores != null ? 2 : 0)));
                Columna(b, tram.Select(p => (long)Math.Round(p.Lat * 1e6)));
                Columna(b, tram.Select(p => (long)Math.Round(p.Lon * 1e6)));
                if (ele != null) Columna(b, ele);
                if (hores != null) Columna(b, hores);
            }
        }
        return Convert.ToBase64String(sortida.ToArray());
    }

    public static Tracat Descodificar(string text)
    {
        using var gzip = new GZipStream(new MemoryStream(Convert.FromBase64String(text)), CompressionMode.Decompress);
        using var b = new BinaryReader(gzip);
        if (b.ReadByte() != Versio) throw new InvalidDataException("Versió desconeguda");
        var t = new Tracat();
        for (var trams = b.Read7BitEncodedInt(); trams > 0; trams--)
        {
            var n = b.Read7BitEncodedInt();
            var que = b.ReadByte();
            long[] lat = Columna(b, n), lon = Columna(b, n);
            var ele = (que & 1) != 0 ? Columna(b, n) : null;
            var hores = (que & 2) != 0 ? Columna(b, n) : null;
            List<Punt> tram = new(n);
            for (var i = 0; i < n; i++)
                tram.Add(new Punt(lat[i] / 1e6, lon[i] / 1e6, ele?[i] / 10.0, hores != null ? DateTime.UnixEpoch.AddSeconds(hores[i]) : null));
            t.Trams.Add(tram);
        }
        return t;
    }

    // Si a algun punt li falta el valor, hi posa el de l'anterior. Si no en té cap, null.
    private static List<long>? Omplir(IEnumerable<long?> valors)
    {
        var v = valors.ToList();
        if (v.FirstOrDefault(x => x != null) is not { } ultim) return null;
        List<long> r = new(v.Count);
        foreach (var x in v) r.Add(ultim = x ?? ultim);
        return r;
    }

    private static void Columna(BinaryWriter b, IEnumerable<long> valors)
    {
        long abans = 0;
        foreach (var v in valors)
        {
            var d = v - abans;
            b.Write7BitEncodedInt64((d << 1) ^ (d >> 63));      // els negatius petits també ocupen poc
            abans = v;
        }
    }

    private static long[] Columna(BinaryReader b, int n)
    {
        var r = new long[n];
        long abans = 0;
        for (var i = 0; i < n; i++)
        {
            var d = b.Read7BitEncodedInt64();
            r[i] = abans += (long)((ulong)d >> 1) ^ -(d & 1);
        }
        return r;
    }
}
