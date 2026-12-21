# Visor de rutes

Blazor WebAssembly (.NET 10) publicat a GitHub Pages: https://enmoreta.github.io/visor-rutes/. L'ús és al `README.md`.

- **El repositori és públic. No hi posis mai cap ruta**: són dades personals (diuen on viu algú i per on passa). El `.gitignore` ja n'exclou els formats.
- **Els fitxers de l'usuari no poden sortir del navegador.** És el que promet la pàgina.
- `global.json` fixa l'SDK 10. Al PC també hi ha l'11.
- Es publica amb `.github/workflows/pages.yml`, en dues feines (compilar i desplegar), com a verbs-irregulars.
- La branca local `servidor-local` guarda la primera versió, Blazor Server, que llegia directament una carpeta del PC. Va molt més ràpid amb milers de fitxers, però no es pot publicar.

## Codi

- `wwwroot/mapa.js`: mapa (Leaflet), perfil i fitxers oberts (triats o arrossegats). Els `File` es queden al JavaScript, i el C# en demana els bytes pel número, que també és l'`Id` de la ruta.
- `Pages/Home.razor`: llista i filtres. `Services/Biblioteca.cs`: llegeix els fitxers i guarda les rutes. Al mapa hi van simplificades (5 m); en triar-ne una, es torna a llegir el fitxer sencer.
- `Services/Lector.cs`: llegeix GPX, TCX i FIT. El lector de FIT és propi i només agafa posició, altitud, hora i esport. Dues rareses dels XML: els TCX de Strava comencen amb espais, i algun GPX fa servir prefixos sense declarar.
- `Services/IndexStrava.cs`: si hi ha `activities.csv`, en surten el nom, el tipus, la data (UTC), la distància, la pujada i el temps. Si no, es calculen del traçat (pujada amb un llindar de 5 m).
- WebAssembly té un sol fil: mentre es llegeixen fitxers, cal cedir-lo de tant en tant perquè la pantalla es refresqui.
- L'alçada de les files de la llista (56 px) és a tres llocs: `AltFila`, `.ruta` a `app.css` i `mostrarFila` a `mapa.js`.
