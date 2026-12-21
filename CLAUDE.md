# Visor de rutes

Blazor Server (.NET 10) d'ús local, sense publicar. L'ús és al `README.md`.

- És Server i no WebAssembly perquè l'exportació de Strava té uns 3.000 fitxers i 6 milions de punts: dins del navegador seria massa lent.
- `global.json` fixa l'SDK 10. Al PC també hi ha l'11.
- **No posis mai cap ruta al repositori**: són dades personals (diuen on viu i per on passa). El `.gitignore` ja exclou els formats de ruta. Només escolta a `localhost`, i `AllowedHosts` ha de continuar sent `localhost`.

## Codi

- `Services/Lector.cs`: llegeix GPX, TCX i FIT. El lector de FIT és propi i només agafa posició, altitud, hora i esport. Dues rareses dels XML: els TCX de Strava comencen amb espais, i algun GPX fa servir prefixos sense declarar.
- `Services/IndexStrava.cs`: si hi ha `activities.csv`, en surten el nom, el tipus, la data (UTC), la distància, la pujada i el temps. Si no, es calculen del traçat (pujada amb un llindar de 5 m, com a KidsBalcoEmporda).
- `Services/Biblioteca.cs`: singleton amb les rutes carregades. Al mapa hi van simplificades (5 m); en triar-ne una, es torna a llegir el fitxer sencer. La carpeta triada es desa a `dades/configuracio.json` (fora del git); la inicial és a `appsettings.json`.
- `Components/Pages/Home.razor`: llista i filtres. `wwwroot/mapa.js`: mapa (Leaflet) i perfil. Els traçats hi arriben per HTTP (`/api/tracats`), no per SignalR.
- L'alçada de les files de la llista (56 px) és a tres llocs: `AltFila`, `.ruta` a `app.css` i `mostrarFila` a `mapa.js`.

## Provar-ho

`dotnet run` (http://localhost:5256). En acabar, atura el servidor.
