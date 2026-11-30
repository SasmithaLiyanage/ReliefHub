'use client';

import { Priority, RequestStatus, RequestCategory } from '@/types';
import { cn } from '@/lib/utils';
import {
  AlertTriangle, Flame, ArrowUp, Minus, CheckCircle,
  Utensils, Droplets, Home, Stethoscope, Shirt,
  ShowerHead, GraduationCap, Heart, Bus, HelpCircle,
  Clock, Eye, ShieldCheck, ThumbsUp, Package, Truck, PackageCheck, X, ArrowUpRight,
} from 'lucide-react';

// ─── Priority Badge ────────────────────────────────────────

const priorityConfig: Record<Priority, { label: string; color: string; bg: string; icon: typeof Flame }> = {
  critical: { label: 'Critical', color: 'text-white', bg: 'bg-[var(--priority-critical)]', icon: Flame },
  high: { label: 'High', color: 'text-white', bg: 'bg-[var(--priority-high)]', icon: ArrowUp },
  medium: { label: 'Medium', color: 'text-[#22234A]', bg: 'bg-[var(--priority-medium)]', icon: Minus },
  low: { label: 'Low', color: 'text-white', bg: 'bg-[var(--priority-low)]', icon: CheckCircle },
};

export function PriorityBadge({ priority, size = 'default' }: { priority: Priority; size?: 'sm' | 'default' }) {
  const config = priorityConfig[priority];
  const Icon = config.icon;
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1 rounded-full font-medium',
        config.bg, config.color,
        size === 'sm' ? 'px-2 py-0.5 text-[10px]' : 'px-2.5 py-1 text-xs'
      )}
    >
      <Icon className={size === 'sm' ? 'size-3' : 'size-3.5'} />
      {config.label}
    </span>
  );
}

// ─── Status Badge ──────────────────────────────────────────

const statusConfig: Record<RequestStatus, { label: string; color: string; icon: typeof Clock }> = {
  submitted: { label: 'Submitted', color: 'bg-[color-mix(in_srgb,var(--navy)_10%,var(--card))] text-[var(--navy)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--navy)_18%,transparent)]', icon: Clock },
  under_review: { label: 'Under Review', color: 'bg-[color-mix(in_srgb,var(--priority-medium)_18%,var(--card))] text-[color-mix(in_srgb,var(--priority-medium)_48%,black)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--priority-medium)_30%,transparent)] dark:bg-[color-mix(in_srgb,var(--priority-medium)_20%,transparent)] dark:text-[color-mix(in_srgb,var(--priority-medium)_45%,white)]', icon: Eye },
  verified: { label: 'Verified', color: 'bg-[var(--ai-surface)] text-[var(--ai-foreground)] ring-1 ring-inset ring-[var(--ai-border)]', icon: ShieldCheck },
  approved: { label: 'Approved', color: 'bg-[color-mix(in_srgb,var(--priority-low)_14%,var(--card))] text-[color-mix(in_srgb,var(--priority-low)_62%,black)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--priority-low)_28%,transparent)] dark:bg-[color-mix(in_srgb,var(--priority-low)_20%,transparent)] dark:text-[color-mix(in_srgb,var(--priority-low)_45%,white)]', icon: ThumbsUp },
  allocated: { label: 'Allocated', color: 'bg-[var(--ai-surface)] text-[var(--ai-foreground)] ring-1 ring-inset ring-[var(--ai-border)]', icon: Package },
  dispatched: { label: 'Dispatched', color: 'bg-[color-mix(in_srgb,var(--priority-high)_12%,var(--card))] text-[color-mix(in_srgb,var(--priority-high)_72%,black)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--priority-high)_28%,transparent)] dark:bg-[color-mix(in_srgb,var(--priority-high)_20%,transparent)] dark:text-[color-mix(in_srgb,var(--priority-high)_50%,white)]', icon: Truck },
  delivered: { label: 'Delivered', color: 'bg-[color-mix(in_srgb,var(--priority-low)_14%,var(--card))] text-[color-mix(in_srgb,var(--priority-low)_62%,black)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--priority-low)_28%,transparent)] dark:bg-[color-mix(in_srgb,var(--priority-low)_20%,transparent)] dark:text-[color-mix(in_srgb,var(--priority-low)_45%,white)]', icon: PackageCheck },
  closed: { label: 'Closed', color: 'bg-[color-mix(in_srgb,var(--priority-resolved)_16%,var(--card))] text-foreground ring-1 ring-inset ring-border', icon: CheckCircle },
  rejected: { label: 'Rejected', color: 'bg-[color-mix(in_srgb,var(--priority-critical)_12%,var(--card))] text-[color-mix(in_srgb,var(--priority-critical)_82%,black)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--priority-critical)_26%,transparent)] dark:bg-[color-mix(in_srgb,var(--priority-critical)_20%,transparent)] dark:text-[color-mix(in_srgb,var(--priority-critical)_45%,white)]', icon: X },
  escalated: { label: 'Escalated', color: 'bg-[color-mix(in_srgb,var(--priority-critical)_12%,var(--card))] text-[color-mix(in_srgb,var(--priority-critical)_82%,black)] ring-1 ring-inset ring-[color-mix(in_srgb,var(--priority-critical)_26%,transparent)] dark:bg-[color-mix(in_srgb,var(--priority-critical)_20%,transparent)] dark:text-[color-mix(in_srgb,var(--priority-critical)_45%,white)]', icon: ArrowUpRight },
};

