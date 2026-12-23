// El mapa, el perfil i els fitxers que s'obren. La llista i els filtres són a Pages/Home.razor.
const ICGC = "https://geoserveis.icgc.cat/servei/catalunya/mapa-base/wmts";
const creditIcgc = '&copy; <a href="https://www.icgc.cat">ICGC</a>';

let mapa, dotnet, capa, capaTriada, capaCami, marcador, llenç, damunt, damuntCami;
let tros = null;              // el camí que s'està retallant
let hiHaRuta = false, hiHaCami = false;
let linies = new Map();      // id → { linia, color }
let perEnquadrar = false;
const fitxers = [];           // els File oberts; el número de cada ruta és la posició aquí

export function iniciar(ref) {
  dotnet = ref;
  mapa = L.map("mapa").setView([41.8, 1.8], 8);
  const bases = {
    "OpenStreetMap": L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", { maxZoom: 19, attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>' }),
    "Topogràfic (ICGC)": L.tileLayer(`${ICGC}/topografic/MON3857NW/{z}/{x}/{y}.png`, { maxZoom: 19, attribution: creditIcgc }),
    "Foto aèria (ICGC)": L.tileLayer(`${ICGC}/orto/MON3857NW/{z}/{x}/{y}.png`, { maxZoom: 19, attribution: creditIcgc }),
  };
  const guardada = localStorage.getItem("mapa-base");
  (bases[guardada] ?? bases["OpenStreetMap"]).addTo(mapa);
  L.control.layers(bases).addTo(mapa);
  L.control.scale({ imperial: false }).addTo(mapa);
  mapa.on("baselayerchange", (e) => localStorage.setItem("mapa-base", e.name));

  // Marge per encertar les línies primes amb el ratolí
  llenç = L.canvas({ tolerance: 6, padding: 0.3 });
  // La ruta triada va en SVG i en una capa pròpia: un segon llenç taparia els clics a les altres rutes
  mapa.createPane("triada").style.zIndex = 450;
  damunt = L.svg({ pane: "triada" });
  // I el camí, per sobre de tot: si no, la ruta triada el taparia
  mapa.createPane("cami").style.zIndex = 460;
  damuntCami = L.svg({ pane: "cami" });
  capa = L.layerGroup().addTo(mapa);
  capaTriada = L.layerGroup().addTo(mapa);
  capaCami = L.layerGroup().addTo(mapa);

  mapa.on("moveend", enviarZona);
  new ResizeObserver(() => mapa.invalidateSize()).observe(document.getElementById("mapa"));
  enviarZona();

  for (const id of ["tria-fitxers", "tria-carpeta"]) {
    const input = document.getElementById(id);
    input.addEventListener("change", () => {
      obrir([...input.files].map((f) => [f.webkitRelativePath || f.name, f]));
      input.value = "";               // per poder tornar a triar el mateix
    });
  }
  document.addEventListener("dragover", (e) => { e.preventDefault(); document.body.classList.add("arrossegant"); });
  document.addEventListener("dragleave", (e) => { if (!e.relatedTarget) document.body.classList.remove("arrossegant"); });
  document.addEventListener("drop", async (e) => {
    e.preventDefault();
    document.body.classList.remove("arrossegant");
    // S'han d'agafar totes abans del primer await: després el navegador les buida
    const entrades = [...e.dataTransfer.items].map((i) => i.webkitGetAsEntry?.()).filter(Boolean);
    const trobats = [];
    for (const entrada of entrades) await recorrer(entrada, trobats);
    if (trobats.length) obrir(trobats);
  });
}

async function recorrer(entrada, trobats) {
  if (entrada.isFile) {
    trobats.push([entrada.fullPath.slice(1), await new Promise((be, mal) => entrada.file(be, mal))]);
    return;
  }
  const lector = entrada.createReader();
  // readEntries en dona com a molt 100 cada vegada
  for (;;) {
    const tros = await new Promise((be, mal) => lector.readEntries(be, mal));
    if (!tros.length) return;
    for (const e of tros) await recorrer(e, trobats);
  }
}

