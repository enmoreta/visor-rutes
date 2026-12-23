# Visor de rutes

Web per veure sobre un mapa les rutes que tens a l'ordinador: https://enmoreta.github.io/visor-rutes/

Obre fitxers GPX, TCX o FIT, comprimits (`.gz`) o no, d'un en un o una carpeta sencera. També s'hi poden arrossegar.

## Què s'hi pot fer

- Veure la ruta al mapa amb la distància, la pujada, el temps i el perfil. En passar el ratolí pel perfil, el punt es mou pel mapa.
- Obrir moltes rutes alhora i filtrar-les pel nom, les dates, el tipus o pel tros de mapa que es veu.
- Obrir la carpeta d'una exportació de Strava: agafa els noms i les xifres d'`activities.csv`. Amb milers d'activitats triga uns minuts.
- Canviar el mapa de fons: OpenStreetMap, o el topogràfic i la foto aèria de l'ICGC.

## Privacitat

Els fitxers es llegeixen dins del navegador i no s'envien enlloc, tret que hagis entrat amb un usuari i premis **Desa**. Sense entrar, en tancar la pàgina no en queda res. A internet només s'hi demanen les imatges del mapa i la llibreria Leaflet: el servidor del mapa sap quina zona es mira, però no la ruta.

## Rutes desades

Amb usuari es poden desar rutes a Supabase (fitxer, descripció, activitat, data i notes), editar-les i esborrar-les. Amb els **camins**, es tria un tros de recorregut i es comparen els temps de totes les vegades que s'hi ha passat. També es pot obrir tota una carpeta, com l'exportació de Strava, i desar-la de cop. És per a ús personal: no s'hi pot registrar ningú.

## Desenvolupament

Blazor WebAssembly, .NET 10. Per provar-ho, `dotnet run` i obrir http://localhost:5256. Cada push a `main` la publica a GitHub Pages.
