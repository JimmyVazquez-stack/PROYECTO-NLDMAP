export function loadResource(element, url, integrity) {
    return new Promise((resolve, reject) => {
        element.integrity = integrity;
        element.crossOrigin = "anonymous";
        if (element instanceof HTMLLinkElement) {
            element.rel = "stylesheet";
            element.href = url;
        } else {
            element.src = url;
        }

        element.onload = resolve;
        element.onerror = () => {
            element.remove();
            reject(new Error("No se pudo cargar el recurso cartográfico."));
        };
        document.head.append(element);
    });
}

// All styles use the same report overlays; only the background receives map tile requests.
const glBase = "https://cdn.jsdelivr.net/npm/maplibre-gl@5.24.1/dist/";
const bridgeUrl = "https://cdn.jsdelivr.net/npm/@maplibre/maplibre-gl-leaflet@0.1.4/leaflet-maplibre-gl.js";
export const libertyStyle = "https://tiles.openfreemap.org/styles/liberty";
const styles = {
    nldmap: { name: "NLDMAP", url: new URL("../maps/nldmap.json", import.meta.url).href },
    positron: { name: "Claro", url: "https://tiles.openfreemap.org/styles/positron" },
    liberty: { name: "Calles", url: libertyStyle },
    raster: { name: "Clásico" }
};
const osmCredit = '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>';
const vectorCredit = '<a href="https://openfreemap.org/">OpenFreeMap</a> · <a href="https://openmaptiles.org/">OpenMapTiles</a> · ' + osmCredit;
let vectorLibrary;
let mapLibreLibrary;

export function loadMapLibre() {
    mapLibreLibrary ??= Promise.all([
        loadResource(document.createElement("link"), glBase + "maplibre-gl.css",
            "sha256-qx5w1Z7EBGW65+cDDaLzzPKBM/1QLmK9WY7vut/XpzI="),
        loadResource(document.createElement("script"), glBase + "maplibre-gl.js",
            "sha256-qcniqjbU1bY7Ex8nwScvGiiIPu7MDt3R4Nv65AM7x8k=")
    ]).then(() => window.maplibregl)
        .catch(error => { mapLibreLibrary = undefined; throw error; });
    return mapLibreLibrary;
}

function loadVectorLibrary() {
    vectorLibrary ??= loadMapLibre().then(() => loadResource(document.createElement("script"), bridgeUrl,
        "sha256-Hmz4yz61/ZCYeaob82o4P7UGyaWy27+rq85lopTdH8s="))
        .catch(error => { vectorLibrary = undefined; throw error; });
    return vectorLibrary;
}

export function addBasemap(L, map, position, fixedStyle = false) {
    const panel = document.createElement("details");
    panel.className = "basemap-control";
    const summary = document.createElement("summary");
    summary.textContent = "Estilo del mapa";
    const select = document.createElement("select");
    select.setAttribute("aria-label", "Mapa base");
    for (const [id, { name }] of Object.entries(styles)) select.add(new Option(name, id));
    const label = document.createElement("label");
    const labels = document.createElement("input");
    labels.type = "checkbox";
    labels.checked = true;
    label.append(labels, "Mostrar nombres");
    const notice = document.createElement("span");
    notice.className = "basemap-status";
    notice.setAttribute("role", "status");
    panel.append(summary, select, label, notice);
    L.DomEvent.disableClickPropagation(panel);
    L.DomEvent.disableScrollPropagation(panel);
    L.DomEvent.on(panel, "keydown", L.DomEvent.stopPropagation);
    const control = L.control({ position });
    control.onAdd = () => panel;
    if (!fixedStyle) control.addTo(map);

    let layer;
    let revision = 0;
    let namedLayers = [];
    let disposed = false;
    try {
        const saved = localStorage.getItem("nldmap-map-style");
        if (!fixedStyle && Object.hasOwn(styles, saved)) select.value = saved;
        labels.checked = fixedStyle || localStorage.getItem("nldmap-map-labels") !== "off";
    } catch { /* Storage can be unavailable in private browsing. */ }

    function savePreference(key, value) {
        try { localStorage.setItem(key, value); } catch { /* Optional preference. */ }
    }

    function applyLabels() {
        const gl = layer?.getMaplibreMap?.();
        if (!gl) return;
        for (const id of namedLayers) {
            gl.setLayoutProperty(id, "visibility", labels.checked ? "visible" : "none");
        }
    }

    function showRaster(message = "") {
        layer?.remove();
        layer = L.tileLayer("https://tile.openstreetmap.org/{z}/{x}/{y}.png", {
            maxZoom: 19, attribution: osmCredit
        }).addTo(map);
        select.value = "raster";
        labels.disabled = true;
        notice.textContent = message;
    }

    async function changeStyle() {
        const current = ++revision;
        const style = select.value;
        namedLayers = [];
        labels.disabled = true;
        notice.textContent = "";
        if (style === "raster") {
            showRaster();
            return;
        }

        function fallback() {
            if (disposed || current !== revision) return;
            ++revision;
            showRaster("Vista clásica activa. No se pudo cargar el estilo vectorial.");
            panel.open = true;
        }

        try {
            await loadVectorLibrary();
            if (disposed || current !== revision) return;
            layer?.remove();
            // The bridge may fail before it creates a WebGL context on older devices.
            // Leaflet still registers that layer and must be able to remove its container.
            const VectorLayer = L.MaplibreGL.extend({
                onRemove(host) {
                    if (this.getMaplibreMap()) L.MaplibreGL.prototype.onRemove.call(this, host);
                    else this.getContainer()?.remove();
                }
            });
            layer = new VectorLayer({
                style: styles[style].url,
                attributionControl: { customAttribution: vectorCredit }
            });
            layer.addTo(map);
            const gl = layer.getMaplibreMap();
            let ready = false;
            gl.once("load", () => {
                if (disposed || current !== revision) return;
                ready = true;
                namedLayers = gl.getStyle().layers.filter(item => item.type === "symbol"
                    && item.layout?.["text-field"] && item.layout.visibility !== "none").map(item => item.id);
                labels.disabled = false;
                if (!labels.checked) applyLabels();
            });
            gl.on("error", event => {
                if (!ready && !event.tile) queueMicrotask(fallback);
            });
        } catch {
            fallback();
        }
    }

    select.addEventListener("change", () => {
        savePreference("nldmap-map-style", select.value);
        void changeStyle();
    });
    labels.addEventListener("change", () => {
        savePreference("nldmap-map-labels", labels.checked ? "on" : "off");
        applyLabels();
    });
    void changeStyle();
    return () => {
        disposed = true;
        control.remove();
        layer?.remove();
    };
}
