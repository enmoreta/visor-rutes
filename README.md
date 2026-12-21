# Visor de rutes

Webapp local (Blazor Server, .NET 10) per veure sobre un mapa totes les rutes d'una carpeta de l'ordinador. Està pensada per a l'exportació de Strava (`G:\strava`), però serveix per a qualsevol carpeta amb fitxers GPX, TCX o FIT, comprimits (`.gz`) o no. També busca a les subcarpetes.

## Engegar-lo

```powershell
dotnet run --project C:\Codi\VisorRutes
```

I obrir http://localhost:5256. Per aturar-lo, Ctrl+C.

## Què s'hi pot fer

- Veure totes les rutes alhora, amb un color per tipus d'activitat. On es passa més sovint, el color és més intens.
- Filtrar pel nom, les dates, el tipus o pel tros de mapa que es veu.
- Clicar una ruta, a la llista o al mapa, per veure'n les dades i el perfil. En passar el ratolí pel perfil, el punt es mou pel mapa.
- Canviar el mapa de fons: OpenStreetMap, o el topogràfic i la foto aèria de l'ICGC.
- Canviar de carpeta a dalt a l'esquerra. L'app recorda l'última. **Actualitza** la torna a llegir.

## Privacitat

Les rutes no surten de l'ordinador, i l'app només es pot obrir des del mateix ordinador. L'única cosa que va a internet és la petició de les imatges del mapa (i de la llibreria Leaflet): el servidor del mapa sap quina zona es mira, però no les rutes.
