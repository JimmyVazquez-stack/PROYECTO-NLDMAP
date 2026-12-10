import { addBasemap, libertyStyle, loadMapLibre, loadResource } from "./report-basemap.js";
import { clusterProjectedPins } from "./report-map-clusters.js";

const maps = new WeakMap();
const destroyed = new WeakSet();
const mexicoViewport = { south: 14.4, west: -118.5, north: 32.8, east: -86.5, maxZoom: 14 };
const leafletBase = "https://cdn.jsdelivr.net/npm/leaflet@1.9.4/dist/";
let leafletLoading;

function loadLeaflet() {
    leafletLoading ??= Promise.all([
        loadResource(document.createElement("link"), leafletBase + "leaflet.css",
            "sha256-p4NxAoJBhIIN+hmNHrzRCf9tD/miZyoHS5obTRR9BMY="),
        loadResource(document.createElement("script"), leafletBase + "leaflet.js",
            "sha256-20nQCchB9co0qIjJZRGuk2/Z9VM+kNiyxNV1lvTlZBo=")
    ]).then(() => window.L);
    return leafletLoading;
}

export async function initialize(element, callbacks, cluster, analysisCallbacks, controlsOnLeft = false, scrollWheelZoom = false, nationalView = false, fixedStyle = false) {
    const L = await loadLeaflet();
    if (!element?.isConnected || destroyed.has(element) || maps.has(element)) return;

    const map = L.map(element, { scrollWheelZoom, zoomSnap: nationalView ? .5 : 1, minZoom: 1, maxZoom: 19 }).setView([19.32, -98.24], 10);
    if (controlsOnLeft) map.zoomControl.setPosition("bottomleft");
    const disposeBasemap = addBasemap(L, map, controlsOnLeft ? "bottomleft" : "topright", fixedStyle);
    const points = L.layerGroup().addTo(map);
    const search = L.layerGroup().addTo(map);

    if (callbacks) {
        map.on("click", ({ latlng }) => {
            const { lat, lng } = latlng.wrap();
            callbacks.invokeMethodAsync("SelectPoint", Number(lat.toFixed(6)), Number(lng.toFixed(6)))
                .catch(error => console.warn("No se pudo seleccionar el punto.", error));
        });
    }

    const state = { L, map, points, search, disposeBasemap, editable: Boolean(callbacks),
        cluster, nationalView, scrollWheelZoom, controlsOnLeft, pins: [], hasPoints: false,
        area: null, viewport: null, fittingViewport: false, threeD: null };
    maps.set(element, state);
    state.observer = new ResizeObserver(() => {
        map.invalidateSize({ pan: false });
        if (state.viewport) fitViewport(state, state.viewport);
    });
    state.observer.observe(element);
    if (nationalView) {
        fitViewport(state, mexicoViewport);
        map.on("dragstart zoomstart", () => {
            if (!state.fittingViewport) state.viewport = null;
        });
    }
    if (analysisCallbacks) {
        state.selectReports = group => analysisCallbacks.invokeMethodAsync("SelectReports", group.map(pin => pin.folio))
            .catch(error => console.warn("No se pudieron seleccionar los reportes.", error));
        state.canvas = document.createElement("canvas");
        state.canvas.className = "analysis-heat";
        state.canvas.setAttribute("aria-hidden", "true");
        state.canvas.hidden = true;
        element.append(state.canvas);
        state.density = document.createElement("canvas");
        map.on("moveend resize", () => renderAnalysis(state));
    } else if (cluster) {
        map.on("zoomend", () => renderPoints(state));
    }
}

function fitViewport(state, viewport) {
    const { south, west, north, east, maxZoom } = viewport;
    state.viewport = viewport;
    state.fittingViewport = true;
    try {
        state.map.fitBounds([[south, west], [north, east]], {
            paddingTopLeft: [22, 112], paddingBottomRight: [22, 42], maxZoom, animate: false
        });
    } finally {
        state.fittingViewport = false;
    }
}

