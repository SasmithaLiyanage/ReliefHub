'use client';

/**
 * CitizenMap — Interactive Real-time Safety, Disaster & Shelter Radar for Citizens.
 *
 * Built on Leaflet.js + OpenStreetMap with:
 *  - Live GPS tracking of citizen (pulsing avatar pin + accuracy radius)
 *  - Active Disasters & Crisis Events registered by Admins (hazard zones with operational radius)
 *  - Live distance calculation from user to each disaster and shelter (km)
 *  - Relief Shelters with real-time occupancy status, facilities, and contact details
 *  - "Find Closest Shelter" quick-action that auto-pans and opens directions
 *  - Sri Lanka GeoJSON district boundaries
 *  - Google Maps Directions one-click integration
 *  - Distance & warning alerts (e.g. "Inside disaster operational area" warning)
 */

import * as React from 'react';
import {
  AlertTriangle,
  Compass,
  ExternalLink,
  Flame,
  Home,
  Layers,
  LocateFixed,
  MapPin,
  Navigation,
  Phone,
  Search,
  ShieldAlert,
  Sparkles,
  Users,
  ZoomIn,
  ZoomOut,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { calculateDistanceKm, findClosestDistrict, SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';
import type { ActiveCrisisSummary, Shelter } from '@/lib/api/user-portal';

// ─── Props & Result Types ───────────────────────────────────────────────────

export interface CitizenMapProps {
  shelters?: Shelter[];
  crises?: ActiveCrisisSummary[];
  className?: string;
  initialDistrict?: string;
  onShelterSelect?: (shelter: Shelter) => void;
  height?: string;
}

interface NearestShelterResult {
  shelter: Shelter;
  distanceKm: number;
}

interface NearestCrisisResult {
  crisis: ActiveCrisisSummary;
  distanceKm: number;
  insideZone: boolean;
  radiusKm: number;
}

function getCrisisCoords(c: ActiveCrisisSummary): { lat: number; lng: number } | null {
  const lat = c.location?.lat ?? c.operationalArea?.center?.lat;
  const lng = c.location?.lng ?? c.operationalArea?.center?.lng;
  if (lat != null && lng != null && Number.isFinite(lat) && Number.isFinite(lng)) {
    return { lat, lng };
  }
  return null;
}

function getCrisisRadius(c: ActiveCrisisSummary): number {
  return c.operationalArea?.radiusKm ?? 25;
}

// ─── Province Colours (for district GeoJSON) ──────────────────────────────────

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

function hexToRgba(hex: string, alpha: number): string {
  const r = parseInt(hex.slice(1, 3), 16);
  const g = parseInt(hex.slice(3, 5), 16);
  const b = parseInt(hex.slice(5, 7), 16);
  return `rgba(${r},${g},${b},${alpha})`;
}

function provinceColor(province: string, alpha = 0.18): string {
  return hexToRgba(PROVINCE_COLORS[province] ?? '#64748b', alpha);
}
function provinceStroke(province: string): string {
  return hexToRgba(PROVINCE_COLORS[province] ?? '#64748b', 0.65);
}

function featureDistrict(props: Record<string, unknown>): string {
  return (
    (props.shapeName as string) ||
    (props.NAME_2 as string) ||
    (props.admin2Name as string) ||
    ''
  );
}
function featureProvince(props: Record<string, unknown>, districtName: string): string {
  if (props.province) return props.province as string;
  if (props.NAME_1) return props.NAME_1 as string;
  const d = SRI_LANKA_DISTRICTS.find(
    (x) => x.name.toLowerCase() === districtName.toLowerCase()
  );
  return d?.province ?? '';
}

// ─── Component ───────────────────────────────────────────────────────────────

export function CitizenMap({
  shelters = [],
  crises = [],
  className,
  initialDistrict,
  onShelterSelect,
  height = '520px',
}: CitizenMapProps) {
  const mapRef = React.useRef<HTMLDivElement>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const lRef = React.useRef<any>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const mapInst = React.useRef<any>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const userMarkerRef = React.useRef<any>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const userAccuracyRef = React.useRef<any>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const shelterMarkersRef = React.useRef<Map<string, any>>(new Map());
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const crisisMarkersRef = React.useRef<Map<string, any>>(new Map());
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const crisisCirclesRef = React.useRef<Map<string, any>>(new Map());
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const geoLayerRef = React.useRef<any>(null);

  const [loading, setLoading] = React.useState(true);
  const [mapReady, setMapReady] = React.useState(false);
  const [userCoords, setUserCoords] = React.useState<{ lat: number; lng: number } | null>(null);
  const [gpsLoading, setGpsLoading] = React.useState(false);
  const [gpsError, setGpsError] = React.useState<string | null>(null);
  const [selectedFilter, setSelectedFilter] = React.useState<'all' | 'shelters' | 'crises'>('all');
  const [activeDistrict, setActiveDistrict] = React.useState(initialDistrict ?? '');

  // ── Nearest entities relative to userCoords ────────────────────────────────

  const nearestShelter = React.useMemo<NearestShelterResult | null>(() => {
    if (!userCoords || !shelters.length) return null;
    let closest: NearestShelterResult | null = null;
    shelters.forEach((s) => {
      if (s.location?.lat != null && s.location?.lng != null) {
        const d = calculateDistanceKm(userCoords.lat, userCoords.lng, s.location.lat, s.location.lng);
        if (!closest || d < closest.distanceKm) {
          closest = { shelter: s, distanceKm: d };
        }
      }
    });
    return closest;
  }, [userCoords, shelters]);

  const nearestCrisis = React.useMemo<NearestCrisisResult | null>(() => {
    if (!userCoords || !crises.length) return null;
    let closest: NearestCrisisResult | null = null;
    crises.forEach((c) => {
      const coords = getCrisisCoords(c);
      if (coords) {
        const d = calculateDistanceKm(userCoords.lat, userCoords.lng, coords.lat, coords.lng);
        const radius = getCrisisRadius(c);
        const inside = d <= radius;
        if (!closest || d < closest.distanceKm) {
          closest = { crisis: c, distanceKm: d, insideZone: inside, radiusKm: radius };
        }
      }
    });
    return closest;
  }, [userCoords, crises]);

  // ── Initialise Map (Leaflet) ───────────────────────────────────────────────

  React.useEffect(() => {
    if (!mapRef.current || mapInst.current) return;
    let cancelled = false;

    async function init() {
      const L = (await import('leaflet')).default;
      if (cancelled || !mapRef.current) return;
      lRef.current = L;

      // Fix Leaflet icons
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      delete (L.Icon.Default.prototype as any)._getIconUrl;
      L.Icon.Default.mergeOptions({
        iconRetinaUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon-2x.png',
        iconUrl:       'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
        shadowUrl:     'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
      });

      const map = L.map(mapRef.current!, {
        center: [7.8731, 80.7718],
        zoom: 7,
        zoomControl: false,
        attributionControl: true,
      });
      mapInst.current = map;

      // High-contrast clean OSM tiles
      L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
        maxZoom: 19,
      }).addTo(map);

      // Fetch district GeoJSON
      const GEO_URL =
        'https://raw.githubusercontent.com/wmgeolab/geoBoundaries/main/releaseData/gbOpen/LKA/ADM2/geoBoundaries-LKA-ADM2.geojson';

      try {
        const res = await fetch(GEO_URL);
        if (res.ok && !cancelled) {
          const geojson = await res.json();
          const geoLayer = L.geoJSON(geojson, {
            style: (feature) => {
              if (!feature) return {};
              const dName = featureDistrict(feature.properties ?? {});
              const pName = featureProvince(feature.properties ?? {}, dName);
              return {
                fillColor: provinceColor(pName, 0.15),
                color: provinceStroke(pName),
                weight: 1.2,
                opacity: 0.75,
                fillOpacity: 0.15,
              };
            },
            onEachFeature: (feature, layer) => {
              const dName = featureDistrict(feature.properties ?? {});
              const pName = featureProvince(feature.properties ?? {}, dName);
              layer.bindTooltip(`<strong>${dName}</strong> · ${pName} Province`, {
                sticky: true,
                className: 'citizen-district-tooltip',
              });
            },
          }).addTo(map);
          geoLayerRef.current = geoLayer;
        }
      } catch {
        // Fallback: draw small dots for districts if offline
        SRI_LANKA_DISTRICTS.forEach((d) => {
          L.circleMarker([d.lat, d.lng], {
            radius: 3.5,
            color: provinceStroke(d.province),
            fillColor: provinceColor(d.province, 0.5),
            fillOpacity: 0.5,
            weight: 1,
          })
            .addTo(map)
            .bindTooltip(`<strong>${d.name}</strong>`);
        });
      }

      setLoading(false);
      setMapReady(true);

      // Auto-detect location on load
      detectLiveLocation(L, map);
    }

    init();
    return () => {
      cancelled = true;
      if (mapInst.current) {
        mapInst.current.remove();
        mapInst.current = null;
      }
    };
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  // ── Detect Live Location function ─────────────────────────────────────────

  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  function detectLiveLocation(L = lRef.current, map = mapInst.current) {
    if (!navigator.geolocation || !L || !map) {
      setGpsError('Geolocation is not supported by your browser.');
      return;
    }
    setGpsLoading(true);
    setGpsError(null);

    navigator.geolocation.getCurrentPosition(
      (pos) => {
        const { latitude: lat, longitude: lng, accuracy } = pos.coords;
        setUserCoords({ lat, lng });
        setGpsLoading(false);

        // Pan to user with smooth animation
        map.setView([lat, lng], 12, { animate: true });

        // Update or create user marker
        if (userMarkerRef.current) {
          userMarkerRef.current.setLatLng([lat, lng]);
        } else {
          const userIcon = L.divIcon({
            className: '',
            html: `
              <div class="citizen-live-pin">
                <div class="citizen-live-pulse"></div>
                <div class="citizen-live-dot">
                  <svg width="12" height="12" viewBox="0 0 24 24" fill="white">
                    <circle cx="12" cy="12" r="10" />
                  </svg>
                </div>
              </div>
            `,
            iconSize: [28, 28],
            iconAnchor: [14, 14],
          });

          userMarkerRef.current = L.marker([lat, lng], {
            icon: userIcon,
            zIndexOffset: 2000,
          })
            .addTo(map)
            .bindPopup(`
              <div style="font-family:inherit;line-height:1.4;padding:4px">
                <div style="display:flex;align-items:center;gap:6px;font-weight:700;color:#1e3a8a;font-size:13px">
                  <span style="display:inline-block;width:8px;height:8px;border-radius:50%;background:#3b82f6"></span>
                  Your Current Location
                </div>
                <p style="margin:4px 0 0;font-size:11px;color:#64748b">
                  GPS: ${lat.toFixed(5)}, ${lng.toFixed(5)} (±${Math.round(accuracy)}m)
                </p>
                <p style="margin:2px 0 0;font-size:11px;font-weight:600;color:#0f172a">
                  ${findClosestDistrict(lat, lng)?.name ?? 'Sri Lanka'} District
                </p>
              </div>
            `)
            .openPopup();
        }

        // Accuracy circle
        if (userAccuracyRef.current) {
          userAccuracyRef.current.setLatLng([lat, lng]);
          userAccuracyRef.current.setRadius(accuracy);
        } else {
          userAccuracyRef.current = L.circle([lat, lng], {
            radius: Math.max(accuracy, 200),
            color: '#3b82f6',
            fillColor: '#93c5fd',
            fillOpacity: 0.12,
            weight: 1.5,
            dashArray: '4 4',
          }).addTo(map);
        }
      },
      (err) => {
        setGpsLoading(false);
        setGpsError(err.message || 'Unable to retrieve your location.');
      },
      { enableHighAccuracy: true, timeout: 15000, maximumAge: 10000 }
    );
  }

  // ── Sync Active Disasters (Crises) ─────────────────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map || !mapReady) return;

    // Remove old crisis markers and circles
    crisisMarkersRef.current.forEach((m) => m.remove());
    crisisMarkersRef.current.clear();
    crisisCirclesRef.current.forEach((c) => c.remove());
    crisisCirclesRef.current.clear();

    if (selectedFilter === 'shelters') return;

    crises.forEach((c) => {
      const coords = getCrisisCoords(c);
      if (!coords) return;
      const { lat, lng } = coords;
      const radiusKm = getCrisisRadius(c);
      const radiusM = radiusKm * 1000;
      const isCritical = c.severity?.toLowerCase() === 'critical';

      // Hazard Zone Circle
      const circle = L.circle([lat, lng], {
        radius: radiusM,
        color: isCritical ? '#dc2626' : '#ea580c',
        fillColor: isCritical ? '#fca5a5' : '#fed7aa',
        fillOpacity: 0.22,
        weight: 2,
        dashArray: '6 4',
      }).addTo(map);
      crisisCirclesRef.current.set(c.id, circle);

      // Pulse pin
      const icon = L.divIcon({
        className: '',
        html: `
          <div class="disaster-map-pin ${isCritical ? 'disaster-critical' : 'disaster-high'}">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="white" stroke-width="2.5">
              <path d="M8.5 14.5A2.5 2.5 0 0 0 11 12c0-1.38-.5-2-1-3-1.072-2.143-.224-4.054 2-6 .5 2.5 2 4.9 4 6.5 2 1.6 3 3.5 3 5.5a7 7 0 1 1-14 0c0-1.153.433-2.294 1-3a2.5 2.5 0 0 0 2.5 2.5z"/>
            </svg>
          </div>
        `,
        iconSize: [28, 28],
        iconAnchor: [14, 14],
      });

      const distStr = userCoords
        ? `${calculateDistanceKm(userCoords.lat, userCoords.lng, lat, lng).toFixed(1)} km away from you`
        : '';

      const marker = L.marker([lat, lng], { icon, zIndexOffset: 1200 })
        .addTo(map)
        .bindPopup(`
          <div style="font-family:inherit;min-width:200px;line-height:1.4">
            <div style="display:flex;align-items:center;gap:6px;margin-bottom:4px">
              <span style="background:${isCritical ? '#fee2e2' : '#ffedd5'};color:${isCritical ? '#dc2626' : '#c2410c'};padding:2px 8px;border-radius:999px;font-size:10px;font-weight:700;text-transform:uppercase">
                ${c.type || 'Disaster'} · ${c.severity || 'Active'}
              </span>
            </div>
            <h4 style="margin:0 0 4px;font-size:14px;font-weight:700;color:#0f172a">${c.name}</h4>
            <p style="margin:0;font-size:11px;color:#64748b">
              District: <strong>${c.location?.district || 'Multiple'}</strong>
            </p>
            <p style="margin:2px 0 0;font-size:11px;color:#64748b">
              Coverage Radius: <strong>${radiusKm} km</strong>
            </p>
            ${distStr ? `<div style="margin-top:6px;padding:4px 6px;border-radius:6px;background:#fef2f2;border:1px solid #fee2e2;font-size:11px;font-weight:600;color:#991b1b">⚠️ ${distStr}</div>` : ''}
          </div>
        `);

      crisisMarkersRef.current.set(c.id, marker);
    });
  }, [mapReady, crises, selectedFilter, userCoords]);

  // ── Sync Shelters ──────────────────────────────────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map || !mapReady) return;

    shelterMarkersRef.current.forEach((m) => m.remove());
    shelterMarkersRef.current.clear();

    if (selectedFilter === 'crises') return;

    shelters.forEach((s) => {
      if (s.location?.lat == null || s.location?.lng == null) return;
      const lat = s.location.lat;
      const lng = s.location.lng;
      const isOpen = s.status === 'open';
      const pct = s.totalCapacity > 0 ? Math.round((s.currentOccupancy / s.totalCapacity) * 100) : 0;
      const hasRoom = s.availableCapacity > 0;

      const bgColor = !isOpen ? '#94a3b8' : hasRoom ? (pct >= 85 ? '#ea580c' : '#059669') : '#dc2626';

      const icon = L.divIcon({
        className: '',
        html: `
          <div class="shelter-map-pin" style="background:${bgColor}">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="white" stroke-width="2.5">
              <path d="M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>
              <polyline points="9 22 9 12 15 12 15 22"/>
            </svg>
          </div>
        `,
        iconSize: [26, 26],
        iconAnchor: [13, 13],
      });

      const distKm = userCoords
        ? calculateDistanceKm(userCoords.lat, userCoords.lng, lat, lng).toFixed(1)
        : null;

      const marker = L.marker([lat, lng], { icon, zIndexOffset: 1000 })
        .addTo(map)
        .bindPopup(`
          <div style="font-family:inherit;min-width:210px;line-height:1.4">
            <div style="display:flex;align-items:center;justify-content:space-between;margin-bottom:4px">
              <span style="background:${isOpen ? '#ecfdf5' : '#f1f5f9'};color:${isOpen ? '#059669' : '#64748b'};padding:2px 8px;border-radius:999px;font-size:10px;font-weight:700;text-transform:uppercase">
                ${s.status}
              </span>
              ${distKm ? `<span style="font-size:11px;font-weight:700;color:#2563eb">${distKm} km away</span>` : ''}
            </div>
            <h4 style="margin:0 0 2px;font-size:13px;font-weight:700;color:#0f172a">${s.name}</h4>
            <p style="margin:0;font-size:11px;color:#64748b">${s.location?.address ?? ''}${s.location?.district ? `, ${s.location.district}` : ''}</p>
            
            <div style="margin:6px 0;padding:6px;border-radius:8px;background:#f8fafc;border:1px solid #e2e8f0">
              <div style="display:flex;justify-content:space-between;font-size:11px;margin-bottom:2px">
                <span style="color:#64748b">Free spaces:</span>
                <strong style="color:${hasRoom ? '#059669' : '#dc2626'}">${s.availableCapacity} / ${s.totalCapacity}</strong>
              </div>
              <div style="height:4px;width:100%;background:#e2e8f0;border-radius:999px;overflow:hidden">
                <div style="height:100%;width:${pct}%;background:${pct >= 85 ? '#ea580c' : '#059669'}"></div>
              </div>
            </div>

            ${s.isAccessible ? '<div style="font-size:10px;color:#059669;font-weight:600;margin-bottom:4px">♿ Wheelchair accessible</div>' : ''}

            <div style="display:flex;gap:6px;margin-top:8px">
              ${s.contactPhone ? `
                <a href="tel:${s.contactPhone.replace(/\\s/g, '')}" style="display:inline-flex;align-items:center;gap:4px;padding:4px 8px;background:#f1f5f9;color:#0f172a;border-radius:6px;font-size:11px;font-weight:600;text-decoration:none">
                  📞 Call
                </a>
              ` : ''}
              <a href="https://www.google.com/maps/dir/?api=1&destination=${lat},${lng}" target="_blank" rel="noopener noreferrer" style="display:inline-flex;align-items:center;gap:4px;padding:4px 8px;background:#2563eb;color:#fff;border-radius:6px;font-size:11px;font-weight:600;text-decoration:none;margin-left:auto">
                Directions ↗
              </a>
            </div>
          </div>
        `);

      marker.on('click', () => {
        onShelterSelect?.(s);
      });

      shelterMarkersRef.current.set(s.id, marker);
    });
  }, [mapReady, shelters, selectedFilter, userCoords, onShelterSelect]);

  // ── Fly to Nearest Shelter ────────────────────────────────────────────────

  function flyToNearestShelter() {
    if (!nearestShelter || !mapInst.current) return;
    const { shelter } = nearestShelter;
    if (shelter.location?.lat != null && shelter.location?.lng != null) {
      mapInst.current.setView([shelter.location.lat, shelter.location.lng], 14, { animate: true });
      const marker = shelterMarkersRef.current.get(shelter.id);
      if (marker) marker.openPopup();
      onShelterSelect?.(shelter);
    }
  }

  // ── Fly to Nearest Disaster ───────────────────────────────────────────────

  function flyToNearestDisaster() {
    if (!nearestCrisis || !mapInst.current) return;
    const coords = getCrisisCoords(nearestCrisis.crisis);
    if (coords) {
      mapInst.current.setView([coords.lat, coords.lng], 11, { animate: true });
      const marker = crisisMarkersRef.current.get(nearestCrisis.crisis.id);
      if (marker) marker.openPopup();
    }
  }

  // ── District filter change ────────────────────────────────────────────────

  function onDistrictChange(dName: string) {
    setActiveDistrict(dName);
    if (!mapInst.current) return;
    if (!dName) {
      mapInst.current.setView([7.8731, 80.7718], 7, { animate: true });
      return;
    }
    const d = SRI_LANKA_DISTRICTS.find((x) => x.name.toLowerCase() === dName.toLowerCase());
    if (d) {
      mapInst.current.setView([d.lat, d.lng], 10, { animate: true });
    }
  }

  // ── Render ────────────────────────────────────────────────────────────────

  return (
    <div className={cn('relative flex flex-col overflow-hidden rounded-2xl border border-[var(--border-brand)] bg-white shadow-sm', className)}>
      {/* ── Top Situational Awareness Banner (Citizen Alert) ── */}
      {nearestCrisis && (
        <div
          className={cn(
            'flex flex-wrap items-center justify-between gap-3 border-b px-4 py-2.5 text-xs transition-colors',
            nearestCrisis.insideZone
              ? 'border-red-200 bg-red-50 text-red-900'
              : 'border-amber-200 bg-amber-50/80 text-amber-900'
          )}
        >
          <div className="flex items-center gap-2">
            <span className={cn('flex size-2 rounded-full', nearestCrisis.insideZone ? 'bg-red-600 animate-ping' : 'bg-amber-500')} />
            <ShieldAlert className={cn('size-4 shrink-0', nearestCrisis.insideZone ? 'text-red-600' : 'text-amber-600')} />
            <div>
              <strong className="font-semibold">{nearestCrisis.crisis.name}</strong>
              <span className="mx-1.5 opacity-60">·</span>
              <span>
                {nearestCrisis.insideZone
                  ? `⚠️ You are inside the ${nearestCrisis.radiusKm}km operational disaster area!`
                  : `${nearestCrisis.distanceKm.toFixed(1)} km from your detected location`}
              </span>
            </div>
          </div>

          <div className="flex items-center gap-2">
            <button
              type="button"
              onClick={flyToNearestDisaster}
              className={cn(
                'rounded-lg px-2.5 py-1 text-[11px] font-semibold transition-colors',
                nearestCrisis.insideZone
                  ? 'bg-red-600 text-white hover:bg-red-700'
                  : 'bg-amber-600 text-white hover:bg-amber-700'
              )}
            >
              View Zone
            </button>
            {nearestShelter && (
              <button
                type="button"
                onClick={flyToNearestShelter}
                className="rounded-lg border border-emerald-600/30 bg-emerald-600 px-2.5 py-1 text-[11px] font-semibold text-white hover:bg-emerald-700"
              >
                Safe Shelter ({nearestShelter.distanceKm.toFixed(1)}km) →
              </button>
            )}
          </div>
        </div>
      )}

      {/* ── Floating Controls Bar (Map overlay) ── */}
      <div className="pointer-events-none absolute top-3 left-3 right-3 z-[450] flex flex-wrap items-center justify-between gap-2">
        {/* District selector + GPS pill */}
        <div className="pointer-events-auto flex items-center gap-2 rounded-xl border border-slate-200/90 bg-white/95 px-2.5 py-1.5 shadow-md backdrop-blur-md">
          <MapPin className="size-3.5 text-[var(--brand-orange)]" />
          <select
            value={activeDistrict}
            onChange={(e) => onDistrictChange(e.target.value)}
            className="bg-transparent text-xs font-semibold text-[var(--navy)] outline-none cursor-pointer"
          >
            <option value="">All Sri Lanka</option>
            {SRI_LANKA_DISTRICTS.map((d) => (
              <option key={d.name} value={d.name}>
                {d.name} District
              </option>
            ))}
          </select>
          {userCoords && (
            <span className="border-l border-slate-200 pl-2 text-[11px] font-medium text-emerald-600">
              ● GPS Active
            </span>
          )}
        </div>

        {/* Filter pills */}
        <div className="pointer-events-auto flex items-center gap-1 rounded-xl border border-slate-200/90 bg-white/95 p-1 shadow-md backdrop-blur-md">
          {(['all', 'shelters', 'crises'] as const).map((mode) => (
            <button
              key={mode}
              type="button"
              onClick={() => setSelectedFilter(mode)}
              className={cn(
                'rounded-lg px-2.5 py-1 text-xs font-medium capitalize transition-colors',
                selectedFilter === mode
                  ? 'bg-[var(--navy)] text-white shadow-xs'
                  : 'text-slate-600 hover:text-[var(--navy)]'
              )}
            >
              {mode === 'all' ? 'All Points' : mode === 'shelters' ? 'Shelters' : 'Disasters'}
            </button>
          ))}
        </div>
      </div>

      {/* ── Map Canvas ── */}
      <div className="relative w-full" style={{ height }}>
        {/* Loading Spinner */}
        {loading && (
          <div className="absolute inset-0 z-[500] flex flex-col items-center justify-center bg-slate-50/90 gap-2.5">
            <div className="size-9 rounded-full border-4 border-[var(--brand-orange)] border-t-transparent animate-spin" />
            <span className="text-xs font-medium text-slate-600">Loading Relief & Safety Map…</span>
          </div>
        )}

        {/* GPS Error toast */}
        {gpsError && (
          <div className="absolute top-14 left-4 z-[450] max-w-sm rounded-xl border border-red-200 bg-white p-3 text-xs text-red-600 shadow-lg">
            <span className="font-semibold">Location Notice:</span> {gpsError} You can still view shelters and disasters across Sri Lanka.
          </div>
        )}

        {/* Leaflet map div */}
        <div ref={mapRef} className="h-full w-full" style={{ zIndex: 0 }} />

        {/* Bottom Right Controls */}
        <div className="pointer-events-none absolute bottom-4 right-4 z-[450] flex flex-col items-end gap-2">
          {/* Quick Actions */}
          <div className="pointer-events-auto flex items-center gap-2">
            {nearestShelter && (
              <button
                type="button"
                onClick={flyToNearestShelter}
                className="flex items-center gap-1.5 rounded-xl border border-emerald-600/40 bg-emerald-600 px-3 py-2 text-xs font-semibold text-white shadow-lg transition-transform hover:scale-105"
              >
                <Home className="size-3.5" />
                Nearest Shelter ({nearestShelter.distanceKm.toFixed(1)} km)
              </button>
            )}
          </div>

          {/* Map Controls */}
          <div className="pointer-events-auto flex flex-col overflow-hidden rounded-xl border border-slate-200 bg-white shadow-md">
            <button
              type="button"
              onClick={() => detectLiveLocation()}
              disabled={gpsLoading}
              className="p-2 text-slate-700 hover:bg-slate-50 transition-colors"
              title="Detect My Location"
            >
              <LocateFixed className={cn('size-4 text-blue-600', gpsLoading && 'animate-spin')} />
            </button>
            <button
              type="button"
              onClick={() => mapInst.current?.zoomIn()}
              className="border-t border-slate-100 p-2 text-slate-700 hover:bg-slate-50 transition-colors"
              title="Zoom In"
            >
              <ZoomIn className="size-4" />
            </button>
            <button
              type="button"
              onClick={() => mapInst.current?.zoomOut()}
              className="border-t border-slate-100 p-2 text-slate-700 hover:bg-slate-50 transition-colors"
              title="Zoom Out"
            >
              <ZoomOut className="size-4" />
            </button>
            <button
              type="button"
              onClick={() => mapInst.current?.setView([7.8731, 80.7718], 7, { animate: true })}
              className="border-t border-slate-100 p-2 text-slate-700 hover:bg-slate-50 transition-colors"
              title="Reset Island View"
            >
              <Compass className="size-4" />
            </button>
          </div>
        </div>

        {/* Bottom Left Legend */}
        <div className="pointer-events-none absolute bottom-4 left-4 z-[450] hidden sm:flex items-center gap-3 rounded-xl border border-slate-200/90 bg-white/95 px-3 py-1.5 text-[11px] font-medium text-slate-700 shadow-md backdrop-blur-md">
          <span className="flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-blue-600" /> You
          </span>
          <span className="flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-emerald-600" /> Safe Shelter
          </span>
          <span className="flex items-center gap-1.5">
            <span className="size-2.5 rounded-full bg-red-600" /> Active Disaster
          </span>
        </div>
      </div>

      {/* ── CSS Styles for Citizen Pins & Animations ── */}
      <style>{`
        .citizen-live-pin {
          position: relative;
          width: 28px;
          height: 28px;
          display: flex;
          align-items: center;
          justify-content: center;
        }
        .citizen-live-dot {
          width: 18px;
          height: 18px;
          border-radius: 50%;
          background: #2563eb;
          border: 3px solid #ffffff;
          box-shadow: 0 2px 8px rgba(37,99,235,0.5);
          display: flex;
          align-items: center;
          justify-content: center;
          z-index: 2;
        }
        .citizen-live-pulse {
          position: absolute;
          width: 28px;
          height: 28px;
          border-radius: 50%;
          background: rgba(37,99,235,0.3);
          animation: citizen-ping 1.8s infinite cubic-bezier(0, 0, 0.2, 1);
          z-index: 1;
        }
        @keyframes citizen-ping {
          75%, 100% {
            transform: scale(2.2);
            opacity: 0;
          }
        }
        .disaster-map-pin {
          width: 28px;
          height: 28px;
          border-radius: 50%;
          border: 2px solid #ffffff;
          display: flex;
          align-items: center;
          justify-content: center;
          box-shadow: 0 2px 10px rgba(0,0,0,0.35);
          animation: disaster-glow 2s infinite ease-in-out;
        }
        .disaster-critical {
          background: #dc2626;
        }
        .disaster-high {
          background: #ea580c;
        }
        @keyframes disaster-glow {
          0%, 100% { box-shadow: 0 0 0 0 rgba(220,38,38,0.5); }
          50% { box-shadow: 0 0 0 8px rgba(220,38,38,0); }
        }
        .shelter-map-pin {
          width: 26px;
          height: 26px;
          border-radius: 8px;
          border: 2px solid #ffffff;
          display: flex;
          align-items: center;
          justify-content: center;
          box-shadow: 0 2px 8px rgba(0,0,0,0.25);
          transition: transform 0.2s;
          cursor: pointer;
        }
        .shelter-map-pin:hover {
          transform: scale(1.15);
        }
        .citizen-district-tooltip {
          background: #ffffff !important;
          color: #0f172a !important;
          border: 1px solid #e2e8f0 !important;
          border-radius: 6px !important;
          padding: 4px 8px !important;
          font-size: 11px !important;
          box-shadow: 0 4px 12px rgba(0,0,0,0.1) !important;
        }
      `}</style>
    </div>
  );
}
