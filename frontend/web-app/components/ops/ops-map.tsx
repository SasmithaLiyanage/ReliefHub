'use client';

// Plots real coordinates returned by the API (requests, shelters, warehouses).
// Bounds are fitted to the data; nothing is drawn that is not in the response.

import * as React from 'react';
import { cn } from '@/lib/utils';

export type MapPoint = {
  id: string;
  lat: number;
  lng: number;
  kind: 'request' | 'shelter' | 'warehouse';
  label: string;
  /** request priority or shelter status; drives colour */
  tone?: string;
};

const colors: Record<string, string> = {
  critical: '#E52020',
  high: '#E2620E',
  medium: '#D69E2E',
  low: '#2F855A',
  shelter: '#2563EB',
  warehouse: '#22234A',
};

export function OpsMap({
  points,
  selectedId,
  onSelect,
  className,
}: {
  points: MapPoint[];
  selectedId?: string | null;
  onSelect?: (p: MapPoint) => void;
  className?: string;
}) {
  const valid = points.filter((p) => Number.isFinite(p.lat) && Number.isFinite(p.lng) && !(p.lat === 0 && p.lng === 0));
  const [layers, setLayers] = React.useState({ request: true, shelter: true, warehouse: true });
  const [hover, setHover] = React.useState<MapPoint | null>(null);

  const W = 1000;
  const H = 640;
  const pad = 40;
  const bounds = React.useMemo(() => {
    if (!valid.length) return null;
    let minLat = Math.min(...valid.map((p) => p.lat));
    let maxLat = Math.max(...valid.map((p) => p.lat));
    let minLng = Math.min(...valid.map((p) => p.lng));
    let maxLng = Math.max(...valid.map((p) => p.lng));
    const spanLat = Math.max(maxLat - minLat, 0.05);
    const spanLng = Math.max(maxLng - minLng, 0.05);
    const cLat = (minLat + maxLat) / 2;
    const cLng = (minLng + maxLng) / 2;
    minLat = cLat - spanLat / 2;
    maxLat = cLat + spanLat / 2;
    minLng = cLng - spanLng / 2;
    maxLng = cLng + spanLng / 2;
    return { minLat, maxLat, minLng, maxLng };
  }, [valid]);

  const project = (p: MapPoint) => {
    const b = bounds!;
    const sx = (W - pad * 2) / (b.maxLng - b.minLng);
    const sy = (H - pad * 2) / (b.maxLat - b.minLat);
    const s = Math.min(sx, sy);
    const ox = (W - (b.maxLng - b.minLng) * s) / 2;
    const oy = (H - (b.maxLat - b.minLat) * s) / 2;
    return { x: ox + (p.lng - b.minLng) * s, y: H - (oy + (p.lat - b.minLat) * s) };
  };

  const shown = valid.filter((p) => layers[p.kind]);
  const counts = {
    request: valid.filter((p) => p.kind === 'request').length,
    shelter: valid.filter((p) => p.kind === 'shelter').length,
    warehouse: valid.filter((p) => p.kind === 'warehouse').length,
  };

  return (
    <div className={cn('relative overflow-hidden rounded-xl border border-border bg-[#F3F5FA] dark:bg-[#15162E]', className)}>
      <div className="absolute left-3 top-3 z-10 flex flex-wrap gap-1.5">
        {(['request', 'shelter', 'warehouse'] as const).map((k) => (
          <button
            key={k}
            type="button"
            onClick={() => setLayers((l) => ({ ...l, [k]: !l[k] }))}
            aria-pressed={layers[k]}
            className={cn(
              'rounded-full border px-2.5 py-1 text-[11px] font-medium shadow-sm transition-colors',
              layers[k] ? 'border-[var(--navy)] bg-[var(--navy)] text-white' : 'border-border bg-card text-muted-foreground',
            )}
          >
            {k === 'request' ? 'Requests' : k === 'shelter' ? 'Shelters' : 'Warehouses'} · {counts[k]}
          </button>
        ))}
      </div>
      {!bounds ? (
        <div className="flex h-full min-h-64 items-center justify-center p-6 text-center text-xs text-muted-foreground">
          No geolocated requests, shelters or warehouses for this scope.
        </div>
      ) : (
        <svg viewBox={`0 0 ${W} ${H}`} className="h-full w-full" role="img" aria-label="Operations map of requests, shelters and warehouses">
          <defs>
            <pattern id="ops-grid" width="40" height="40" patternUnits="userSpaceOnUse">
              <path d="M 40 0 L 0 0 0 40" fill="none" stroke="currentColor" strokeOpacity="0.06" />
            </pattern>
          </defs>
          <rect width={W} height={H} fill="url(#ops-grid)" className="text-[var(--navy)] dark:text-white" />
          {shown.map((p) => {
            const { x, y } = project(p);
            const sel = p.id === selectedId;
            const fill = p.kind === 'request' ? colors[p.tone ?? 'medium'] ?? colors.medium : colors[p.kind];
            const r = sel ? 11 : 7;
            return (
              <g
                key={`${p.kind}-${p.id}`}
                transform={`translate(${x},${y})`}
                className="cursor-pointer"
                onClick={() => onSelect?.(p)}
                onMouseEnter={() => setHover(p)}
                onMouseLeave={() => setHover(null)}
              >
                {sel && <circle r={20} fill={fill} opacity={0.18} />}
                {p.kind === 'request' ? (
                  <circle r={r} fill={fill} stroke="white" strokeWidth={2} />
                ) : p.kind === 'shelter' ? (
                  <rect x={-r} y={-r} width={r * 2} height={r * 2} rx={3} fill={fill} stroke="white" strokeWidth={2} />
                ) : (
                  <path d={`M 0 ${-r - 2} L ${r + 2} ${r} L ${-r - 2} ${r} Z`} fill={fill} stroke="white" strokeWidth={2} />
                )}
              </g>
            );
          })}
          {hover && (() => {
            const { x, y } = project(hover);
            const tx = Math.min(Math.max(x + 12, 8), W - 268);
            const ty = Math.max(y - 40, 8);
            return (
              <g pointerEvents="none">
                <rect x={tx} y={ty} width={260} height={30} rx={6} fill="#22234A" opacity={0.94} />
                <text x={tx + 10} y={ty + 19} fill="white" fontSize={13}>
                  {hover.label.length > 38 ? hover.label.slice(0, 37) + '…' : hover.label}
                </text>
              </g>
            );
          })()}
        </svg>
      )}
      <div className="absolute bottom-2 right-3 flex items-center gap-3 rounded-md bg-card/90 px-2 py-1 text-[10px] text-muted-foreground shadow-sm">
        {(['critical', 'high', 'medium', 'low'] as const).map((k) => (
          <span key={k} className="flex items-center gap-1">
            <span className="size-2 rounded-full" style={{ background: colors[k] }} />
            {k}
          </span>
        ))}
        <span className="flex items-center gap-1">
          <span className="size-2 rounded-sm" style={{ background: colors.shelter }} />
          shelter
        </span>
        <span className="flex items-center gap-1">
          <span className="size-0 border-x-[4px] border-b-[7px] border-x-transparent" style={{ borderBottomColor: colors.warehouse }} />
          warehouse
        </span>
      </div>
    </div>
  );
}