export function setViewport(element, viewport) {
    const state = maps.get(element);
    if (!state) return;

    state.map.closePopup();
    fitViewport(state, viewport);
    if (state.threeD) {
        const { map, popup } = state.threeD;
        popup?.remove();
        map.fitBounds([[viewport.west, viewport.south], [viewport.east, viewport.north]], {
            padding: { top: 112, bottom: 42, left: 22, right: 22 },
            maxZoom: viewport.maxZoom, bearing: map.getBearing(), pitch: map.getPitch(), duration: 0
        });
    }
}

export function setPoints(element, pins, area) {
    const state = maps.get(element);
    if (!state) return;

    const { L, map, search } = state;
    const sameArea = state.area?.latitude === area?.latitude &&
        state.area?.longitude === area?.longitude && state.area?.kilometers === area?.kilometers;
    state.area = area;
    state.pins = pins;
    if (!sameArea) {
        search.clearLayers();
        if (area) {
            const center = [area.latitude, area.longitude];
            const circle = L.circle(center, {
                radius: area.kilometers * 1000, color: "#146daf", weight: 2,
                fillOpacity: 0.1, interactive: false
            }).addTo(search);
            L.circleMarker(center, { radius: 4, color: "#146daf", interactive: false }).addTo(search);
            map.fitBounds(circle.getBounds(), { padding: [18, 18], maxZoom: 15 });
        }
    }

    if (!area && !state.nationalView) {
        const positions = pins.map(pin => [pin.latitude, pin.longitude]);
        if (positions.length === 1 && (!state.editable || !state.hasPoints || state.cluster)) {
            if (state.cluster || !state.editable || !map.getBounds().contains(positions[0]))
                map.setView(positions[0], 14);
        } else if (positions.length > 1) {
            map.fitBounds(positions, { padding: [24, 24], maxZoom: 14 });
        }
    }

    state.hasPoints = pins.length > 0;
    renderPoints(state);
    if (state.threeD) {
        state.threeD.popup?.remove();
        renderThreeDPoints(state);
    }
}

const defaultReportPhoto = new URL("../images/report-photo-placeholder.svg", import.meta.url).href;

const reportPinIcon = `<svg viewBox="0 0 36 44" width="36" height="44" aria-hidden="true" focusable="false">
    <path d="M18 42C14 37 2 26 2 18a16 16 0 1 1 32 0c0 8-12 19-16 24Z"
        fill="var(--report-state-color, #126c61)" stroke="#fff" stroke-width="2" />
    <rect x="9" y="11" width="18" height="14" rx="2.5" fill="none" stroke="#fff" stroke-width="1.5" />
    <circle cx="14.5" cy="16" r="1.8" fill="#fff" />
    <path d="M11.5 21.5a3 3 0 0 1 6 0M20 16h4M20 20h4" fill="none" stroke="#fff"
        stroke-width="1.4" stroke-linecap="round" />
</svg>`;

function showFullDescription(map, title, text) {
    const dialog = document.createElement("dialog");
    dialog.className = "report-pin-dialog";
    dialog.setAttribute("aria-label", `Señas y rasgos identificativos de ${title}`);
    const header = document.createElement("header");
    const heading = document.createElement("h3");
    heading.textContent = title;
    const close = document.createElement("button");
    close.type = "button";
    close.textContent = "Cerrar";
    close.addEventListener("click", () => dialog.close());
    header.append(heading, close);
    const description = document.createElement("p");
    description.textContent = text;
    dialog.append(header, description);
    for (const event of ["pointerdown", "click", "wheel", "keydown"]) {
        dialog.addEventListener(event, interaction => interaction.stopPropagation());
    }
    dialog.addEventListener("close", () => dialog.remove(), { once: true });
    map.getContainer().append(dialog);
    dialog.showModal();
}