function obrir(nous) {
  // De les carpetes grans (l'exportació de Strava porta fotos) només interessa això
  const utils = nous.filter(([cami]) => /\.(gpx|tcx|fit)(\.gz)?$|(^|\/)activities\.csv$/i.test(cami));
  dotnet.invokeMethodAsync("Obrir", utils.map(([cami, f]) => ({ num: fitxers.push(f) - 1, cami, mida: f.size })));
}

export async function llegirFitxer(num) {
  return new Uint8Array(await fitxers[num].arrayBuffer());
}

function enviarZona() {
  const b = mapa.getBounds();
  dotnet.invokeMethodAsync("ZonaVista", b.getSouth(), b.getWest(), b.getNorth(), b.getEast());
}

export function afegir(rutes) {
  for (const r of rutes) {
    const punts = r.trams.map((t) => {
      const p = [];
      for (let i = 0; i < t.length; i += 2) p.push([t[i] / 1e5, t[i + 1] / 1e5]);
      return p;
    });
    const linia = L.polyline(punts, { renderer: llenç, color: r.color, weight: 2, opacity: 0.45, smoothFactor: 1.5 });
    linia.on("click", (e) => { L.DomEvent.stopPropagation(e); dotnet.invokeMethodAsync("ClicAlMapa", r.id); });
    const nom = document.createElement("span");
    nom.textContent = r.nom;
    linia.bindTooltip(nom, { sticky: true });
    linies.set(r.id, { linia, color: r.color });
  }
}

export function treure(ids) {
  destriar();
  for (const id of ids) {
    const l = linies.get(id);
    if (l) capa.removeLayer(l.linia);
    linies.delete(id);
    if (id >= 0) fitxers[id] = null;  // les posicions no es reaprofiten
  }
}

export function filtrar(visibles) {
  const mostrar = new Set(visibles);
  // Amb moltes rutes, les línies van fines i transparents perquè es vegi per on es passa més
  const estil = visibles.length <= 30 ? { weight: 3, opacity: 0.85 } : { weight: 2, opacity: 0.45 };
  for (const [id, { linia }] of linies) {
    if (linia.options.weight !== estil.weight) linia.setStyle(estil);
    if (mostrar.has(id)) { if (!capa.hasLayer(linia)) capa.addLayer(linia); }
    else if (capa.hasLayer(linia)) capa.removeLayer(linia);
  }
}

// Una sola ruta feta de viatge obligaria a veure mig món: s'enquadra on n'hi ha més
export function enquadrar(ids) {
  const centres = ids.map((id) => linies.get(id).linia.getBounds().getCenter());
  const mig = (v) => v.sort((a, b) => a - b)[v.length >> 1];
  const lat = mig(centres.map((c) => c.lat)), lon = mig(centres.map((c) => c.lng));
  const zona = L.latLngBounds([[lat, lon]]);
  ids.forEach((id, i) => {
    if (Math.abs(centres[i].lat - lat) < 0.15 && Math.abs(centres[i].lng - lon) < 0.2) zona.extend(linies.get(id).linia.getBounds());
  });
  mapa.fitBounds(zona, { maxZoom: 14 });
}

export function triar(id, enquadrar) {
  destriar();
  fons(hiHaRuta = true);
  perEnquadrar = enquadrar;
  if (enquadrar) mapa.fitBounds(linies.get(id).linia.getBounds(), { padding: [40, 40], maxZoom: 17, animate: false });
}

export function detall(id, trams) {
  destriar();
  fons(hiHaRuta = true);
  const { color } = linies.get(id);
  const punts = trams.map((t) => t.map((p) => [p[0], p[1]]));
  capaTriada.addLayer(L.polyline(punts, { color: "#fff", weight: 8, opacity: 0.95, interactive: false, renderer: damunt }));
  capaTriada.addLayer(L.polyline(punts, { color, weight: 4, opacity: 1, interactive: false, renderer: damunt }));
  const extrem = (p, fons, nom) => capaTriada.addLayer(L.circleMarker(p, { radius: 7, color: "#fff", weight: 3, fillColor: fons, fillOpacity: 1, renderer: damunt }).bindTooltip(nom));
  extrem(punts.at(-1).at(-1), "#212529", "Arribada");
  extrem(punts[0][0], "#2b8a3e", "Sortida");
  dibuixarPerfil(trams.flat().filter((p) => p[3] != null), color);

  // La fitxa i el perfil han fet el mapa més petit.
  mapa.invalidateSize({ pan: false });
  if (perEnquadrar) mapa.fitBounds(linies.get(id).linia.getBounds(), { padding: [40, 40], maxZoom: 17, animate: false });
}

