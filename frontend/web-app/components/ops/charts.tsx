'use client';

// Thin wrappers around recharts using the validated --viz-* palette.
// Series colours are assigned in fixed order; values come straight from API responses.

import * as React from 'react';
import {
  Bar,
  BarChart,
  CartesianGrid,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
  Area,
  ComposedChart,
} from 'recharts';

export const VIZ = ['var(--viz-1)', 'var(--viz-2)', 'var(--viz-3)', 'var(--viz-4)'];

const axis = { fontSize: 11, fill: 'var(--muted-foreground)' };

function TooltipBox({ active, payload, label, fmt }: { active?: boolean; payload?: { name?: string; value?: number; color?: string }[]; label?: string; fmt?: (v: number) => string }) {
  if (!active || !payload?.length) return null;
  return (
    <div className="rounded-lg border border-border bg-popover px-2.5 py-1.5 text-xs shadow-md">
      <p className="mb-0.5 font-medium text-foreground">{label}</p>
      {payload.filter((p) => typeof p.value === 'number').map((p, i) => (
        <p key={i} className="flex items-center gap-1.5 text-muted-foreground">
          <span className="size-2 rounded-full" style={{ background: p.color }} />
          {p.name}: <span className="font-medium tabular-nums text-foreground">{fmt ? fmt(Number(p.value)) : Number(p.value).toLocaleString()}</span>
        </p>
      ))}
    </div>
  );
}

export function Legend({ items }: { items: { label: string; color: string }[] }) {
  return (
    <div className="flex flex-wrap items-center gap-3 text-[11px] text-muted-foreground">
      {items.map((i) => (
        <span key={i.label} className="flex items-center gap-1.5">
          <span className="h-0.5 w-3 rounded-full" style={{ background: i.color, height: 3 }} />
          {i.label}
        </span>
      ))}
    </div>
  );
}

/** Single-series horizontal or vertical bars (category → value). */
export function SimpleBars({
  data,
  x,
  y,
  name,
  height = 240,
  horizontal,
  fmt,
  color = VIZ[0],
}: {
  data: object[];
  x: string;
  y: string;
  name: string;
  height?: number;
  horizontal?: boolean;
  fmt?: (v: number) => string;
  color?: string;
}) {
  return (
    <div style={{ height }} role="img" aria-label={`${name} bar chart`}>
      <ResponsiveContainer width="100%" height="100%">
        <BarChart data={data} layout={horizontal ? 'vertical' : 'horizontal'} margin={{ top: 4, right: 12, bottom: 0, left: horizontal ? 8 : -12 }} barCategoryGap={horizontal ? 6 : '25%'}>
          <CartesianGrid stroke="var(--viz-grid)" vertical={!!horizontal} horizontal={!horizontal} />
          {horizontal ? (
            <>
              <XAxis type="number" tick={axis} axisLine={false} tickLine={false} tickFormatter={fmt} />
              <YAxis type="category" dataKey={x} tick={axis} axisLine={false} tickLine={false} width={96} />
            </>
          ) : (
            <>
              <XAxis dataKey={x} tick={axis} axisLine={false} tickLine={false} interval={0} />
              <YAxis tick={axis} axisLine={false} tickLine={false} tickFormatter={fmt} allowDecimals={false} />
            </>
          )}
          <Tooltip cursor={{ fill: 'var(--muted)', opacity: 0.5 }} content={<TooltipBox fmt={fmt} />} />
          <Bar isAnimationActive={false} dataKey={y} name={name} fill={color} radius={horizontal ? [0, 4, 4, 0] : [4, 4, 0, 0]} maxBarSize={28} />
        </BarChart>
      </ResponsiveContainer>
    </div>
  );
}

/** Multi-series line chart over a shared x axis (one y scale). */
export function Lines({
  data,
  x,
  series,
  height = 260,
  fmt,
}: {
  data: object[];
  x: string;
  series: { key: string; label: string }[];
  height?: number;
  fmt?: (v: number) => string;
}) {
  return (
    <div className="space-y-2">
      {series.length > 1 && <Legend items={series.map((s, i) => ({ label: s.label, color: VIZ[i] }))} />}
      <div style={{ height }} role="img" aria-label={`${series.map((s) => s.label).join(', ')} line chart`}>
        <ResponsiveContainer width="100%" height="100%">
          <LineChart data={data} margin={{ top: 6, right: 12, bottom: 0, left: -12 }}>
            <CartesianGrid stroke="var(--viz-grid)" vertical={false} />
            <XAxis dataKey={x} tick={axis} axisLine={false} tickLine={false} minTickGap={24} />
            <YAxis tick={axis} axisLine={false} tickLine={false} tickFormatter={fmt} allowDecimals={false} />
            <Tooltip cursor={{ stroke: 'var(--muted-foreground)', strokeDasharray: '3 3' }} content={<TooltipBox fmt={fmt} />} />
            {series.map((s, i) => (
              <Line isAnimationActive={false} key={s.key} type="monotone" dataKey={s.key} name={s.label} stroke={VIZ[i]} strokeWidth={2} dot={false} activeDot={{ r: 4, strokeWidth: 2, stroke: 'var(--card)' }} />
            ))}
          </LineChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}

/** Forecast line with its confidence band, plus actuals where known. */
export function ForecastChart({ data, height = 260 }: { data: { date: string; predicted: number; actual?: number | null; band: [number, number] }[]; height?: number }) {
  return (
    <div className="space-y-2">
      <Legend
        items={[
          { label: 'Predicted', color: VIZ[0] },
          { label: 'Actual', color: VIZ[1] },
          { label: 'Confidence band', color: 'color-mix(in srgb, var(--viz-1) 25%, transparent)' },
        ]}
      />
      <div style={{ height }} role="img" aria-label="Demand forecast chart">
        <ResponsiveContainer width="100%" height="100%">
          <ComposedChart data={data} margin={{ top: 6, right: 12, bottom: 0, left: -12 }}>
            <CartesianGrid stroke="var(--viz-grid)" vertical={false} />
            <XAxis dataKey="date" tick={axis} axisLine={false} tickLine={false} minTickGap={24} />
            <YAxis tick={axis} axisLine={false} tickLine={false} allowDecimals={false} />
            <Tooltip content={<TooltipBox />} />
            <Area isAnimationActive={false} dataKey="band" name="Range" stroke="none" fill="var(--viz-1)" fillOpacity={0.15} />
            <Line isAnimationActive={false} dataKey="predicted" name="Predicted" stroke={VIZ[0]} strokeWidth={2} dot={false} />
            <Line isAnimationActive={false} dataKey="actual" name="Actual" stroke={VIZ[1]} strokeWidth={2} dot={{ r: 3 }} connectNulls={false} />
          </ComposedChart>
        </ResponsiveContainer>
      </div>
    </div>
  );
}