function popupContent(map, pin) {
    const content = document.createElement("article");
    content.className = "report-pin-popup";
    const heading = document.createElement("h3");
    heading.textContent = pin.name?.trim() || "Reporte de búsqueda";
    if (pin.isDemo) {
        const badge = document.createElement("p");
        badge.className = "report-pin-demo";
        badge.textContent = "Caso ficticio de demostración";
        content.append(badge);
    }
    if (pin.status) {
        const status = document.createElement("p");
        status.className = `report-pin-state ${pin.statusStyle || ""}`;
        status.textContent = pin.status;
        content.append(status);
    }
    content.append(heading);
    if (pin.details || pin.photoUrl || pin.isDemo) {
        const portrait = document.createElement("figure");
        portrait.className = "report-pin-portrait";
        const photo = document.createElement("img");
        photo.className = "report-pin-photo";
        const caption = document.createElement("figcaption");

        function showDefaultPhoto() {
            photo.alt = pin.isDemo ? "Silueta de demostración" : "Sin fotografía disponible";
            caption.textContent = pin.isDemo ? "Imagen de ejemplo" : "Sin fotografía disponible";
            caption.hidden = false;
            photo.src = defaultReportPhoto;
        }

        portrait.append(photo, caption);
        if (pin.photoUrl) {
            photo.alt = `Foto de ${heading.textContent}`;
            caption.hidden = true;
            photo.addEventListener("error", showDefaultPhoto, { once: true });
            photo.src = pin.photoUrl;
        } else {
            showDefaultPhoto();
        }
        content.append(portrait);
    }

    const facts = document.createElement("dl");
    const details = pin.details;
    const fields = [
        ["Lugar reportado", pin.place],
        ["Fecha de los hechos", details?.eventDate],
        ["Edad al momento de los hechos", details?.ageAtEvent != null ? `${details.ageAtEvent} años` : null],
        ["Estatura", details?.heightCm != null ? `${details.heightCm} cm` : null],
        ["Señas y rasgos identificativos", details?.description]
    ];
    for (const [index, [label, value]] of fields.entries()) {
        if (!value?.trim()) continue;
        const term = document.createElement("dt");
        const description = document.createElement("dd");
        term.textContent = label;
        if (index === fields.length - 1 && Array.from(value).length > 220) {
            description.textContent = `${Array.from(value).slice(0, 220).join("").trimEnd()}…`;
            const expand = document.createElement("button");
            expand.type = "button";
            expand.className = "report-popup-link";
            expand.textContent = "Leer descripción completa";
            expand.addEventListener("click", () => showFullDescription(map, heading.textContent, value));
            description.append(expand);
        } else {
            description.textContent = value;
        }
        const field = document.createElement("div");
        field.className = "report-pin-field";
        field.append(term, description);
        facts.append(field);
    }
    if (facts.childElementCount) content.append(facts);
    if (pin.detailsUrl || pin.contributionUrl || pin.isDemo) {
        const actions = document.createElement("nav");
        actions.className = "report-popup-actions";
        actions.setAttribute("aria-label", "Acciones del reporte");
        if (pin.detailsUrl) {
            const details = document.createElement("a");
            details.href = pin.detailsUrl;
            details.textContent = "Ver detalles";
            actions.append(details);
        }
        if (pin.contributionUrl) {
            const contribution = document.createElement("a");
            contribution.className = "report-contribution-action";
            contribution.href = pin.contributionUrl;
            contribution.textContent = "Agregar avistamiento";
            actions.append(contribution);
        } else if (pin.isDemo) {
            const unavailable = document.createElement("button");
            unavailable.type = "button";
            unavailable.disabled = true;
            unavailable.textContent = "Agregar avistamiento";
            unavailable.title = "Los casos de demostración no reciben avistamientos.";
            actions.append(unavailable);
        }
        content.append(actions);
    }
    return content;
}

function popupOptions(map) {
    return {
        className: "report-map-popup",
        maxWidth: Math.max(0, Math.min(360, map.getSize().x - 62)),
        minWidth: 0,
        autoPanPadding: [12, 12]
    };
}

function reportGroupPage(map, group, updateContent) {
    let index = 0;
    return function page() {
        const content = document.createElement("div");
        const controls = document.createElement("nav");
        controls.className = "report-popup-pages";
        controls.setAttribute("aria-label", "Reportes en este punto");

        const status = document.createElement("span");
        status.textContent = `${index + 1} de ${group.length}`;
        for (const [step, label] of [[-1, "Anterior"], [1, "Siguiente"]]) {
            if (step > 0) controls.append(status);
            const button = document.createElement("button");
            button.type = "button";
            button.textContent = label;
            button.disabled = !group[index + step];
            button.addEventListener("click", () => {
                index += step;
                const nextPage = page();
                updateContent(nextPage);
                const buttons = nextPage.querySelectorAll(".report-popup-pages button:not(:disabled)");
                buttons[step > 0 ? buttons.length - 1 : 0]?.focus();
            });
            controls.append(button);
        }
        content.append(controls, popupContent(map, group[index]));
        return content;
    };
}

