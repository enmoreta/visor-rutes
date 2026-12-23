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
- En desar, si ja hi ha una ruta que comença gairebé a la mateixa hora i fa una distància semblant (`Biblioteca.Semblen`), avisa: és la mateixa sortida d'un altre fitxer. «Desa-les totes» se la salta.

## Camins (segments propis)

- Un camí és un tros d'una ruta. A `camins` s'hi desa la ruta d'origen sencera i quins punts en són l'inici i el final: així es poden tornar a moure, també enfora.
- `Services/CercadorCamins.cs` troba les passades: comença a prop de l'inici, segueix el camí en el mateix sentit sense sortir del marge i arriba al final. Al revés no compta, i el temps inclou les parades. `PotPassar` descarta amb el traçat simplificat, abans de baixar punts. Provat amb 97 segments de Strava i 3.037 activitats: no perd cap passada. Si es toca, cal tornar-ho a comparar.
- `Services/Camins.cs` busca el que falta: `camins.revisat` vol dir que ja s'ha buscat a totes les rutes, i `rutes.buscada`, que ja s'hi han buscat els camins. Es marca al final, i si es talla torna a començar aquell camí. Canviar l'inici, el final o el marge el torna a deixar pendent.
- Si moltes rutes fan el 85 % del camí i no l'acaben, avisa que potser el final és en un mal lloc.
- Cada activitat (córrer, caminar…) es classifica per separat.

## Codi

- `wwwroot/mapa.js`: mapa (Leaflet), perfil i fitxers oberts (triats o arrossegats). Els `File` es queden al JavaScript, i el C# en demana els bytes pel número, que també és l'`Id` de la ruta. Es publica amb un codi al nom (`StaticWebAssetFingerprintPattern` al `.csproj`, i l'`importmap` d'`index.html`), i `app.css`, amb `?v=` (ho fa el workflow): GitHub Pages fa guardar els fitxers 10 minuts, i amb el mateix nom el navegador barrejava versions.
- `Pages/Home.razor`: llista i filtres. `Services/Biblioteca.cs`: llegeix els fitxers i guarda les rutes. Al mapa hi van simplificades (5 m); en triar-ne una, es torna a llegir el fitxer sencer.
- `Services/Lector.cs`: llegeix GPX, TCX i FIT. El lector de FIT és propi i només agafa posició, altitud, hora i esport. Dues rareses dels XML: els TCX de Strava comencen amb espais, i algun GPX fa servir prefixos sense declarar.
- `Services/IndexStrava.cs`: si hi ha `activities.csv`, en surten el nom, el tipus, la data (UTC), la distància, la pujada i el temps. Si no, es calculen del traçat (pujada amb un llindar de 5 m).
- WebAssembly té un sol fil: mentre es llegeixen fitxers, cal cedir-lo de tant en tant perquè la pantalla es refresqui.
- L'alçada de les files de la llista (56 px) és a tres llocs: `AltFila`, `.ruta` a `app.css` i `mostrarFila` a `mapa.js`.
