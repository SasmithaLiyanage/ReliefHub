'use client';

import { useState, useMemo } from 'react';
import { AssistanceRequest, Shelter, ResourceDepot, CrisisEvent, Priority, RequestCategory } from '@/types';
import { cn } from '@/lib/utils';
import { PriorityBadge, CategoryIcon } from '@/components/shared/badges';
import {
  Layers, Flame, Home, Package, AlertTriangle, Eye, ZoomIn, ZoomOut, Maximize2,
  Filter, MapPin, Radio, Compass, Navigation, Info, Check, ShieldAlert
} from 'lucide-react';
import { Button } from '@/components/ui/button';

interface CrisisMapProps {
  crisisEvent?: CrisisEvent;
  requests: AssistanceRequest[];
  shelters: Shelter[];
  depots?: ResourceDepot[];
  selectedRequestId?: string | null;
  onSelectRequest: (id: string | null) => void;
  selectedShelterId?: string | null;
  onSelectShelter?: (id: string | null) => void;
  className?: string;
}

export function CrisisMap({
  crisisEvent,
  requests,
  shelters,
  depots = [],
  selectedRequestId,
  onSelectRequest,
  selectedShelterId,
  onSelectShelter,
  className,
}: CrisisMapProps) {
  // Layer visibility state
  const [showRequests, setShowRequests] = useState(true);
  const [showShelters, setShowShelters] = useState(true);
  const [showDepots, setShowDepots] = useState(true);
  const [showHazards, setShowHazards] = useState(true);
  const [showHeatmap, setShowHeatmap] = useState(false);
  const [priorityFilter, setPriorityFilter] = useState<Priority | 'all'>('all');
  const [mapTheme, setMapTheme] = useState<'tactical' | 'satellite' | 'light'>('tactical');

  // Zoom / Pan state for vector simulation
  const [zoomLevel, setZoomLevel] = useState(1);
  const [pan, setPan] = useState({ x: 0, y: 0 });
  const [hoveredItem, setHoveredItem] = useState<
    | { type: 'request'; data: AssistanceRequest; x: number; y: number }
    | { type: 'shelter'; data: Shelter; x: number; y: number }
    | null
  >(null);

  // Sri Lanka Geographic Bounds for normalized projection:
  // Lat: 5.9 to 9.9 N, Lng: 79.5 to 81.9 E
  const bounds = {
    minLat: 6.4,
    maxLat: 7.6,
    minLng: 79.6,
    maxLng: 80.8,
  };

  const projectToCoords = (lat: number, lng: number) => {
    // Normalizes lat/lng into percentage (0-100) inside map view
    const x = ((lng - bounds.minLng) / (bounds.maxLng - bounds.minLng)) * 100;
    // Invert Y because lat goes from south (low) to north (high)
    const y = 100 - ((lat - bounds.minLat) / (bounds.maxLat - bounds.minLat)) * 100;
    return {
      x: Math.max(8, Math.min(92, x)),
      y: Math.max(8, Math.min(92, y)),
    };
  };

  const filteredRequests = useMemo(() => {
    return requests.filter((r) => {
      if (!showRequests) return false;
      if (priorityFilter !== 'all' && r.priority !== priorityFilter) return false;
      return true;
    });
  }, [requests, showRequests, priorityFilter]);

  const selectedRequest = useMemo(
    () => requests.find((r) => r.id === selectedRequestId),
    [requests, selectedRequestId]
  );

  return (
    <div
      className={cn(
        'relative flex h-full w-full flex-col overflow-hidden rounded-xl border border-border bg-slate-950 text-slate-100 shadow-inner select-none',
        className
      )}
    >
      {/* ── Top Floating Overlay Bar ── */}
      <div className="absolute top-3 left-3 right-3 z-20 flex flex-wrap items-center justify-between gap-2 pointer-events-none">
        {/* Left: Crisis badge & Active Counts */}
        <div className="flex items-center gap-2 rounded-xl bg-slate-900/90 px-3 py-1.5 backdrop-blur-md border border-slate-700/60 shadow-lg pointer-events-auto">
          <span className="relative flex size-2.5">
            <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-red-400 opacity-75"></span>
            <span className="relative inline-flex size-2.5 rounded-full bg-red-500"></span>
          </span>
          <span className="text-xs font-semibold tracking-wide text-white">
            {crisisEvent ? crisisEvent.name : 'Western Province Floods 2026'}
          </span>
          <span className="text-[11px] text-slate-400">|</span>
          <span className="text-[11px] font-mono text-amber-400">
            {filteredRequests.length} Incidents
          </span>
        </div>

        {/* Right: Layer Toggles & Mode */}
        <div className="flex items-center gap-1.5 rounded-xl bg-slate-900/90 p-1.5 backdrop-blur-md border border-slate-700/60 shadow-lg pointer-events-auto">
          <button
            onClick={() => setShowRequests(!showRequests)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-medium transition-all',
              showRequests
                ? 'bg-red-500/20 text-red-300 border border-red-500/40'
                : 'text-slate-400 hover:text-white'
            )}
            title="Toggle Emergency Requests"
          >
            <Flame className="size-3.5 text-red-400" />
            <span>Requests</span>
          </button>

          <button
            onClick={() => setShowShelters(!showShelters)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-medium transition-all',
              showShelters
                ? 'bg-blue-500/20 text-blue-300 border border-blue-500/40'
                : 'text-slate-400 hover:text-white'
            )}
            title="Toggle Shelters"
          >
            <Home className="size-3.5 text-blue-400" />
            <span>Shelters</span>
          </button>

          <button
            onClick={() => setShowHazards(!showHazards)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2.5 py-1 text-xs font-medium transition-all',
              showHazards
                ? 'bg-amber-500/20 text-amber-300 border border-amber-500/40'
                : 'text-slate-400 hover:text-white'
            )}
            title="Toggle Inundation & Hazard Zones"
          >
            <AlertTriangle className="size-3.5 text-amber-400" />
            <span>Flood Zones</span>
          </button>

          <button
            onClick={() => setShowHeatmap(!showHeatmap)}
            className={cn(
              'flex items-center gap-1 rounded-lg px-2 py-1 text-xs font-medium transition-all',
              showHeatmap
                ? 'bg-violet-500/20 text-violet-300 border border-violet-500/40'
                : 'text-slate-400 hover:text-white'
            )}
            title="Toggle Heatmap Density"
          >
            <Radio className="size-3.5 text-violet-400" />
            <span>Heat</span>
          </button>
        </div>
      </div>

      {/* ── Interactive Map Canvas ── */}
      <div
        className={cn(
          'relative flex-1 w-full h-full cursor-grab active:cursor-grabbing overflow-hidden transition-colors duration-500',
          mapTheme === 'tactical'
            ? 'bg-[#0b0f19]'
            : mapTheme === 'satellite'
            ? 'bg-[#0f1712]'
            : 'bg-[#e2e8f0]'
        )}
        style={{
          transform: `scale(${zoomLevel}) translate(${pan.x}px, ${pan.y}px)`,
          transformOrigin: 'center center',
          transition: 'transform 0.2s ease-out',
        }}
      >
        {/* SVG Tactical Grid and Sri Lanka Landmass Contour */}
        <svg
          className="absolute inset-0 h-full w-full pointer-events-none opacity-40"
          xmlns="http://www.w3.org/2000/svg"
        >
          <defs>
            <pattern
              id="grid-pattern"
              width="40"
              height="40"
              patternUnits="userSpaceOnUse"
            >
              <path
                d="M 40 0 L 0 0 0 40"
                fill="none"
                stroke="#1e293b"
                strokeWidth="0.8"
              />
            </pattern>
            {/* Heat glow filter */}
            <radialGradient id="heat-glow" cx="50%" cy="50%" r="50%">
              <stop offset="0%" stopColor="#ef4444" stopOpacity="0.5" />
              <stop offset="50%" stopColor="#f59e0b" stopOpacity="0.25" />
              <stop offset="100%" stopColor="#f59e0b" stopOpacity="0" />
            </radialGradient>
          </defs>

          <rect width="100%" height="100%" fill="url(#grid-pattern)" />

          {/* Simulated Coastline of Western Province Sri Lanka */}
          <path
            d="M 120 0 Q 150 180, 180 320 T 260 550 Q 320 750, 390 900"
            fill="none"
            stroke="#334155"
            strokeWidth="3"
            strokeDasharray="6 4"
          />

          {/* Kelani River simulation winding across Western Province */}
          <path
            d="M 180 320 Q 280 340, 360 300 T 520 290 Q 650 330, 800 310"
            fill="none"
            stroke="#1d4ed8"
            strokeWidth="4"
            opacity="0.6"
          />
        </svg>

        {/* Hazard/Flood Zones Overlays */}
        {showHazards && (
          <div className="absolute inset-0 pointer-events-none">
            {/* Kelani River basin high flood zone */}
            <div
              className="absolute rounded-full border-2 border-red-500/50 bg-red-600/15 animate-pulse"
              style={{
                left: '26%',
                top: '32%',
                width: '180px',
                height: '140px',
                transform: 'translate(-50%, -50%)',
              }}
            >
              <span className="absolute top-2 left-4 text-[10px] font-mono font-semibold tracking-wider text-red-300 uppercase">
                Zone A: Severe Inundation
              </span>
            </div>

            {/* Kaduwela / Biyagama spillway risk */}
            <div
              className="absolute rounded-full border border-amber-500/40 bg-amber-500/10"
              style={{
                left: '42%',
                top: '44%',
                width: '140px',
                height: '110px',
                transform: 'translate(-50%, -50%)',
              }}
            >
              <span className="absolute bottom-2 right-4 text-[9px] font-mono text-amber-300">
                Zone B: High Risk (Spillway)
              </span>
            </div>
          </div>
        )}

        {/* Heatmap Layer */}
        {showHeatmap && (
          <div className="absolute inset-0 pointer-events-none">
            {filteredRequests.map((req) => {
              const coords = projectToCoords(req.location.lat, req.location.lng);
              const size = req.priority === 'critical' ? 180 : req.priority === 'high' ? 140 : 100;
              return (
                <div
                  key={`heat-${req.id}`}
                  className="absolute rounded-full pointer-events-none blur-2xl"
                  style={{
                    left: `${coords.x}%`,
                    top: `${coords.y}%`,
                    width: `${size}px`,
                    height: `${size}px`,
                    transform: 'translate(-50%, -50%)',
                    background:
                      req.priority === 'critical'
                        ? 'radial-gradient(circle, rgba(239,68,68,0.5) 0%, rgba(249,115,22,0.2) 60%, transparent 100%)'
                        : 'radial-gradient(circle, rgba(245,158,11,0.4) 0%, rgba(59,130,246,0.1) 70%, transparent 100%)',
                  }}
                />
              );
            })}
          </div>
        )}

        {/* ── Shelter Markers ── */}
        {showShelters &&
          shelters.map((shelter) => {
            const coords = projectToCoords(shelter.location.lat, shelter.location.lng);
            const isSelected = selectedShelterId === shelter.id;
            const occupancyPct = Math.round(
              (shelter.currentOccupancy / shelter.totalCapacity) * 100
            );

            return (
              <div
                key={shelter.id}
                onClick={(e) => {
                  e.stopPropagation();
                  onSelectShelter?.(isSelected ? null : shelter.id);
                }}
                onMouseEnter={() =>
                  setHoveredItem({
                    type: 'shelter',
                    data: shelter,
                    x: coords.x,
                    y: coords.y,
                  })
                }
                onMouseLeave={() => setHoveredItem(null)}
                className="absolute z-10 -translate-x-1/2 -translate-y-1/2 cursor-pointer transition-transform hover:scale-110"
                style={{ left: `${coords.x}%`, top: `${coords.y}%` }}
              >
                <div
                  className={cn(
                    'relative flex items-center justify-center rounded-xl p-1.5 shadow-lg backdrop-blur-md transition-all',
                    isSelected
                      ? 'bg-blue-600 text-white ring-4 ring-blue-400/50 scale-110'
                      : 'bg-slate-900/90 text-blue-400 border border-blue-500/40 hover:bg-blue-950'
                  )}
                >
                  <Home className="size-4" />
                  <span className="ml-1 text-[10px] font-bold font-mono">
                    {occupancyPct}%
                  </span>
                </div>
              </div>
            );
          })}

        {/* ── Request Markers ── */}
        {filteredRequests.map((req) => {
          const coords = projectToCoords(req.location.lat, req.location.lng);
          const isSelected = selectedRequestId === req.id;
          const isCritical = req.priority === 'critical';
          const isHigh = req.priority === 'high';

          const markerBg = isCritical
            ? 'bg-red-500'
            : isHigh
            ? 'bg-orange-500'
            : req.priority === 'medium'
            ? 'bg-amber-400 text-slate-900'
            : 'bg-emerald-500';

          return (
            <div
              key={req.id}
              onClick={(e) => {
                e.stopPropagation();
                onSelectRequest(isSelected ? null : req.id);
              }}
              onMouseEnter={() =>
                setHoveredItem({
                  type: 'request',
                  data: req,
                  x: coords.x,
                  y: coords.y,
                })
              }
              onMouseLeave={() => setHoveredItem(null)}
              className={cn(
                'absolute -translate-x-1/2 -translate-y-1/2 cursor-pointer transition-transform duration-200',
                isSelected ? 'z-30 scale-125' : 'z-10 hover:scale-115'
              )}
              style={{ left: `${coords.x}%`, top: `${coords.y}%` }}
            >
              {/* Radar pulse for critical incidents */}
              {isCritical && (
                <span className="absolute -inset-2.5 animate-ping rounded-full bg-red-500/40 duration-1000" />
              )}

              {/* Pin body */}
              <div
                className={cn(
                  'flex items-center gap-1 rounded-full px-2 py-1 text-white shadow-xl backdrop-blur-md transition-all border',
                  markerBg,
                  isSelected
                    ? 'ring-4 ring-white/60 border-white shadow-red-500/50'
                    : 'border-white/30'
                )}
              >
                <CategoryIcon category={req.category} />
                <span className="text-[10px] font-bold font-mono uppercase">
                  {req.category.slice(0, 3)}
                </span>
              </div>
            </div>
          );
        })}
      </div>

      {/* ── Marker Hover Tooltip Popover ── */}
      {hoveredItem && !selectedRequest && (
        <div
          className="absolute z-40 -translate-x-1/2 -translate-y-full mb-3 pointer-events-none rounded-xl border border-slate-700 bg-slate-900/95 p-3 text-xs shadow-2xl backdrop-blur-md w-60"
          style={{
            left: `${hoveredItem.x}%`,
            top: `${hoveredItem.y}%`,
          }}
        >
          {hoveredItem.type === 'request' ? (
            <div>
              <div className="flex items-center justify-between gap-1 mb-1.5">
                <PriorityBadge priority={hoveredItem.data.priority} size="sm" />
                <span className="text-[10px] font-mono text-slate-400">
                  {hoveredItem.data.referenceNumber || `#${hoveredItem.data.id.slice(0, 8).toUpperCase()}`}
                </span>
              </div>
              <p className="font-semibold text-slate-100 truncate">
                {hoveredItem.data.citizenName}
              </p>
              <p className="text-[11px] text-slate-300 line-clamp-2 mt-0.5">
                {hoveredItem.data.description}
              </p>
              <div className="mt-2 flex items-center justify-between text-[10px] text-slate-400 border-t border-slate-800 pt-1.5">
                <span>{hoveredItem.data.location.district}</span>
                <span className="text-violet-400 font-medium">
                  AI: {hoveredItem.data.aiRecommendation?.confidence ? `${Math.round(hoveredItem.data.aiRecommendation.confidence * 100)}%` : '88%'}
                </span>
              </div>
            </div>
          ) : (
            <div>
              <div className="flex items-center justify-between mb-1">
                <span className="font-semibold text-blue-400">Shelter</span>
                <span className="text-[10px] text-slate-400">
                  {hoveredItem.data.currentOccupancy}/{hoveredItem.data.totalCapacity}
                </span>
              </div>
              <p className="font-bold text-slate-100">{hoveredItem.data.name}</p>
              <p className="text-[11px] text-slate-400 mt-0.5">
                {hoveredItem.data.location.address}
              </p>
            </div>
          )}
        </div>
      )}

      {/* ── Active Incident Info Popup (When selected) ── */}
      {selectedRequest && (
        <div className="absolute bottom-4 left-4 right-4 md:right-auto md:w-96 z-30 rounded-xl border border-slate-700/80 bg-slate-900/95 p-4 shadow-2xl backdrop-blur-md animate-in fade-in slide-in-from-bottom-3">
          <div className="flex items-start justify-between gap-2">
            <div>
              <div className="flex items-center gap-2 mb-1">
                <PriorityBadge priority={selectedRequest.priority} />
                <span className="font-mono text-xs text-slate-400">
                  {selectedRequest.referenceNumber || `#${selectedRequest.id.slice(0, 8).toUpperCase()}`}
                </span>
              </div>
              <h4 className="font-bold text-slate-100 text-sm">
                {selectedRequest.citizenName} ({selectedRequest.householdSize} members)
              </h4>
            </div>
            <button
              onClick={() => onSelectRequest(null)}
              className="text-slate-400 hover:text-white rounded-lg p-1 hover:bg-slate-800"
            >
              ✕
            </button>
          </div>

          <p className="text-xs text-slate-300 mt-2 line-clamp-2">
            {selectedRequest.description}
          </p>

          <div className="mt-3 flex items-center justify-between text-xs border-t border-slate-800 pt-2.5">
            <div className="flex items-center gap-1.5 text-slate-400">
              <MapPin className="size-3.5 text-slate-400" />
              <span>{selectedRequest.location.address || selectedRequest.location.district}</span>
            </div>
            <div className="flex items-center gap-1 text-violet-400 font-medium">
              <span>AI Confidence</span>
              <span className="font-mono font-bold">
                {selectedRequest.aiRecommendation?.confidence ?? selectedRequest.urgencyScore}%
              </span>
            </div>
          </div>
        </div>
      )}

      {/* ── Bottom Right Map Controls & Legend ── */}
      <div className="absolute bottom-4 right-4 z-20 flex flex-col items-end gap-2 pointer-events-none">
        {/* Zoom & Reset Buttons */}
        <div className="flex flex-col rounded-xl bg-slate-900/90 border border-slate-700/60 shadow-xl backdrop-blur-md overflow-hidden pointer-events-auto">
          <button
            onClick={() => setZoomLevel((z) => Math.min(2.5, z + 0.25))}
            className="p-2 text-slate-300 hover:bg-slate-800 hover:text-white transition-colors"
            title="Zoom In"
          >
            <ZoomIn className="size-4" />
          </button>
          <button
            onClick={() => setZoomLevel((z) => Math.max(0.75, z - 0.25))}
            className="p-2 text-slate-300 hover:bg-slate-800 hover:text-white transition-colors border-t border-slate-800"
            title="Zoom Out"
          >
            <ZoomOut className="size-4" />
          </button>
          <button
            onClick={() => {
              setZoomLevel(1);
              setPan({ x: 0, y: 0 });
            }}
            className="p-2 text-slate-300 hover:bg-slate-800 hover:text-white transition-colors border-t border-slate-800"
            title="Reset View"
          >
            <Compass className="size-4" />
          </button>
        </div>

        {/* Priority Filter Chips */}
        <div className="flex items-center gap-1 rounded-xl bg-slate-900/90 p-1 border border-slate-700/60 shadow-xl backdrop-blur-md pointer-events-auto">
          {(['all', 'critical', 'high', 'medium', 'low'] as const).map((p) => (
            <button
              key={p}
              onClick={() => setPriorityFilter(p)}
              className={cn(
                'rounded-lg px-2 py-1 text-[11px] font-medium capitalize transition-colors',
                priorityFilter === p
                  ? 'bg-slate-800 text-white shadow-sm'
                  : 'text-slate-400 hover:text-white'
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
