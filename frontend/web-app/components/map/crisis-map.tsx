'use client';

import { useMemo, useState } from 'react';
import type { AssistanceRequest, CrisisEvent, Priority, Shelter, Warehouse } from '@/lib/ops/types';
import { SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';
import { cn } from '@/lib/utils';
import { PriorityBadge } from '@/components/shared/badges';
import {
  Compass, Flame, Home, MapPin, Package, Radio, ZoomIn, ZoomOut,
} from 'lucide-react';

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

// Sri Lanka coastline & Jaffna peninsula polygon in [lat, lng] decimal degrees
const SRI_LANKA_COAST: [number, number][] = [
  [9.82, 80.22], [9.76, 80.02], [9.65, 79.88], [9.52, 80.04], [9.40, 80.10],
  [9.25, 80.05], [9.00, 79.88], [8.85, 79.92], [8.55, 79.88], [8.22, 79.72],
  [7.98, 79.78], [7.62, 79.80], [7.22, 79.84], [6.93, 79.84], [6.58, 79.94],
  [6.22, 80.04], [6.04, 80.20], [5.92, 80.55], [6.02, 80.88], [6.15, 81.14],
  [6.36, 81.46], [6.68, 81.74], [7.02, 81.86], [7.42, 81.83], [7.72, 81.70],
  [8.12, 81.48], [8.58, 81.24], [8.92, 80.98], [9.28, 80.82], [9.54, 80.56],
  [9.72, 80.34],
];

const BOUNDS = {
  minLat: 5.75,
  maxLat: 9.95,
  minLng: 79.30,
  maxLng: 82.10,
};

const W = 800;
const H = 960;
const PAD = 36;

function project(lat: number, lng: number) {
  const sx = (W - PAD * 2) / (BOUNDS.maxLng - BOUNDS.minLng);
  const sy = (H - PAD * 2) / (BOUNDS.maxLat - BOUNDS.minLat);
  const s = Math.min(sx, sy);
  const ox = (W - (BOUNDS.maxLng - BOUNDS.minLng) * s) / 2;
  const oy = (H - (BOUNDS.maxLat - BOUNDS.minLat) * s) / 2;
  return {
    x: ox + (lng - BOUNDS.minLng) * s,
    y: H - (oy + (lat - BOUNDS.minLat) * s),
  };
}

function projectPct(lat: number, lng: number) {
  const { x, y } = project(lat, lng);
  return {
    xPct: (x / W) * 100,
    yPct: (y / H) * 100,
  };
}

const MAJOR_CITIES = ['Colombo', 'Gampaha', 'Kandy', 'Galle', 'Jaffna', 'Trincomalee', 'Batticaloa', 'Anuradhapura', 'Ratnapura', 'Badulla', 'Hambantota', 'Kurunegala'];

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
  const [showRequests, setShowRequests] = useState(true);
  const [showShelters, setShowShelters] = useState(true);
  const [showWarehouses, setShowWarehouses] = useState(true);
  const [showHeatmap, setShowHeatmap] = useState(false);
  const [priorityFilter, setPriorityFilter] = useState<Priority | 'all'>('all');
  const [zoomLevel, setZoomLevel] = useState(1);
  const [pan, setPan] = useState({ x: 0, y: 0 });
  const [hovered, setHovered] = useState<
    | { type: 'request'; data: AssistanceRequest; xPct: number; yPct: number }
    | { type: 'shelter'; data: Shelter; xPct: number; yPct: number }
    | { type: 'warehouse'; data: Warehouse; xPct: number; yPct: number }
    | null
  >(null);

  const islandPath = useMemo(() => {
    return (
      SRI_LANKA_COAST.map(([lat, lng], i) => {
        const { x, y } = project(lat, lng);
        return `${i === 0 ? 'M' : 'L'} ${x.toFixed(1)} ${y.toFixed(1)}`;
      }).join(' ') + ' Z'
    );
  }, []);

  const filteredRequests = useMemo(() => {
    if (!showRequests) return [];
    return requests.filter((r) => {
      if (!Number.isFinite(r.location?.lat) || !Number.isFinite(r.location?.lng)) return false;
      if (r.location.lat === 0 && r.location.lng === 0) return false;
      if (priorityFilter !== 'all' && r.priority !== priorityFilter) return false;
      return true;
    });
  }, [requests, showRequests, priorityFilter]);

  const validShelters = useMemo(
    () =>
      showShelters
        ? shelters.filter((s) => Number.isFinite(s.location?.lat) && Number.isFinite(s.location?.lng) && !(s.location.lat === 0 && s.location.lng === 0))
        : [],
    [shelters, showShelters]
  );

  const validWarehouses = useMemo(
    () =>
      showWarehouses
        ? warehouses.filter((w) => Number.isFinite(w.latitude) && Number.isFinite(w.longitude) && !(w.latitude === 0 && w.longitude === 0))
        : [],
    [warehouses, showWarehouses]
  );

  const selectedRequest = useMemo(
    () => requests.find((r) => r.id === selectedRequestId) ?? null,
    [requests, selectedRequestId]
  );

  return (
    <div
      className={cn(
        'relative flex h-full w-full flex-col overflow-hidden rounded-xl border border-border bg-[#0b1220] text-slate-100 shadow-inner select-none',
        className
      )}
    >
      {/* Top Floating Bar */}
      <div className="pointer-events-none absolute top-3 left-3 right-3 z-20 flex flex-wrap items-center justify-between gap-2">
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

      {/* Sri Lanka Interactive Map Canvas */}
      <div className="relative flex flex-1 items-center justify-center overflow-hidden bg-[radial-gradient(ellipse_at_center,_#0f2442_0%,_#091426_60%,_#050b16_100%)]">
        <div
          className="relative h-full w-full max-w-[760px] transition-transform duration-200 ease-out"
          style={{
            transform: `scale(${zoomLevel}) translate(${pan.x}px, ${pan.y}px)`,
            transformOrigin: 'center center',
          }}
        >
          <svg viewBox={`0 0 ${W} ${H}`} className="h-full w-full" preserveAspectRatio="xMidYMid meet">
            <defs>
              <pattern id="sl-grid" width="48" height="48" patternUnits="userSpaceOnUse">
                <path d="M 48 0 L 0 0 0 48" fill="none" stroke="#1e3a5f" strokeWidth="0.6" strokeOpacity="0.4" />
              </pattern>
              <linearGradient id="sl-land" x1="0%" y1="0%" x2="100%" y2="100%">
                <stop offset="0%" stopColor="#1b3358" />
                <stop offset="55%" stopColor="#142744" />
                <stop offset="100%" stopColor="#0f1e36" />
              </linearGradient>
              <filter id="sl-glow" x="-15%" y="-15%" width="130%" height="130%">
                <feDropShadow dx="0" dy="0" stdDeviation="8" floodColor="#38bdf8" floodOpacity="0.22" />
              </filter>
              <radialGradient id="sl-heat" cx="50%" cy="50%" r="50%">
                <stop offset="0%" stopColor="#ef4444" stopOpacity="0.5" />
                <stop offset="55%" stopColor="#f59e0b" stopOpacity="0.22" />
                <stop offset="100%" stopColor="#f59e0b" stopOpacity="0" />
              </radialGradient>
            </defs>

            <rect width={W} height={H} fill="url(#sl-grid)" />

            {/* Subtle Ocean Depth Ring around Sri Lanka */}
            <path
              d={islandPath}
              fill="none"
              stroke="#0ea5e9"
              strokeOpacity="0.12"
              strokeWidth="18"
              strokeLinejoin="round"
            />

            {/* Sri Lanka Landmass */}
            <path
              d={islandPath}
              fill="url(#sl-land)"
              stroke="#38bdf8"
              strokeOpacity="0.65"
              strokeWidth="2.5"
              strokeLinejoin="round"
              filter="url(#sl-glow)"
            />

            {/* Major Sri Lankan Cities / Districts */}
            {SRI_LANKA_DISTRICTS.filter((d) => MAJOR_CITIES.includes(d.name)).map((d) => {
              const { x, y } = project(d.lat, d.lng);
              return (
                <g key={d.name} transform={`translate(${x},${y})`} opacity="0.85">
                  <circle r="2.8" fill="#7dd3fc" opacity="0.85" />
                  <text
                    x="7"
                    y="3.5"
                    fontSize="11.5"
                    fontWeight="500"
                    fill="#cbd5e1"
                    fontFamily="ui-sans-serif, system-ui, sans-serif"
                  >
                    {d.name}
                  </text>
                </g>
              );
            })}

            {/* Heatmap Density */}
            {showHeatmap &&
              filteredRequests.map((req) => {
                const { x, y } = project(req.location.lat, req.location.lng);
                const r = req.priority === 'critical' ? 68 : req.priority === 'high' ? 48 : 34;
                return <circle key={`heat-${req.id}`} cx={x} cy={y} r={r} fill="url(#sl-heat)" />;
              })}
          </svg>

          {/* Interactive Markers Overlay */}
          <div className="pointer-events-none absolute inset-0">
            {validWarehouses.map((w) => {
              const { xPct, yPct } = projectPct(w.latitude, w.longitude);
              return (
                <button
                  key={`wh-${w.id}`}
                  type="button"
                  onMouseEnter={() => setHovered({ type: 'warehouse', data: w, xPct, yPct })}
                  onMouseLeave={() => setHovered(null)}
                  style={{ left: `${xPct}%`, top: `${yPct}%` }}
                  className="pointer-events-auto absolute -translate-x-1/2 -translate-y-1/2 rounded-md border border-emerald-400/70 bg-emerald-600/90 p-1 text-white shadow-md transition-transform hover:scale-125"
                  title={w.name}
                >
                  <Package className="size-3" />
                </button>
              );
            })}

            {validShelters.map((s) => {
              const { xPct, yPct } = projectPct(s.location.lat, s.location.lng);
              return (
                <button
                  key={`sh-${s.id}`}
                  type="button"
                  onClick={() => onSelectShelter?.(s.id)}
                  onMouseEnter={() => setHovered({ type: 'shelter', data: s, xPct, yPct })}
                  onMouseLeave={() => setHovered(null)}
                  style={{ left: `${xPct}%`, top: `${yPct}%` }}
                  className="pointer-events-auto absolute -translate-x-1/2 -translate-y-1/2 rounded-full border border-blue-300/70 bg-blue-600/90 p-1 text-white shadow-md transition-transform hover:scale-125"
                  title={s.name}
                >
                  <Home className="size-3" />
                </button>
              );
            })}

            {filteredRequests.map((req) => {
              const { xPct, yPct } = projectPct(req.location.lat, req.location.lng);
              const isSelected = selectedRequestId === req.id;
              const dotColor =
                req.priority === 'critical'
                  ? 'bg-red-500 ring-red-400/50'
                  : req.priority === 'high'
                  ? 'bg-orange-500 ring-orange-400/50'
                  : req.priority === 'medium'
                  ? 'bg-amber-400 ring-amber-300/50'
                  : 'bg-emerald-500 ring-emerald-400/50';
              return (
                <button
                  key={`req-${req.id}`}
                  type="button"
                  onClick={() => onSelectRequest(req.id)}
                  onMouseEnter={() => setHovered({ type: 'request', data: req, xPct, yPct })}
                  onMouseLeave={() => setHovered(null)}
                  style={{ left: `${xPct}%`, top: `${yPct}%` }}
                  className={cn(
                    'pointer-events-auto absolute -translate-x-1/2 -translate-y-1/2 rounded-full border-2 border-white shadow-lg transition-all',
                    dotColor,
                    isSelected ? 'z-20 size-5 ring-4 scale-125' : 'z-10 size-3.5 hover:scale-125'
                  )}
                  title={req.referenceNumber}
                />
              );
            })}
          </div>
        </div>
      </div>

      {/* Hover Tooltip */}
      {hovered && (
        <div
          className="pointer-events-none absolute z-30 w-60 rounded-xl border border-slate-700 bg-slate-900/95 p-3 text-xs shadow-2xl backdrop-blur-md"
          style={{
            left: `${Math.min(Math.max(hovered.xPct, 18), 72)}%`,
            top: `${Math.max(hovered.yPct - 10, 12)}%`,
            transform: 'translate(-50%, -100%)',
          }}
        >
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

      {/* Selected Incident Card */}
      {selectedRequest && (
        <div className="absolute bottom-4 left-4 right-4 z-30 rounded-xl border border-slate-700/80 bg-slate-900/95 p-4 shadow-2xl backdrop-blur-md md:right-auto md:w-96">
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
              <MapPin className="size-3.5 text-slate-400" />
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

      {/* Bottom Left Map Legend */}
      {!selectedRequest && (
        <div className="pointer-events-none absolute bottom-4 left-4 z-20 hidden items-center gap-3 rounded-xl border border-slate-700/60 bg-slate-900/85 px-3 py-2 text-[11px] text-slate-300 shadow-lg backdrop-blur-md sm:flex">
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-red-500" /> Critical</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-orange-500" /> High</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-amber-400" /> Medium</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-full bg-blue-500" /> Shelter</span>
          <span className="flex items-center gap-1.5"><span className="size-2.5 rounded-sm bg-emerald-500" /> Warehouse</span>
        </div>
      )}

      {/* Bottom Right Controls */}
      <div className="pointer-events-none absolute bottom-4 right-4 z-20 flex flex-col items-end gap-2">
        <div className="pointer-events-auto flex flex-col overflow-hidden rounded-xl border border-slate-700/60 bg-slate-900/90 shadow-xl backdrop-blur-md">
          <button
            type="button"
            onClick={() => setZoomLevel((z) => Math.min(2.5, z + 0.25))}
            className="p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="Zoom In"
          >
            <ZoomIn className="size-4" />
          </button>
          <button
            type="button"
            onClick={() => setZoomLevel((z) => Math.max(0.75, z - 0.25))}
            className="border-t border-slate-800 p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="Zoom Out"
          >
            <ZoomOut className="size-4" />
          </button>
          <button
            type="button"
            onClick={() => {
              setZoomLevel(1);
              setPan({ x: 0, y: 0 });
            }}
            className="border-t border-slate-800 p-2 text-slate-300 transition-colors hover:bg-slate-800 hover:text-white"
            title="Reset View"
          >
            <Compass className="size-4" />
          </button>
        </div>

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
    </div>
  );
}