function bindReportGroup(map, marker, group) {
    marker.bindPopup(reportGroupPage(map, group, content => marker.setPopupContent(content)), popupOptions(map));
}

function clusterAppearance(group) {
    const first = group[0];
    const sharedStatus = first.statusStyle && group.every(pin => pin.statusStyle === first.statusStyle);
    const statusClass = sharedStatus ? first.statusStyle : first.statusStyle ? "report-state-mixed" : "";
    const status = sharedStatus ? first.status : first.statusStyle ? "estados mixtos" : "";
    return { statusClass, title: `${group.length} reportes${status ? ` · ${status}` : ""}` };
}

function renderPoints({ L, map, points, pins, cluster }) {
    points.clearLayers();
    const zoom = map.getZoom();
    const groups = cluster
        ? clusterProjectedPins(pins, pin => map.project([pin.latitude, pin.longitude], zoom))
        : pins.map(pin => ({ pins: [pin] }));
    for (const { pins: group, pixel } of groups) {
        if (group.length === 1) {
            const pin = group[0];
            const position = [pin.latitude, pin.longitude];
            if (pin.label || pin.detailsUrl || pin.contributionUrl) {
                const title = pin.name?.trim() || pin.label || "Reporte de búsqueda";
                L.marker(position, {
                    icon: L.divIcon({ className: `report-map-pin ${pin.statusStyle || ""}`, html: reportPinIcon,
                        iconSize: [36, 44], iconAnchor: [18, 42], popupAnchor: [0, -37] }),
                    title, alt: title, bubblingMouseEvents: false
                }).addTo(points).bindPopup(() => popupContent(map, pin), popupOptions(map));
            } else {
                L.circleMarker(position, {
                    radius: 8, color: "#fff", weight: 2, fillColor: "#126c61", fillOpacity: 1,
                    bubblingMouseEvents: false
                }).addTo(points);
            }
            continue;
        }

        const positions = group.map(pin => [pin.latitude, pin.longitude]);
        const bounds = L.latLngBounds(positions);
        const count = document.createElement("span");
        count.textContent = String(group.length);
        const { statusClass, title } = clusterAppearance(group);
        const marker = L.marker(map.unproject([pixel.x, pixel.y], zoom), {
            icon: L.divIcon({ className: `report-map-cluster ${statusClass}`, html: count, iconSize: [38, 38] }),
            title,
            bubblingMouseEvents: false
        }).addTo(points);

        if (map.getZoom() < 19 && !bounds.getSouthWest().equals(bounds.getNorthEast())) {
            marker.on("click", () => {
                const zoom = map.getBoundsZoom(bounds, false, [76, 76]);
                if (zoom > map.getZoom()) {
                    map.fitBounds(bounds, { padding: [38, 38], maxZoom: 19 });
                } else {
                    map.setView(bounds.getCenter(), Math.min(19, map.getZoom() + 2));
                }
            });
        } else {
            bindReportGroup(map, marker, group);
        }
    }
}

export async function setThreeD(element, host, enabled) {
    const state = maps.get(element);
    if (!state || !host) return false;

    if (!enabled) {
        const camera = state.threeD?.map;
        if (!camera) return false;
        const { lng, lat } = camera.getCenter();
        const zoom = camera.getZoom() + 1;
        removeThreeD(state);
        state.map.setView([lat, lng], zoom, { animate: false });
        state.viewport = null;
        return false;
    }

    const gl = await loadMapLibre();
    if (maps.get(element) !== state) return false;

    host.hidden = false;
    try {
        const map = new gl.Map({
            container: host, style: libertyStyle, ...leafletCamera(state.map),
            maxZoom: 18, maxPitch: 75, renderWorldCopies: false, scrollZoom: state.scrollWheelZoom
        });
        state.threeD = { gl, map, host, markers: [], popup: null };
        map.addControl(new gl.NavigationControl({ visualizePitch: true }), state.controlsOnLeft ? "bottom-left" : "top-right");
        await waitForThreeD(map);
        // The user may have panned or zoomed Leaflet while Liberty was loading.
        const camera = leafletCamera(state.map);
        map.jumpTo(camera);
        map.on("moveend", () => renderThreeDPoints(state));
        renderThreeDPoints(state);
        state.map.closePopup();
        element.classList.add("report-map-underlay");
        host.classList.add("is-ready");
        const pitch = Math.max(30, Math.min(60, camera.zoom * 5));
        map.easeTo({ pitch, duration: 550 });
        return true;
    } catch (error) {
        removeThreeD(state);
        host.hidden = true;
        throw error;
    }
}