export function destriar() {
  marcador = null;
  capaTriada.clearLayers();
  hiHaRuta = false;
  fons();
  document.getElementById("perfil").replaceChildren();
}

// Amb una ruta o un camí triats, les altres rutes queden al fons
function fons() {
  mapa.getContainer().classList.toggle("amb-triada", hiHaRuta || hiHaCami);
}

const COLOR_CAMI = "#7048e8";
const liniaCami = (punts) => [
  L.polyline(punts, { color: "#fff", weight: 7, opacity: 0.9, interactive: false, renderer: damuntCami }),
  L.polyline(punts, { color: COLOR_CAMI, weight: 3.5, opacity: 1, dashArray: "10 8", lineCap: "butt", interactive: false, renderer: damuntCami }),
];

export function treureCami() {
  tros = null;
  hiHaCami = false;
  capaCami.clearLayers();
  fons();
}

// Ensenya un camí. Es queda al mapa encara que després es triï una ruta que hi passa.
export function cami(punts, enquadrar) {
  treureCami();
  hiHaCami = true;
  fons();
  liniaCami(punts).forEach((l) => capaCami.addLayer(l));
  const extrem = (p, color, nom) => capaCami.addLayer(L.circleMarker(p, { radius: 6, color: "#fff", weight: 2, fillColor: color, fillOpacity: 1, renderer: damuntCami }).bindTooltip(nom));
  extrem(punts.at(-1), "#212529", "Final del camí");
  extrem(punts[0], "#2b8a3e", "Inici del camí");
  mapa.invalidateSize({ pan: false });
  if (enquadrar) mapa.fitBounds(L.latLngBounds(punts), { padding: [40, 40], maxZoom: 17, animate: false });
}

// Retallar un camí: la ruta sencera al fons, i dues boles que s'arrosseguen per sobre
export function retallar(punts, primer, ultim) {
  destriar();
  treureCami();
  hiHaCami = true;
  fons();
  capaCami.addLayer(L.polyline(punts, { color: "#fff", weight: 7, opacity: 0.9, interactive: false, renderer: damuntCami }));
  capaCami.addLayer(L.polyline(punts, { color: "#868e96", weight: 3, opacity: 1, interactive: false, renderer: damuntCami }));
  const linies = liniaCami([]);
  linies.forEach((l) => capaCami.addLayer(l));
  const bola = (classe, nom, quin) => {
    const m = L.marker(punts[0], { draggable: true, autoPan: true, title: nom, alt: nom, icon: L.divIcon({ className: "bola " + classe, iconSize: [22, 22] }) });
    m.on("drag", () => { posar(quin, mesProper(m.getLatLng(), tros[quin])); });
    m.on("dragend", () => { pintarTros(); dotnet.invokeMethodAsync("TrosMogut", tros.primer, tros.ultim); });
    capaCami.addLayer(m);
    return m;
  };
  tros = { punts, primer, ultim, linies };
  tros.boles = { ultim: bola("final", "Final del camí", "ultim"), primer: bola("inici", "Inici del camí", "primer") };
  pintarTros();
  mapa.invalidateSize({ pan: false });
  mapa.fitBounds(L.latLngBounds(punts.slice(primer, ultim + 1)), { padding: [40, 40], maxZoom: 17, animate: false });
}

export function moureTros(primer, ultim) {
  if (!tros) return;
  tros.primer = primer;
  tros.ultim = ultim;
  pintarTros();
}

function posar(quin, i) {
  tros[quin] = quin === "primer" ? Math.min(i, tros.ultim - 1) : Math.max(i, tros.primer + 1);
  const p = tros.punts.slice(tros.primer, tros.ultim + 1);
  tros.linies.forEach((l) => l.setLatLngs(p));
}

function pintarTros() {
  posar("primer", tros.primer);
  tros.boles.primer.setLatLng(tros.punts[tros.primer]);
  tros.boles.ultim.setLatLng(tros.punts[tros.ultim]);
}

