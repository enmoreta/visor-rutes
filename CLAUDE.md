# Visor de rutes

Blazor WebAssembly (.NET 10) publicat a GitHub Pages: https://enmoreta.github.io/visor-rutes/. L'ús és al `README.md`.

- **El repositori és públic. No hi posis mai cap ruta**: són dades personals (diuen on viu algú i per on passa). El `.gitignore` ja n'exclou els formats.
- **Els fitxers només poden sortir del navegador si l'usuari ha entrat i prem «Desa».** És el que promet la pàgina.
- `global.json` fixa l'SDK 10. Al PC també hi ha l'11.
- Es publica amb `.github/workflows/pages.yml`, en dues feines (compilar i desplegar), com a verbs-irregulars.
- La branca local `servidor-local` guarda la primera versió, Blazor Server, que llegia directament una carpeta del PC. Va molt més ràpid amb milers de fitxers, però no es pot publicar.

## Supabase (rutes desades)

- Projecte propi, a part del de verbs-irregulars. Els usuaris (ara un, potser més endavant algú altre) es creen a mà al panell; els registres nous hi estan desactivats i han de continuar així. Cadascú només veu les seves rutes: abans que hi entri algú més, cal comprovar-ho amb dos usuaris de debò.
- La URL i la clau publishable són a `wwwroot/appsettings.json`: són públiques per disseny. La clau *secret* i les contrasenyes no han d'anar mai al repositori ni al xat. Qui pot veure què ho decideixen les regles (RLS) de `supabase/*.sql`: cada taula nova ha de tenir RLS, regles per `auth.uid()` i permisos només per a `authenticated`.
- Els `.sql` els executa l'usuari a l'SQL Editor, per ordre. Un canvi d'esquema és un fitxer nou, no una edició dels ja executats.
- `Services/Nuvol.cs` fa el login, renova la sessió i desa. L'original va comprimit al magatzem privat `rutes` (`<usuari>/<ruta>.gz`) i la fitxa, a la taula `rutes`. L'empremta (SHA-256 del contingut descomprimit) evita duplicats.
- A la llista, les rutes desades tenen `NuvolId` i un `Id` negatiu; les dels fitxers oberts, el número del fitxer.
- La columna `punts` té tots els punts amb les hores en format compacte (`Services/Compacte.cs`: 10 cm, 1 s; uns 7 kB per ruta), per buscar camins sense baixar els originals. No la demanis a la llista. Amb precisió d'1 m, el cercador perdia passades.
- «Desa-les totes» (`DesarTotes` a `Pages/Home.razor`) puja 4 rutes alhora i reintenta els errors passatgers. Es pot repetir sense duplicar res.
- `supabase-actiu.yml` evita que el projecte es posi en pausa.
- `Services/CercadorCamins.cs` encara no té pantalla: és per a la fase de camins (segments propis). Provat amb 10 segments i 3.037 activitats.

## Codi

- `wwwroot/mapa.js`: mapa (Leaflet), perfil i fitxers oberts (triats o arrossegats). Els `File` es queden al JavaScript, i el C# en demana els bytes pel número, que també és l'`Id` de la ruta.
- `Pages/Home.razor`: llista i filtres. `Services/Biblioteca.cs`: llegeix els fitxers i guarda les rutes. Al mapa hi van simplificades (5 m); en triar-ne una, es torna a llegir el fitxer sencer.
- `Services/Lector.cs`: llegeix GPX, TCX i FIT. El lector de FIT és propi i només agafa posició, altitud, hora i esport. Dues rareses dels XML: els TCX de Strava comencen amb espais, i algun GPX fa servir prefixos sense declarar.
- `Services/IndexStrava.cs`: si hi ha `activities.csv`, en surten el nom, el tipus, la data (UTC), la distància, la pujada i el temps. Si no, es calculen del traçat (pujada amb un llindar de 5 m).
- WebAssembly té un sol fil: mentre es llegeixen fitxers, cal cedir-lo de tant en tant perquè la pantalla es refresqui.
- L'alçada de les files de la llista (56 px) és a tres llocs: `AltFila`, `.ruta` a `app.css` i `mostrarFila` a `mapa.js`.