function leafletCamera(map) {
    const { lng, lat } = map.getCenter().wrap();
    return { center: [lng, lat], zoom: map.getZoom() - 1, pitch: 0, bearing: 0 };
}

function waitForThreeD(map) {
    return new Promise((resolve, reject) => {
        function finish(error) {
            clearTimeout(timeout);
            map.off("load", loaded);
            map.off("error", failed);
            map.off("remove", removed);
            if (error) reject(error);
            else resolve();
        }
        const loaded = () => finish();
        const failed = ({ error }) => { if (!map.getLayer("building-3d")) finish(error); };
        const removed = () => finish(new Error("Se cerró el mapa 3D."));
        const timeout = setTimeout(() => finish(new Error("El mapa 3D tardó demasiado en cargar.")), 15000);
        map.on("load", loaded);
        map.on("error", failed);
        map.on("remove", removed);
    });
}

function removeThreeD(state) {
    if (!state.threeD) return;

    const { map, host, markers, popup } = state.threeD;
    state.threeD = null;
    popup?.remove();
    markers.forEach(marker => marker.remove());
    map.remove();
    host.classList.remove("is-ready");
    host.hidden = true;
    state.map.getContainer().classList.remove("report-map-underlay");
}

function renderThreeDPoints(state) {
    if (!state.threeD) return;

    const { gl, map, markers } = state.threeD;
    markers.splice(0).forEach(marker => marker.remove());
    const bounds = map.getBounds();
    const pins = state.pins.filter(pin => bounds.contains([pin.longitude, pin.latitude]));
    const zoom = map.getZoom();
    const groups = state.cluster
        ? clusterProjectedPins(pins, pin => map.project([pin.longitude, pin.latitude]))
        : pins.map(pin => ({ pins: [pin] }));
    for (const { pins: group, pixel } of groups) {
        const first = group[0];
        const grouped = group.length > 1;
        const { statusClass, title } = grouped ? clusterAppearance(group) : {
            statusClass: first.statusStyle || "",
            title: first.name?.trim() || first.label || "Reporte de búsqueda"
        };
        const button = document.createElement("button");
        button.type = "button";
        button.className = `report-map-3d-marker ${grouped ? "report-map-cluster" : "report-map-pin"} ${statusClass}`;
        button.title = title;
        button.setAttribute("aria-label", title);
        if (grouped) button.textContent = String(group.length);
        else button.innerHTML = reportPinIcon;

        const center = grouped ? map.unproject([pixel.x, pixel.y]) : [first.longitude, first.latitude];
        button.addEventListener("click", event => {
            event.stopPropagation();
            state.threeD.popup?.remove();
            if (grouped && zoom < 18 && group.some(pin => pin.longitude !== first.longitude || pin.latitude !== first.latitude)) {
                map.easeTo({ center, zoom: Math.min(18, zoom + 2) });
                return;
            }
            const popup = new gl.Popup({
                className: "report-map-popup", offset: grouped ? 21 : 37,
                maxWidth: `${Math.min(360, map.getContainer().clientWidth - 40)}px`
            }).setLngLat(center);
            const content = grouped
                ? reportGroupPage(map, group, page => popup.setDOMContent(page))()
                : popupContent(map, first);
            state.threeD.popup = popup.setDOMContent(content).addTo(map);
        });
        markers.push(new gl.Marker({
            element: button, anchor: grouped ? "center" : "bottom", offset: grouped ? [0, 0] : [0, 2]
        })
            .setLngLat(center).addTo(map));
    }
}

