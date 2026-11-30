'use client';

/**
 * CrisisMap — Command Center operational map built on Leaflet + OpenStreetMap.
 *
 * Replaces the previous SVG-based illustration with a real GIS map that:
 *  - Shows OpenStreetMap tiles (no API key needed)
 *  - Fetches Sri Lanka district GeoJSON boundaries from geoBoundaries CDN
 *  - Plots assistance request pins (colour-coded by priority)
 *  - Plots shelter & warehouse markers
 *  - Draws the crisis event's operational radius circle
 *  - Heatmap density rings per request (togglable)
 *  - Layer toggles (Requests / Shelters / Warehouses / Heat)
 *  - Priority filter
 *  - Zoom in / zoom out / reset view controls
 *  - Click request pin → onSelectRequest; click shelter → onSelectShelter
 *  - Hover tooltip + selected incident card identical to previous design
 *
 * Props surface is 100% backward-compatible with the previous CrisisMap.
 */

import * as React from 'react';
import type { AssistanceRequest, CrisisEvent, Priority, Shelter, Warehouse } from '@/lib/ops/types';
import { SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';
import { cn } from '@/lib/utils';
import { PriorityBadge } from '@/components/shared/badges';
import {
  Compass, Flame, Home, MapPin, Package, Radio, ZoomIn, ZoomOut, LocateFixed,
} from 'lucide-react';

// ─── Props ───────────────────────────────────────────────────────────────────

interface CrisisMapProps {
  crisisEvent?: CrisisEvent;
  requests: AssistanceRequest[];
  shelters: Shelter[];
  warehouses?: Warehouse[];
  selectedRequestId?: string | null;
  onSelectRequest: (id: string | null) => void;
  selectedShelterId?: string | null;
  onSelectShelter?: (id: string | null) => void;
  onOpenRequestDetails?: (id: string) => void;
  className?: string;
}

// ─── Province colours (matches location-picker-map) ──────────────────────────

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

function provinceColor(province: string, alpha = 0.25): string {
  return hexToRgba(PROVINCE_COLORS[province] ?? '#64748b', alpha);
}
function provinceStroke(province: string): string {
  return hexToRgba(PROVINCE_COLORS[province] ?? '#64748b', 0.7);
}

// ─── Priority colours ─────────────────────────────────────────────────────────

const PRIORITY_HEX: Record<string, string> = {
  critical: '#ef4444',
  high:     '#f97316',
  medium:   '#f59e0b',
  low:      '#22c55e',
};

// ─── GeoJSON helper ───────────────────────────────────────────────────────────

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

export function CrisisMap({
  crisisEvent,
  requests,
  shelters,
  warehouses = [],
  selectedRequestId,
  onSelectRequest,
  onSelectShelter,
  onOpenRequestDetails,
  className,
}: CrisisMapProps) {
  const mapRef      = React.useRef<HTMLDivElement>(null);
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const lRef        = React.useRef<any>(null);  // Leaflet
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const mapInst     = React.useRef<any>(null);  // L.Map
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const markersRef  = React.useRef<Map<string, any>>(new Map());
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const circleRef   = React.useRef<any>(null);  // operational radius circle
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const heatLayerRef= React.useRef<any[]>([]);  // heatmap circles
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const geoLayerRef = React.useRef<any>(null);  // district GeoJSON
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const reqLayerRef = React.useRef<Map<string, any>>(new Map());   // request markers
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const shLayerRef  = React.useRef<Map<string, any>>(new Map());   // shelter markers
  // eslint-disable-next-line @typescript-eslint/no-explicit-any
  const whLayerRef  = React.useRef<Map<string, any>>(new Map());   // warehouse markers

  const [mapReady,       setMapReady]       = React.useState(false);
  const [loading,        setLoading]        = React.useState(true);
  const [showRequests,   setShowRequests]   = React.useState(true);
  const [showShelters,   setShowShelters]   = React.useState(true);
  const [showWarehouses, setShowWarehouses] = React.useState(true);
  const [showHeatmap,    setShowHeatmap]    = React.useState(false);
  const [priorityFilter, setPriorityFilter] = React.useState<Priority | 'all'>('all');

  // Tooltip state (replicated for the dark overlay)
  const [hovered, setHovered] = React.useState<{
    type: 'request' | 'shelter' | 'warehouse';
    // eslint-disable-next-line @typescript-eslint/no-explicit-any
    data: any;
  } | null>(null);

  // ── Filtered lists ────────────────────────────────────────────────────────

  const filteredRequests = React.useMemo(() => {
    if (!showRequests) return [];
    return requests.filter((r) => {
      if (!Number.isFinite(r.location?.lat) || !Number.isFinite(r.location?.lng)) return false;
      if (r.location.lat === 0 && r.location.lng === 0) return false;
      if (priorityFilter !== 'all' && r.priority !== priorityFilter) return false;
      return true;
    });
  }, [requests, showRequests, priorityFilter]);

  const validShelters = React.useMemo(
    () =>
      showShelters
        ? shelters.filter(
            (s) =>
              Number.isFinite(s.location?.lat) &&
              Number.isFinite(s.location?.lng) &&
              !(s.location.lat === 0 && s.location.lng === 0)
          )
        : [],
    [shelters, showShelters]
  );

  const validWarehouses = React.useMemo(
    () =>
      showWarehouses
        ? warehouses.filter(
            (w) =>
              Number.isFinite(w.latitude) &&
              Number.isFinite(w.longitude) &&
              !(w.latitude === 0 && w.longitude === 0)
          )
        : [],
    [warehouses, showWarehouses]
  );

  const selectedRequest = React.useMemo(
    () => requests.find((r) => r.id === selectedRequestId) ?? null,
    [requests, selectedRequestId]
  );

  // ── Init Leaflet map (once) ───────────────────────────────────────────────

  React.useEffect(() => {
    if (!mapRef.current || mapInst.current) return;
    let cancelled = false;

    async function init() {
      const L = (await import('leaflet')).default;
      if (cancelled || !mapRef.current) return;
      lRef.current = L;

      // Fix default marker icon URLs (webpack breaks them)
      // eslint-disable-next-line @typescript-eslint/no-explicit-any
      delete (L.Icon.Default.prototype as any)._getIconUrl;
      L.Icon.Default.mergeOptions({
        iconRetinaUrl: 'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon-2x.png',
        iconUrl:       'https://unpkg.com/leaflet@1.9.4/dist/images/marker-icon.png',
        shadowUrl:     'https://unpkg.com/leaflet@1.9.4/dist/images/marker-shadow.png',
      });

      const map = L.map(mapRef.current!, {
        center:    [7.8731, 80.7718],
        zoom:      7,
        zoomControl: false,          // we render our own zoom controls
        attributionControl: true,
      });
      mapInst.current = map;

      // OSM tile layer
      L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
        attribution: '© <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
        maxZoom: 18,
        // Apply dark-ish filter via CSS on the tile pane
        className: 'map-tiles-dark',
      }).addTo(map);

      // ── Fetch district GeoJSON ──────────────────────────────────────────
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
                fillColor:   provinceColor(pName, 0.18),
                color:       provinceStroke(pName),
                weight:      1.2,
                opacity:     0.7,
                fillOpacity: 0.18,
              };
            },
            onEachFeature: (feature, layer) => {
              const dName = featureDistrict(feature.properties ?? {});
              const pName = featureProvince(feature.properties ?? {}, dName);
              layer.bindTooltip(
                `<strong style="color:#f8fafc">${dName}</strong><br/><span style="color:#94a3b8">${pName} Province</span>`,
                { sticky: true, className: 'leaflet-tooltip-ops' }
              );
            },
          }).addTo(map);
          geoLayerRef.current = geoLayer;
        }
      } catch {
        // No network — fallback: show district dot markers
        SRI_LANKA_DISTRICTS.forEach((d) => {
          L.circleMarker([d.lat, d.lng], {
            radius: 4,
            color: provinceStroke(d.province),
            fillColor: provinceColor(d.province, 0.6),
            fillOpacity: 0.6,
            weight: 1,
          })
            .addTo(map)
            .bindTooltip(`<strong>${d.name}</strong>`);
        });
      }

      setLoading(false);
      setMapReady(true);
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

  // ── Draw / sync crisis event radius circle ───────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map) return;

    if (circleRef.current) {
      circleRef.current.remove();
      circleRef.current = null;
    }

    if (
      crisisEvent?.location?.lat &&
      crisisEvent?.location?.lng &&
      crisisEvent?.operationalArea?.radiusKm
    ) {
      const { lat, lng } = crisisEvent.location;
      const radiusM = crisisEvent.operationalArea.radiusKm * 1000;

      // Pan to crisis event centre when it first loads
      map.setView([lat, lng], 8, { animate: true });

      circleRef.current = L.circle([lat, lng], {
        radius:      radiusM,
        color:       '#ef4444',
        fillColor:   '#fca5a5',
        fillOpacity: 0.08,
        weight:      2,
        dashArray:   '8 5',
      }).addTo(map);

      // Crisis centre marker (pulsing icon via DivIcon)
      const crisisIcon = L.divIcon({
        className: '',
        html: `<div style="
          width:18px;height:18px;border-radius:50%;
          background:#ef4444;border:3px solid #fff;
          box-shadow:0 0 0 4px rgba(239,68,68,0.35);
          animation:crisis-pulse 1.5s infinite;
        "></div>`,
        iconSize:   [18, 18],
        iconAnchor: [9, 9],
      });

      L.marker([lat, lng], { icon: crisisIcon, zIndexOffset: 1000 })
        .addTo(map)
        .bindTooltip(
          `<strong style="color:#f87171">${crisisEvent.name}</strong><br/>
           <span style="color:#94a3b8">Operational radius: ${crisisEvent.operationalArea.radiusKm} km</span>`,
          { permanent: false }
        );
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mapReady, crisisEvent?.id, crisisEvent?.operationalArea?.radiusKm]);

  // ── Sync request markers ─────────────────────────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map) return;

    // Remove old markers
    reqLayerRef.current.forEach((m) => m.remove());
    reqLayerRef.current.clear();

    filteredRequests.forEach((req) => {
      const color = PRIORITY_HEX[req.priority] ?? '#64748b';
      const isSelected = req.id === selectedRequestId;
      const icon = L.divIcon({
        className: '',
        html: `<div style="
          width:${isSelected ? 20 : 14}px;
          height:${isSelected ? 20 : 14}px;
          border-radius:50%;
          background:${color};
          border:${isSelected ? '3px solid #fff' : '2px solid rgba(255,255,255,0.8)'};
          box-shadow:0 2px 6px rgba(0,0,0,0.5)${isSelected ? ',0 0 0 4px ' + color + '55' : ''};
          cursor:pointer;
          transition:all 0.15s;
        "></div>`,
        iconSize:   [isSelected ? 20 : 14, isSelected ? 20 : 14],
        iconAnchor: [isSelected ? 10 : 7,  isSelected ? 10 : 7],
      });

      const marker = L.marker([req.location.lat, req.location.lng], { icon })
        .addTo(map)
        .on('click', () => onSelectRequest(req.id))
        .on('mouseover', () => setHovered({ type: 'request', data: req }))
        .on('mouseout',  () => setHovered(null));

      reqLayerRef.current.set(req.id, marker);
    });
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mapReady, filteredRequests, selectedRequestId]);

  // ── Sync shelter markers ─────────────────────────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map) return;

    shLayerRef.current.forEach((m) => m.remove());
    shLayerRef.current.clear();

    validShelters.forEach((s) => {
      const icon = L.divIcon({
        className: '',
        html: `<div style="
          width:22px;height:22px;border-radius:6px;
          background:#1d4ed8;border:2px solid #93c5fd;
          display:flex;align-items:center;justify-content:center;
          box-shadow:0 2px 6px rgba(0,0,0,0.4);cursor:pointer;
        ">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="#bfdbfe" stroke-width="2.5">
            <path d="M3 9l9-7 9 7v11a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/>
            <polyline points="9 22 9 12 15 12 15 22"/>
          </svg>
        </div>`,
        iconSize:   [22, 22],
        iconAnchor: [11, 11],
      });

      const marker = L.marker([s.location.lat, s.location.lng], { icon })
        .addTo(map)
        .on('click', () => onSelectShelter?.(s.id))
        .on('mouseover', () => setHovered({ type: 'shelter', data: s }))
        .on('mouseout',  () => setHovered(null));

      shLayerRef.current.set(s.id, marker);
    });
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mapReady, validShelters]);

  // ── Sync warehouse markers ───────────────────────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map) return;

    whLayerRef.current.forEach((m) => m.remove());
    whLayerRef.current.clear();

    validWarehouses.forEach((w) => {
      const icon = L.divIcon({
        className: '',
        html: `<div style="
          width:22px;height:22px;border-radius:5px;
          background:#065f46;border:2px solid #6ee7b7;
          display:flex;align-items:center;justify-content:center;
          box-shadow:0 2px 6px rgba(0,0,0,0.4);cursor:pointer;
        ">
          <svg width="12" height="12" viewBox="0 0 24 24" fill="none" stroke="#a7f3d0" stroke-width="2.5">
            <rect x="2" y="7" width="20" height="14" rx="2"/>
            <path d="M16 7V5a2 2 0 0 0-2-2h-4a2 2 0 0 0-2 2v2"/>
          </svg>
        </div>`,
        iconSize:   [22, 22],
        iconAnchor: [11, 11],
      });

      const marker = L.marker([w.latitude, w.longitude], { icon })
        .addTo(map)
        .on('mouseover', () => setHovered({ type: 'warehouse', data: w }))
        .on('mouseout',  () => setHovered(null));

      whLayerRef.current.set(w.id, marker);
    });
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mapReady, validWarehouses]);

  // ── Sync heatmap density circles ─────────────────────────────────────────

  React.useEffect(() => {
    const L = lRef.current;
    const map = mapInst.current;
    if (!L || !map) return;

    heatLayerRef.current.forEach((c) => c.remove());
    heatLayerRef.current = [];

    if (showHeatmap) {
      filteredRequests.forEach((req) => {
        const r = req.priority === 'critical' ? 8000 : req.priority === 'high' ? 5000 : 3000;
        const color = PRIORITY_HEX[req.priority] ?? '#f59e0b';
        const c = L.circle([req.location.lat, req.location.lng], {
          radius:      r,
          color:       'transparent',
          fillColor:   color,
          fillOpacity: 0.14,
          weight:      0,
        }).addTo(map);
        heatLayerRef.current.push(c);
      });
    }
  // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [mapReady, showHeatmap, filteredRequests]);

  // ── Zoom helpers ──────────────────────────────────────────────────────────

  function zoomIn()  { mapInst.current?.zoomIn();  }
  function zoomOut() { mapInst.current?.zoomOut(); }
  function resetView() {
    if (crisisEvent?.location?.lat && crisisEvent?.location?.lng) {
      mapInst.current?.setView([crisisEvent.location.lat, crisisEvent.location.lng], 8, { animate: true });
    } else {
      mapInst.current?.setView([7.8731, 80.7718], 7, { animate: true });
    }
  }
  function myLocation() {
    navigator.geolocation?.getCurrentPosition(({ coords }) => {
      mapInst.current?.setView([coords.latitude, coords.longitude], 11, { animate: true });
    });
  }

  // ── Render ────────────────────────────────────────────────────────────────

  return (
    <div
      className={cn(
        'relative flex h-full w-full flex-col overflow-hidden rounded-xl border border-border bg-[#0b1220] text-slate-100 shadow-inner select-none',
        className
      )}
    >
      {/* ── Top Floating Layer Toggles ── */}
      <div className="pointer-events-none absolute top-3 left-3 right-3 z-[500] flex flex-wrap items-center justify-between gap-2">
        {/* Title pill */}
        <div className="pointer-events-auto flex items-center gap-2 rounded-xl border border-slate-700/60 bg-slate-900/90 px-3 py-1.5 shadow-lg backdrop-blur-md">
          <span className="relative flex size-2.5">
            <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-red-400 opacity-75" />
            <span className="relative inline-flex size-2.5 rounded-full bg-red-500" />
          </span>
          <span className="text-xs font-semibold tracking-wide text-white">
            {crisisEvent ? crisisEvent.name : 'Sri Lanka · All Crisis Events'}
          </span>
          <span className="text-[11px] text-slate-400">|</span>
          <span className="font-mono text-[11px] text-amber-400">
            {filteredRequests.length} Incidents
          </span>
        </div>

        {/* Layer toggle buttons */}
        <div className="pointer-events-auto flex flex-wrap items-center gap-1.5 rounded-xl border border-slate-700/60 bg-slate-900/90 p-1.5 shadow-lg backdrop-blur-md">
          <button
            type="button"
            onClick={() => setShowRequests(!showRequests)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-medium transition-all',
              showRequests ? 'border border-red-500/40 bg-red-500/20 text-red-300' : 'text-slate-400 hover:text-white'
            )}
          >
            <Flame className="size-3.5 text-red-400" />
            <span>Requests</span>
          </button>
          <button
            type="button"
            onClick={() => setShowShelters(!showShelters)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-medium transition-all',
              showShelters ? 'border border-blue-500/40 bg-blue-500/20 text-blue-300' : 'text-slate-400 hover:text-white'
            )}
          >
            <Home className="size-3.5 text-blue-400" />
            <span>Shelters</span>
          </button>
          <button
            type="button"
            onClick={() => setShowWarehouses(!showWarehouses)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-medium transition-all',
              showWarehouses ? 'border border-emerald-500/40 bg-emerald-500/20 text-emerald-300' : 'text-slate-400 hover:text-white'
            )}
          >
            <Package className="size-3.5 text-emerald-400" />
            <span>Warehouses</span>
          </button>
          <button
            type="button"
            onClick={() => setShowHeatmap(!showHeatmap)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-medium transition-all',
              showHeatmap ? 'border border-violet-500/40 bg-violet-500/20 text-violet-300' : 'text-slate-400 hover:text-white'
            )}
          >
            <Radio className="size-3.5 text-violet-400" />
            <span>Heat</span>
          </button>
        </div>
      </div>

      {/* ── Map container ── */}
      <div className="relative flex-1 min-h-0">
        {/* Loading skeleton */}
        {loading && (
          <div className="absolute inset-0 z-[600] flex flex-col items-center justify-center bg-[#0b1220] gap-3">
            <div className="size-9 rounded-full border-4 border-red-500 border-t-transparent animate-spin" />
            <span className="text-xs text-slate-400">Loading Sri Lanka OSM map…</span>
          </div>
        )}

        {/* Hover tooltip (custom dark overlay — doesn't block Leaflet events) */}
        {hovered && (
          <div className="pointer-events-none absolute bottom-24 left-4 z-[600] w-64 rounded-xl border border-slate-700 bg-slate-900/95 p-3 text-xs shadow-2xl backdrop-blur-md">
            {hovered.type === 'request' && (
              <div>
                <div className="mb-1 flex items-center justify-between">
                  <PriorityBadge priority={hovered.data.priority} size="sm" />
                  <span className="font-mono text-[10px] text-slate-400">{hovered.data.referenceNumber}</span>
                </div>
                <p className="truncate font-semibold text-slate-100">{hovered.data.citizenName || hovered.data.title}</p>
                <p className="mt-0.5 line-clamp-2 text-[11px] text-slate-300">{hovered.data.description}</p>
                <div className="mt-1.5 flex items-center justify-between border-t border-slate-800 pt-1 text-[10px] text-slate-400">
                  <span>{hovered.data.location?.district || 'Sri Lanka'}</span>
                  {hovered.data.aiRecommendation && (
                    <span className="font-medium text-violet-400">AI: {hovered.data.aiRecommendation.confidence}%</span>
                  )}
                </div>
              </div>
            )}
            {hovered.type === 'shelter' && (
              <div>
                <div className="mb-1 flex items-center justify-between">
                  <span className="font-semibold text-blue-400">Shelter</span>
                  <span className="text-[10px] text-slate-400">
                    {hovered.data.currentOccupancy}/{hovered.data.totalCapacity}
                  </span>
                </div>
                <p className="font-bold text-slate-100">{hovered.data.name}</p>
                <p className="mt-0.5 text-[11px] text-slate-400">{hovered.data.location?.district || hovered.data.location?.address}</p>
              </div>
            )}
            {hovered.type === 'warehouse' && (
              <div>
                <span className="font-semibold text-emerald-400">Warehouse</span>
                <p className="mt-0.5 font-bold text-slate-100">{hovered.data.name}</p>
                <p className="mt-0.5 text-[11px] text-slate-400">{hovered.data.district || hovered.data.province || 'Sri Lanka'}</p>
              </div>
            )}
          </div>
        )}

        {/* Leaflet map DOM node */}
        <div ref={mapRef} className="h-full w-full" style={{ zIndex: 0, background: '#0b1220' }} />
      </div>

      {/* ── Selected Incident Card ── */}
      {selectedRequest && (
        <div className="absolute bottom-14 left-4 right-4 z-[500] rounded-xl border border-slate-700/80 bg-slate-900/95 p-4 shadow-2xl backdrop-blur-md md:right-auto md:w-96">
          <div className="flex items-start justify-between gap-2">
            <div>
              <div className="mb-1 flex items-center gap-2">
                <PriorityBadge priority={selectedRequest.priority} />
                <span className="font-mono text-xs text-slate-400">{selectedRequest.referenceNumber}</span>
              </div>
              <h4 className="text-sm font-bold text-slate-100">
                {selectedRequest.citizenName || selectedRequest.title}
                {selectedRequest.householdSize ? ` (${selectedRequest.householdSize} members)` : ''}
              </h4>
            </div>
            <button
              type="button"
              onClick={() => onSelectRequest(null)}
              className="rounded-lg p-1 text-slate-400 hover:bg-slate-800 hover:text-white"
            >
              ✕
            </button>
          </div>
          <p className="mt-2 line-clamp-2 text-xs text-slate-300">{selectedRequest.description}</p>
          <div className="mt-3 flex items-center justify-between border-t border-slate-800 pt-2.5 text-xs">
            <div className="flex items-center gap-1.5 text-slate-400">
              <MapPin className="size-3.5" />
              <span>{selectedRequest.location?.district || selectedRequest.location?.address || 'Sri Lanka'}</span>
            </div>
            {onOpenRequestDetails && (
              <button
                type="button"
                onClick={() => onOpenRequestDetails(selectedRequest.id)}
                className="font-medium text-[var(--brand-orange)] hover:underline"
              >
                Open popup →
              </button>
            )}
          </div>
        </div>
      )}

      {/* ── Legend (bottom-left) ── */}
      {!selectedRequest && (
        <div className="pointer-events-none absolute bottom-14 left-4 z-[500] hidden items-center gap-3 rounded-xl border border-slate-700/60 bg-slate-900/85 px-3 py-2 text-[11px] text-slate-300 shadow-lg backdrop-blur-md sm:flex">
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-red-500" /> Critical</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-orange-500" /> High</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-amber-400" /> Medium</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-blue-500" /> Shelter</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-sm bg-emerald-500" /> Warehouse</span>
        </div>
      )}

      {/* ── Bottom-right Controls ── */}
      <div className="pointer-events-none absolute bottom-4 right-4 z-[500] flex flex-col items-end gap-2">
        {/* Zoom + Reset + My Location */}
        <div className="pointer-events-auto flex flex-col overflow-hidden rounded-xl border border-slate-700/60 bg-slate-900/90 shadow-xl backdrop-blur-md">
          <button
            type="button"
            onClick={zoomIn}
            className="p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="Zoom In"
          >
            <ZoomIn className="size-4" />
          </button>
          <button
            type="button"
            onClick={zoomOut}
            className="border-t border-slate-800 p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="Zoom Out"
          >
            <ZoomOut className="size-4" />
          </button>
          <button
            type="button"
            onClick={resetView}
            className="border-t border-slate-800 p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="Reset View"
          >
            <Compass className="size-4" />
          </button>
          <button
            type="button"
            onClick={myLocation}
            className="border-t border-slate-800 p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="My Location"
          >
            <LocateFixed className="size-4" />
          </button>
        </div>

        {/* Priority filter */}
        <div className="pointer-events-auto flex items-center gap-1 rounded-xl border border-slate-700/60 bg-slate-900/90 p-1 shadow-xl backdrop-blur-md">
          {(['all', 'critical', 'high', 'medium', 'low'] as const).map((p) => (
            <button
              key={p}
              type="button"
              onClick={() => setPriorityFilter(p)}
              className={cn(
                'rounded-lg px-2 py-1 text-[11px] font-medium capitalize transition-colors',
                priorityFilter === p ? 'bg-slate-800 text-white shadow-sm' : 'text-slate-400 hover:text-white'
              )}
            >
              {p}
            </button>
          ))}
        </div>
      </div>

      {/* ── Global style injection for Leaflet dark tile filter + custom tooltip ── */}
      <style>{`
        .map-tiles-dark {
          filter: brightness(0.78) saturate(0.65) hue-rotate(195deg);
        }
        .leaflet-tooltip-ops {
          background: rgba(15,23,42,0.95) !important;
          border: 1px solid rgba(51,65,85,0.8) !important;
          border-radius: 8px !important;
          color: #f8fafc !important;
          font-size: 11px !important;
          padding: 6px 10px !important;
          box-shadow: 0 4px 16px rgba(0,0,0,0.5) !important;
        }
        .leaflet-tooltip-ops::before { display:none !important; }
        .leaflet-attribution-flag { display:none !important; }
        .leaflet-control-attribution {
          background: rgba(15,23,42,0.75) !important;
          color: #64748b !important;
          font-size: 9px !important;
          border-radius: 6px 0 0 0 !important;
        }
        .leaflet-control-attribution a { color:#94a3b8 !important; }
        @keyframes crisis-pulse {
          0%,100% { box-shadow: 0 0 0 4px rgba(239,68,68,0.35); }
          50%      { box-shadow: 0 0 0 10px rgba(239,68,68,0.0); }
        }
      `}</style>
    </div>
  );
}
