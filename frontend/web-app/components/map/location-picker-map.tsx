'use client';

/**
 * LocationPickerMap — Real Leaflet/OSM interactive Sri Lanka map.
 *
 * Uses:
 *  - Leaflet.js + OpenStreetMap tile layer (no API key)
 *  - GeoJSON district boundaries fetched at runtime from geoBoundaries CDN
 *  - Province colour coding (9 provinces)
 *  - Click anywhere → reverse-geocode to nearest district via Haversine
 *  - Radius circle overlay (operational coverage)
 *  - Searchable sidebar showing all 25 districts
 *
 * Props are kept identical to the previous SVG component so CrisisDialog
 * needs zero changes.
 */

import * as React from 'react';
import { Search, X, MapPin, Layers, LocateFixed } from 'lucide-react';
import { cn } from '@/lib/utils';
import { findClosestDistrict, SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';

// ─── Types ───────────────────────────────────────────────────────────────────

export interface LocationPickerMapProps {
  lat: number | null;
  lng: number | null;
  radiusKm?: number;
  onSelect: (data: { lat: number; lng: number; district: string; province: string }) => void;
  className?: string;
}

// ─── Province colours ────────────────────────────────────────────────────────

const PROVINCE_COLORS: Record<string, string> = {
  'Western':       '#3b82f6',
  'Central':       '#10b981',
  'Southern':      '#f59e0b',
  'Northern':      '#8b5cf6',
  'Eastern':       '#06b6d4',
  'North Western': '#f97316',
  'North Central': '#ec4899',
  'Uva':           '#84cc16',
  'Sabaragamuwa':  '#6366f1',
};

function provinceColor(province: string, alpha = 0.35): string {
  const hex = PROVINCE_COLORS[province] ?? '#64748b';
  // Convert hex to rgba
  const r = parseInt(hex.slice(1, 3), 16);
  const g = parseInt(hex.slice(3, 5), 16);
  const b = parseInt(hex.slice(5, 7), 16);
  return `rgba(${r},${g},${b},${alpha})`;
}

function provinceStroke(province: string): string {
  const hex = PROVINCE_COLORS[province] ?? '#64748b';
  const r = parseInt(hex.slice(1, 3), 16);
  const g = parseInt(hex.slice(3, 5), 16);
  const b = parseInt(hex.slice(5, 7), 16);
  return `rgba(${r},${g},${b},0.8)`;
}

// ─── Helpers ─────────────────────────────────────────────────────────────────

/** District name from GeoJSON feature (geoBoundaries uses shapeName) */
function featureDistrict(props: Record<string, unknown>): string {
  return (
    (props.shapeName as string) ||
    (props.NAME_2 as string) ||
    (props.admin2Name as string) ||
    ''
  );
}

/** Province from GeoJSON feature if available, else derive from our list */
function featureProvince(props: Record<string, unknown>, districtName: string): string {
  if (props.province) return props.province as string;
  if (props.NAME_1) return props.NAME_1 as string;
  const d = SRI_LANKA_DISTRICTS.find(
    (x) => x.name.toLowerCase() === districtName.toLowerCase()
  );
  return d?.province ?? '';
}

// ─── Component ───────────────────────────────────────────────────────────────

export function LocationPickerMap({
  lat,
  lng,
  radiusKm = 25,
  onSelect,
  className,
}: LocationPickerMapProps) {
  const mapRef = React.useRef<HTMLDivElement>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const leafletRef = React.useRef<any>(null);          // L (Leaflet instance)
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const mapInstanceRef = React.useRef<any>(null);      // L.Map
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const markerRef = React.useRef<any>(null);           // L.Marker
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const circleRef = React.useRef<any>(null);           // L.Circle
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const geoLayerRef = React.useRef<any>(null);         // L.GeoJSON layer
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const highlightedRef = React.useRef<any>(null);      // highlighted layer

  const [loading, setLoading] = React.useState(true);
  const [error, setError] = React.useState<string | null>(null);
  const [search, setSearch] = React.useState('');
  const [provinceFilter, setProvinceFilter] = React.useState('');
  const [pinDistrict, setPinDistrict] = React.useState<string | null>(null);

  const provinces = React.useMemo(
    () => Array.from(new Set(SRI_LANKA_DISTRICTS.map((d) => d.province))).sort(),
    []
  );

  const filteredDistricts = React.useMemo(
    () =>
      SRI_LANKA_DISTRICTS.filter((d) => {
        const matchSearch = d.name.toLowerCase().includes(search.toLowerCase());
        const matchProv = !provinceFilter || d.province === provinceFilter;
        return matchSearch && matchProv;
      }),
    [search, provinceFilter]
  );

  // ── Initialise map (once, client-side) ────────────────────────────────────

  React.useEffect(() => {
    if (!mapRef.current || mapInstanceRef.current) return;

    let cancelled = false;

    async function init() {
      try {
        // Dynamic import of Leaflet (no SSR)
        const L = (await import('leaflet')).default;
        // CSS is imported globally via globals.css — no dynamic import needed here

        if (cancelled || !mapRef.current) return;
        leafletRef.current = L;

        // Fix Leaflet default marker icons broken by Webpack/Next.js
        // eslint-disable-next-line @typescript-eslint/no-explicit-any
        delete (L.Icon.Default.prototype as any)._getIconUrl;
        L.Icon.Default.mergeOptions({
          iconRetinaUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon-2x.png',
          iconUrl:       'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
          shadowUrl:     'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
        });

        // Create map centred on Sri Lanka
        const map = L.map(mapRef.current!, {
          center:    [7.8731, 80.7718],
          zoom:      7,
          zoomControl: true,
          attributionControl: true,
        });
        mapInstanceRef.current = map;

        // OSM tile layer
        L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
          attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors',
          maxZoom: 18,
        }).addTo(map);

        // ── Fetch district GeoJSON ─────────────────────────────────────────
        const GEO_URL =
          'https://raw.githubusercontent.com/wmgeolab/geoBoundaries/main/releaseData/gbOpen/LKA/ADM2/geoBoundaries-LKA-ADM2.geojson';

        let geojson: GeoJSON.FeatureCollection | null = null;
        try {
          const res = await fetch(GEO_URL);
          if (res.ok) geojson = await res.json();
        } catch {
          // Network unavailable – fall back to district point markers below
        }

        if (cancelled) return;

        if (geojson) {
          const geoLayer = L.geoJSON(geojson, {
            style: (feature) => {
              if (!feature) return {};
              const dName = featureDistrict(feature.properties ?? {});
              const pName = featureProvince(feature.properties ?? {}, dName);
              return {
                fillColor:   provinceColor(pName, 0.30),
                color:       provinceStroke(pName),
                weight:      1.5,
                opacity:     0.9,
                fillOpacity: 0.30,
              };
            },
            onEachFeature: (feature, layer) => {
              const props = feature.properties ?? {};
              const dName = featureDistrict(props);
              const pName = featureProvince(props, dName);

              // Tooltip (hover)
              layer.bindTooltip(`<strong>${dName}</strong><br/>${pName} Province`, {
                sticky: true,
                className: 'leaflet-tooltip-district',
              });

              // Click on district polygon
              layer.on('click', (e: { latlng: { lat: number; lng: number } }) => {
                const { lat: cLat, lng: cLng } = e.latlng;
                placePin(L, map, cLat, cLng, dName, pName);
                onSelect({ lat: cLat, lng: cLng, district: dName, province: pName });
                setPinDistrict(dName);

                // Highlight selected polygon
                if (highlightedRef.current) {
                  geoLayer.resetStyle(highlightedRef.current);
                }
                // eslint-disable-next-line @typescript-eslint/no-explicit-any
                (layer as any).setStyle({
                  weight: 3,
                  color: '#ef4444',
                  fillOpacity: 0.5,
                });
                highlightedRef.current = layer;
              });

              // Hover highlight
              layer.on('mouseover', () => {
                if (layer !== highlightedRef.current) {
                  // eslint-disable-next-line @typescript-eslint/no-explicit-any
                  (layer as any).setStyle({ weight: 2.5, fillOpacity: 0.5 });
                }
              });
              layer.on('mouseout', () => {
                if (layer !== highlightedRef.current) {
                  geoLayer.resetStyle(layer);
                }
              });
            },
          }).addTo(map);

          geoLayerRef.current = geoLayer;
        } else {
          // Fallback: draw circles at district centroids
          SRI_LANKA_DISTRICTS.forEach((d) => {
            L.circleMarker([d.lat, d.lng], {
              radius: 6,
              color: provinceStroke(d.province),
              fillColor: provinceColor(d.province, 0.7),
              fillOpacity: 0.7,
              weight: 1.5,
            })
              .addTo(map)
              .bindTooltip(`<strong>${d.name}</strong><br/>${d.province} Province`)
              .on('click', () => {
                placePin(L, map, d.lat, d.lng, d.name, d.province);
                onSelect({ lat: d.lat, lng: d.lng, district: d.name, province: d.province });
                setPinDistrict(d.name);
              });
          });
        }

        // ── Map click handler (anywhere) ───────────────────────────────────
        map.on('click', (e: { latlng: { lat: number; lng: number } }) => {
          const { lat: cLat, lng: cLng } = e.latlng;
          const closest = findClosestDistrict(cLat, cLng);
          if (closest) {
            placePin(L, map, cLat, cLng, closest.name, closest.province);
            onSelect({ lat: cLat, lng: cLng, district: closest.name, province: closest.province });
            setPinDistrict(closest.name);

            // Highlight the matching polygon if GeoJSON loaded
            if (geoLayerRef.current) {
              geoLayerRef.current.eachLayer((layer: any) => {
                const dName = featureDistrict(layer.feature?.properties ?? {});
                if (dName.toLowerCase() === closest.name.toLowerCase()) {
                  if (highlightedRef.current) {
                    geoLayerRef.current.resetStyle(highlightedRef.current);
                  }
                  layer.setStyle({ weight: 3, color: '#ef4444', fillOpacity: 0.5 });
                  highlightedRef.current = layer;
                }
              });
            }
          } else {
            // No district match – still place pin with raw coords
            placePin(L, map, cLat, cLng, '', '');
            onSelect({ lat: cLat, lng: cLng, district: '', province: '' });
            setPinDistrict(null);
          }
        });

        setLoading(false);

        // If parent already has a pin position, place it
        if (lat != null && lng != null) {
          const d = findClosestDistrict(lat, lng);
          placePin(L, map, lat, lng, d?.name ?? '', d?.province ?? '');
          setPinDistrict(d?.name ?? null);
        }
      } catch (err) {
        if (!cancelled) {
          setError(String(err));
          setLoading(false);
        }
      }
    }

    init();
    return () => {
      cancelled = true;
    };
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // ── Sync external lat/lng changes ─────────────────────────────────────────
  React.useEffect(() => {
    const L = leafletRef.current;
    const map = mapInstanceRef.current;
    if (!L || !map) return;

    if (lat != null && lng != null) {
      const d = findClosestDistrict(lat, lng);
      placePin(L, map, lat, lng, d?.name ?? '', d?.province ?? '');
      setPinDistrict(d?.name ?? null);
    } else {
      // Clear pin
      if (markerRef.current) { markerRef.current.remove(); markerRef.current = null; }
      if (circleRef.current) { circleRef.current.remove(); circleRef.current = null; }
      setPinDistrict(null);
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [lat, lng]);

  // ── Sync radius circle ─────────────────────────────────────────────────────
  React.useEffect(() => {
    const L = leafletRef.current;
    const map = mapInstanceRef.current;
    if (!L || !map || !markerRef.current) return;
    const pos = markerRef.current.getLatLng();
    if (circleRef.current) circleRef.current.remove();
    circleRef.current = L.circle([pos.lat, pos.lng], {
      radius:      (radiusKm ?? 25) * 1000,
      color:       '#ef4444',
      fillColor:   '#fca5a5',
      fillOpacity: 0.15,
      weight:      1.5,
      dashArray:   '6 4',
    }).addTo(map);
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [radiusKm]);

  // ── Helper: place / move pin + circle ─────────────────────────────────────
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  function placePin(L: any, map: any, pLat: number, pLng: number, district: string, province: string) {
    // Marker
    if (markerRef.current) {
      markerRef.current.setLatLng([pLat, pLng]);
    } else {
      markerRef.current = L.marker([pLat, pLng], { draggable: true }).addTo(map);
      markerRef.current.on('dragend', () => {
        const pos = markerRef.current.getLatLng();
        const d = findClosestDistrict(pos.lat, pos.lng);
        if (d) {
          onSelect({ lat: pos.lat, lng: pos.lng, district: d.name, province: d.province });
          setPinDistrict(d.name);
        }
        // Update circle
        if (circleRef.current) circleRef.current.setLatLng([pos.lat, pos.lng]);
      });
    }

    // Popup on marker
    markerRef.current
      .bindPopup(
        `<div style="line-height:1.5">
          <strong>${district || 'Selected location'}</strong>
          ${province ? `<br/><span style="color:#6b7280">${province} Province</span>` : ''}
          <br/><span style="font-size:11px;color:#9ca3af">${pLat.toFixed(5)}, ${pLng.toFixed(5)}</span>
         </div>`
      )
      .openPopup();

    // Circle
    if (circleRef.current) {
      circleRef.current.setLatLng([pLat, pLng]);
    } else {
      circleRef.current = L.circle([pLat, pLng], {
        radius:      (radiusKm ?? 25) * 1000,
        color:       '#ef4444',
        fillColor:   '#fca5a5',
        fillOpacity: 0.15,
        weight:      1.5,
        dashArray:   '6 4',
      }).addTo(map);
    }
  }

  // ── Sidebar district click ─────────────────────────────────────────────────
  function flyToDistrict(d: (typeof SRI_LANKA_DISTRICTS)[0]) {
    const L = leafletRef.current;
    const map = mapInstanceRef.current;
    if (!L || !map) return;
    map.setView([d.lat, d.lng], 10, { animate: true });
    placePin(L, map, d.lat, d.lng, d.name, d.province);
    onSelect({ lat: d.lat, lng: d.lng, district: d.name, province: d.province });
    setPinDistrict(d.name);

    // Highlight polygon
    if (geoLayerRef.current) {
      geoLayerRef.current.eachLayer((layer: any) => {
        const dName = featureDistrict(layer.feature?.properties ?? {});
        if (dName.toLowerCase() === d.name.toLowerCase()) {
          if (highlightedRef.current) geoLayerRef.current.resetStyle(highlightedRef.current);
          layer.setStyle({ weight: 3, color: '#ef4444', fillOpacity: 0.5 });
          highlightedRef.current = layer;
        }
      });
    }
  }

  // ── My location ───────────────────────────────────────────────────────────
  function useMyLocation() {
    if (!navigator.geolocation) return;
    navigator.geolocation.getCurrentPosition((pos) => {
      const { latitude: pLat, longitude: pLng } = pos.coords;
      const L = leafletRef.current;
      const map = mapInstanceRef.current;
      if (!L || !map) return;
      const d = findClosestDistrict(pLat, pLng);
      map.setView([pLat, pLng], 11, { animate: true });
      placePin(L, map, pLat, pLng, d?.name ?? '', d?.province ?? '');
      onSelect({ lat: pLat, lng: pLng, district: d?.name ?? '', province: d?.province ?? '' });
      setPinDistrict(d?.name ?? null);
    });
  }

  // ── Render ────────────────────────────────────────────────────────────────

  return (
    <div className={cn('flex h-[420px] rounded-xl border border-border overflow-hidden shadow-sm', className)}>
      {/* Sidebar */}
      <div className="flex flex-col w-52 shrink-0 border-r border-border bg-background overflow-hidden">
        {/* Search */}
        <div className="p-2 border-b border-border space-y-1.5">
          <div className="relative">
            <Search className="absolute left-2 top-1/2 -translate-y-1/2 size-3.5 text-muted-foreground" />
            <input
              type="text"
              placeholder="Search district…"
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="w-full rounded-md border border-input bg-background pl-7 pr-7 py-1.5 text-xs focus:outline-none focus:ring-1 focus:ring-ring"
            />
            {search && (
              <button
                type="button"
                onClick={() => setSearch('')}
                className="absolute right-1.5 top-1/2 -translate-y-1/2 text-muted-foreground hover:text-foreground"
              >
                <X className="size-3.5" />
              </button>
            )}
          </div>
          <select
            value={provinceFilter}
            onChange={(e) => setProvinceFilter(e.target.value)}
            className="w-full rounded-md border border-input bg-background px-2 py-1.5 text-xs focus:outline-none focus:ring-1 focus:ring-ring"
          >
            <option value="">All provinces</option>
            {provinces.map((p) => (
              <option key={p} value={p}>{p}</option>
            ))}
          </select>
        </div>

        {/* Province legend */}
        <div className="px-2 pt-1.5 pb-1 border-b border-border">
          <div className="flex items-center gap-1 mb-1">
            <Layers className="size-3 text-muted-foreground" />
            <span className="text-[10px] font-semibold uppercase tracking-wide text-muted-foreground">Provinces</span>
          </div>
          <div className="flex flex-wrap gap-1">
            {Object.entries(PROVINCE_COLORS).map(([prov, hex]) => (
              <button
                key={prov}
                type="button"
                title={prov}
                onClick={() => setProvinceFilter(provinceFilter === prov ? '' : prov)}
                className={cn(
                  'rounded px-1.5 py-0.5 text-[9px] font-semibold leading-none transition-opacity',
                  provinceFilter && provinceFilter !== prov ? 'opacity-30' : 'opacity-100'
                )}
                style={{ background: hex, color: '#fff' }}
              >
                {prov.split(' ')[0]}
              </button>
            ))}
          </div>
        </div>

        {/* District list */}
        <div className="flex-1 overflow-y-auto">
          {filteredDistricts.length === 0 ? (
            <p className="p-3 text-xs text-muted-foreground text-center">No districts found</p>
          ) : (
            filteredDistricts.map((d) => (
              <button
                key={d.name}
                type="button"
                onClick={() => flyToDistrict(d)}
                className={cn(
                  'w-full text-left px-3 py-2 text-xs border-b border-border/50 transition-colors hover:bg-muted/60',
                  pinDistrict === d.name ? 'bg-primary/10 font-semibold text-primary' : 'text-foreground'
                )}
              >
                <div className="flex items-center gap-1.5">
                  <span
                    className="size-2 rounded-full shrink-0"
                    style={{ background: PROVINCE_COLORS[d.province] ?? '#64748b' }}
                  />
                  <span className="truncate">{d.name}</span>
                  {pinDistrict === d.name && <MapPin className="size-3 ml-auto text-primary shrink-0" />}
                </div>
                <div className="mt-0.5 text-[10px] text-muted-foreground pl-3.5 truncate">
                  {d.province}
                </div>
              </button>
            ))
          )}
        </div>

        {/* My location btn */}
        <div className="p-2 border-t border-border">
          <button
            type="button"
            onClick={useMyLocation}
            className="w-full flex items-center justify-center gap-1.5 rounded-md border border-border px-2 py-1.5 text-xs text-foreground hover:bg-muted transition-colors"
          >
            <LocateFixed className="size-3.5 text-blue-500" />
            Use my location
          </button>
        </div>
      </div>

      {/* Map area */}
      <div className="relative flex-1 min-w-0">
        {/* Loading skeleton */}
        {loading && (
          <div className="absolute inset-0 z-10 flex flex-col items-center justify-center bg-muted/80 gap-2">
            <div className="size-8 rounded-full border-4 border-primary border-t-transparent animate-spin" />
            <span className="text-xs text-muted-foreground">Loading Sri Lanka map…</span>
          </div>
        )}

        {/* Error fallback */}
        {error && (
          <div className="absolute inset-0 z-10 flex flex-col items-center justify-center bg-background gap-2 p-4 text-center">
            <MapPin className="size-8 text-destructive" />
            <p className="text-sm font-semibold text-foreground">Map failed to load</p>
            <p className="text-xs text-muted-foreground">{error}</p>
            <p className="text-xs text-muted-foreground">Use the district dropdown below to set location manually.</p>
          </div>
        )}

        {/* Instruction overlay (until pin placed) */}
        {!loading && !error && !pinDistrict && (
          <div className="absolute top-2 left-1/2 -translate-x-1/2 z-[400] pointer-events-none">
            <div className="bg-black/70 text-white text-xs rounded-full px-3 py-1 backdrop-blur-sm whitespace-nowrap">
              Click the map to pin the disaster location
            </div>
          </div>
        )}

        {/* Leaflet container */}
        <div ref={mapRef} className="h-full w-full" style={{ zIndex: 0 }} />
      </div>
    </div>
  );
}