export function setAnalysisPoints(element, pins, heat, fit) {
    const state = maps.get(element);
    if (!state?.selectReports) return;
    state.pins = pins;
    state.heat = heat;
    if (fit && pins.length) {
        state.map.fitBounds(pins.map(pin => [pin.latitude, pin.longitude]), { padding: [28, 28], maxZoom: 14 });
    }
    renderAnalysis(state);
}

function renderAnalysis(state) {
    const { L, map, points, pins, canvas, selectReports, heat } = state;
    points.clearLayers();
    canvas.hidden = !heat;
    if (heat) {
        renderHeat(state);
        return;
    }
    for (const group of groupByPixel(map, pins)) {
        const position = L.latLngBounds(group.map(pin => [pin.latitude, pin.longitude])).getCenter();
        const single = group.length === 1;
        const count = document.createElement("span");
        count.textContent = String(group.length);
        const icon = single
            ? L.divIcon({ className: "analysis-point", iconSize: [16, 16] })
            : L.divIcon({ className: "report-map-cluster", html: count, iconSize: [38, 38] });
        const title = single ? group[0].folio : `${group.length} reportes`;
        L.marker(position, { icon, title, alt: title }).addTo(points).on("click", () => selectReports(group));
    }
}

const heatColors = [[37, 67, 191], [0, 183, 206], [255, 224, 101], [202, 42, 38]];

function renderHeat({ map, pins, canvas, density }) {
    const size = map.getSize();
    if (!size.x || !size.y) return;

    canvas.width = density.width = size.x;
    canvas.height = density.height = size.y;
    const field = density.getContext("2d", { willReadFrequently: true });
    field.globalCompositeOperation = "lighter";
    const radius = 28;
    for (const pin of pins) {
        const { x, y } = map.latLngToContainerPoint([pin.latitude, pin.longitude]);
        const gradient = field.createRadialGradient(x, y, 0, x, y, radius);
        gradient.addColorStop(0, "rgba(255,255,255,.22)");
        gradient.addColorStop(1, "rgba(255,255,255,0)");
        field.fillStyle = gradient;
        field.fillRect(x - radius, y - radius, radius * 2, radius * 2);
    }

    const pixels = field.getImageData(0, 0, size.x, size.y);
    for (let index = 0; index < pixels.data.length; index += 4) {
        const alpha = pixels.data[index + 3];
        if (!alpha) continue;
        const strength = alpha * 3 / 255;
        const lower = Math.min(2, Math.floor(strength));
        for (let channel = 0; channel < 3; channel++) {
            const start = heatColors[lower][channel];
            pixels.data[index + channel] = start + (heatColors[lower + 1][channel] - start) * (strength - lower);
        }
        pixels.data[index + 3] = Math.min(210, alpha * 3);
    }
    canvas.getContext("2d").putImageData(pixels, 0, 0);
}

function groupByPixel(map, pins) {
    const zoom = map.getZoom();
    return groupByProjection(pins, pin => map.project([pin.latitude, pin.longitude], zoom), zoom >= 19 ? 22 : 56);
}

function groupByProjection(pins, project, cellSize) {
    const groups = new Map();
    for (const pin of pins) {
        const pixel = project(pin);
        const key = `${Math.floor(pixel.x / cellSize)}:${Math.floor(pixel.y / cellSize)}`;
        if (!groups.has(key)) groups.set(key, []);
        groups.get(key).push(pin);
    }
    return [...groups.values()];
}

export function destroy(element) {
    if (!element) return;
    destroyed.add(element);
    const state = maps.get(element);
    if (!state) return;

    state.observer.disconnect();
    removeThreeD(state);
    state.disposeBasemap();
    state.canvas?.remove();
    state.map.remove();
    maps.delete(element);
}

export function getUserLocation() {
    if (!navigator.geolocation) return null;
    return new Promise(resolve => navigator.geolocation.getCurrentPosition(
        ({ coords }) => resolve([coords.latitude, coords.longitude]),
        () => resolve(null),
        { timeout: 10000, maximumAge: 60000 }
    ));
}