export function StatusBadge({ status, size = 'default' }: { status: RequestStatus; size?: 'sm' | 'default' }) {
  const config = statusConfig[status];
  const Icon = config.icon;
  return (
    <span
      className={cn(
        'inline-flex items-center gap-1 rounded-full font-medium',
        config.color,
        size === 'sm' ? 'px-2 py-0.5 text-[10px]' : 'px-2.5 py-1 text-xs'
      )}
    >
      <Icon className={size === 'sm' ? 'size-3' : 'size-3.5'} />
      {config.label}
    </span>
  );
}

// ─── Category Icon ─────────────────────────────────────────

const categoryIcons: Record<RequestCategory, typeof Utensils> = {
  food: Utensils,
  water: Droplets,
  shelter: Home,
  medical: Stethoscope,
  clothing: Shirt,
  sanitation: ShowerHead,
  education: GraduationCap,
  psychosocial: Heart,
  transport: Bus,
  other: HelpCircle,
};

const categoryLabels: Record<RequestCategory, string> = {
  food: 'Food', water: 'Water', shelter: 'Shelter', medical: 'Medical',
  clothing: 'Clothing', sanitation: 'Sanitation', education: 'Education',
  psychosocial: 'Psychosocial', transport: 'Transport', other: 'Other',
};

export function CategoryIcon({ category, showLabel = false }: { category: RequestCategory; showLabel?: boolean }) {
  const Icon = categoryIcons[category];
  return (
    <span className="inline-flex items-center gap-1.5 text-muted-foreground">
      <Icon className="size-4" />
      {showLabel && <span className="text-xs">{categoryLabels[category]}</span>}
    </span>
  );
}

// ─── AI Suggested Badge ────────────────────────────────────

export function AiSuggestedBadge({ className }: { className?: string }) {
  return (
    <span className={cn(
      'inline-flex items-center gap-1 rounded-full bg-[var(--ai-surface)] px-2 py-0.5 text-[10px] font-medium text-[var(--ai-foreground)] ring-1 ring-inset ring-[var(--ai-border)]',
      className
    )}>
      <svg className="size-3" viewBox="0 0 16 16" fill="currentColor">
        <path d="M8 1l1.5 3.5L13 6l-3.5 1.5L8 11 6.5 7.5 3 6l3.5-1.5L8 1zm4 7l.75 1.75L14.5 10.5l-1.75.75L12 13l-.75-1.75L9.5 10.5l1.75-.75L12 8zM4 9l.5 1.5L6 11l-1.5.5L4 13l-.5-1.5L2 11l1.5-.5L4 9z"/>
      </svg>
      AI Suggested
    </span>
  );
}

// ─── Confidence Ring ────────────────────────────────────────

export function ConfidenceRing({
  value,
  size = 48,
  strokeWidth = 4,
  className,
}: {
  value: number;
  size?: number;
  strokeWidth?: number;
  className?: string;
}) {
  const radius = (size - strokeWidth) / 2;
  const circumference = 2 * Math.PI * radius;
  const progress = ((100 - value) / 100) * circumference;
  const color = value >= 80 ? 'var(--priority-low)' : value >= 60 ? 'var(--priority-medium)' : 'var(--priority-high)';

  return (
    <div className={cn('relative inline-flex items-center justify-center', className)}>
      <svg width={size} height={size} className="-rotate-90">
        <circle
          cx={size / 2}
          cy={size / 2}
          r={radius}
          fill="none"
          stroke="var(--border)"
          strokeWidth={strokeWidth}
        />
        <circle
          cx={size / 2}
          cy={size / 2}
          r={radius}
          fill="none"
          stroke={color}
          strokeWidth={strokeWidth}
          strokeDasharray={circumference}
          strokeDashoffset={progress}
          strokeLinecap="round"
          className="transition-all duration-700 ease-out"
        />
      </svg>
      <span className="absolute text-xs font-semibold" style={{ color }}>
        {value}%
      </span>
    </div>
  );
}

// ─── KPI Card ──────────────────────────────────────────────

export function KpiCard({
  label,
  value,
  icon: Icon,
  trend,
  color = 'var(--navy)',
}: {
  label: string;
  value: number | string;
  icon: typeof Clock;
  trend?: { value: number; label: string };
  color?: string;
}) {
  return (
    <div className="rounded-xl border border-border bg-card p-3 shadow-sm">
      <div className="flex items-center justify-between">
        <span className="text-xs font-medium text-muted-foreground">{label}</span>
        <Icon className="size-4" style={{ color }} />
      </div>
      <div className="mt-1 text-2xl font-bold font-heading" style={{ color }}>
        {value}
      </div>
      {trend && (
        <div className="mt-1 flex items-center gap-1 text-[10px]">
          <span className={trend.value > 0 ? 'text-[var(--priority-critical)]' : 'text-[var(--priority-low)]'}>
            {trend.value > 0 ? '↑' : '↓'} {Math.abs(trend.value)}
          </span>
          <span className="text-muted-foreground">{trend.label}</span>
        </div>
      )}
    </div>
  );
}

// ─── Service Degraded Banner ────────────────────────────────

export function ServiceDegradedBanner({ service, message }: { service: string; message: string }) {
  return (
    <div className="flex items-center gap-2 rounded-lg border border-amber-200 bg-amber-50 px-4 py-2 text-sm text-amber-800 dark:border-amber-800 dark:bg-amber-950/30 dark:text-amber-400">
      <AlertTriangle className="size-4 shrink-0" />
      <span>
        <strong>{service}</strong> — {message}
      </span>
    </div>
  );
}