// Si la ruta passa dues vegades pel mateix lloc, agafa la vegada més propera a on era la bola
function mesProper(lloc, on) {
  const kx = Math.cos((lloc.lat * Math.PI) / 180) * 111195;
  const d = tros.punts.map((p) => Math.hypot((p[0] - lloc.lat) * 111195, (p[1] - lloc.lng) * kx));
  const limit = d.reduce((a, b) => Math.min(a, b), Infinity) + 15;
  let millor = -1;
  for (let i = 0; i < d.length; i++) {
    if (d[i] > limit) continue;
    let j = i;
    while (i + 1 < d.length && d[i + 1] <= limit) if (d[++i] < d[j]) j = i;   // de cada passada, el punt més a la vora
    if (millor < 0 || Math.abs(j - on) < Math.abs(millor - on)) millor = j;
  }
  return millor;
}

export function mostrarFila(dalt) {
  const llista = document.getElementById("llista");
  if (dalt < llista.scrollTop || dalt + 56 > llista.scrollTop + llista.clientHeight) llista.scrollTop = dalt - llista.clientHeight / 2;
}

const num = (n, d = 0) => n.toLocaleString("ca-ES", { minimumFractionDigits: d, maximumFractionDigits: d });

function dibuixarPerfil(punts, color) {
  const lloc = document.getElementById("perfil");
  const total = punts.at(-1)?.[2];
  if (punts.length < 2 || !total) { lloc.textContent = "Aquesta ruta no té altituds."; return; }

  const W = 1000, H = 100;
  let min = Infinity, max = -Infinity;
  for (const p of punts) { min = Math.min(min, p[3]); max = Math.max(max, p[3]); }
  const alt = Math.max(max - min, 30);
  const x = (p) => (p[2] / total) * W, y = (p) => H - 4 - ((p[3] - min) / alt) * (H - 10);
  const pas = Math.max(1, Math.floor(punts.length / 1000));
  const d = punts.filter((_, i) => i % pas === 0 || i === punts.length - 1).map((p, i) => `${i ? "L" : "M"}${x(p).toFixed(1)} ${y(p).toFixed(1)}`).join("");

  lloc.innerHTML = `<div class="lectura"></div>
    <svg viewBox="0 0 ${W} ${H}" preserveAspectRatio="none" role="img" aria-label="Perfil d'altitud">
      <path d="${d}L${W} ${H}L${x(punts[0]).toFixed(1)} ${H}Z" fill="${color}" fill-opacity=".18"/>
      <path d="${d}" fill="none" stroke="${color}" stroke-width="2" vector-effect="non-scaling-stroke"/>
      <line y1="0" y2="${H}" stroke="#212529" stroke-width="1" vector-effect="non-scaling-stroke" visibility="hidden"/>
    </svg>`;
  const lectura = lloc.querySelector(".lectura"), svg = lloc.querySelector("svg"), ratlla = lloc.querySelector("line");
  const repos = () => { lectura.textContent = `Entre ${num(min)} i ${num(max)} m d'altitud`; };
  repos();

  svg.addEventListener("pointermove", (e) => {
    const r = svg.getBoundingClientRect(), m = Math.min(1, Math.max(0, (e.clientX - r.left) / r.width)) * total;
    let a = 0, b = punts.length - 1;
    while (a < b) { const c = (a + b) >> 1; if (punts[c][2] < m) a = c + 1; else b = c; }
    const p = punts[a];
    ratlla.setAttribute("x1", x(p)); ratlla.setAttribute("x2", x(p)); ratlla.setAttribute("visibility", "visible");
    lectura.textContent = `km ${num(p[2] / 1000, 2)} · ${num(p[3])} m d'altitud`;
    if (!marcador) capaTriada.addLayer(marcador = L.circleMarker([p[0], p[1]], { radius: 7, color: "#212529", weight: 3, fillColor: "#fff", fillOpacity: 1, interactive: false, renderer: damunt }));
    else marcador.setLatLng([p[0], p[1]]);
  });
  svg.addEventListener("pointerleave", () => {
    ratlla.setAttribute("visibility", "hidden");
    if (marcador) { capaTriada.removeLayer(marcador); marcador = null; }
    repos();
  });
}
