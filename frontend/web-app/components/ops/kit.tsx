'use client';

// ============================================================
// Shared building blocks for the staff operations dashboards.
// Everything here is presentational or a thin wrapper around React Query —
// no data is invented in this file.
// ============================================================

import * as React from 'react';
import { useMutation, useQueryClient, type QueryKey } from '@tanstack/react-query';
import { toast } from 'sonner';
import { AlertTriangle, Inbox, Loader2, Lock, RefreshCw, Search, type LucideIcon } from 'lucide-react';
import { cn } from '@/lib/utils';
import { ApiError } from '@/lib/api/client';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { Skeleton } from '@/components/ui/skeleton';
import {
  Dialog,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { Sheet, SheetContent, SheetDescription, SheetHeader, SheetTitle } from '@/components/ui/sheet';

/* ─── Formatting ────────────────────────────────────────────────────────── */

export const humanize = (v?: string | null) =>
  !v
    ? '—'
    : (/^[A-Z0-9_]+$/.test(v) ? v.toLowerCase() : v)
        .replace(/[_-]+/g, ' ')
        .replace(/([a-z])([A-Z])/g, '$1 $2')
        .replace(/\b\w/g, (c) => c.toUpperCase());

const nf = new Intl.NumberFormat('en-US');
export const fmtNum = (n?: number | null, digits = 0) =>
  n === null || n === undefined || Number.isNaN(n)
    ? '—'
    : digits
      ? n.toLocaleString('en-US', { maximumFractionDigits: digits, minimumFractionDigits: 0 })
      : nf.format(Math.round(n));

export const fmtPct = (n?: number | null, digits = 1) =>
  n === null || n === undefined || Number.isNaN(n) ? '—' : `${n.toFixed(digits)}%`;

export const fmtMoney = (n?: number | null, currency = 'LKR') => {
  if (n === null || n === undefined) return '—';
  try {
    return new Intl.NumberFormat('en-US', { style: 'currency', currency, maximumFractionDigits: 0 }).format(n);
  } catch {
    return `${currency} ${nf.format(n)}`;
  }
};

export const fmtDate = (iso?: string | null, withTime = true) => {
  if (!iso) return '—';
  const d = new Date(iso);
  if (Number.isNaN(d.getTime())) return '—';
  return d.toLocaleString('en-GB', {
    day: '2-digit',
    month: 'short',
    year: 'numeric',
    ...(withTime ? { hour: '2-digit', minute: '2-digit' } : {}),
  });
};

export const fmtAgo = (iso?: string | null) => {
  if (!iso) return '—';
  const diff = Date.now() - new Date(iso).getTime();
  if (Number.isNaN(diff)) return '—';
  const m = Math.round(diff / 60000);
  if (m < 1) return 'just now';
  if (m < 60) return `${m}m ago`;
  const h = Math.round(m / 60);
  if (h < 48) return `${h}h ago`;
  return `${Math.round(h / 24)}d ago`;
};

/** Datetime-local input value → ISO string (or undefined). */
export const localToIso = (v: string) => (v ? new Date(v).toISOString() : undefined);

/* ─── Errors & mutations ───────────────────────────────────────────────── */

export function errorText(err: unknown): string {
  if (err instanceof ApiError) {
    if (err.status === 403) return err.problem?.detail || 'Your role is not permitted to perform this action.';
    if (err.status === 0) return 'The ReliefHub API could not be reached.';
    return err.message;
  }
  return err instanceof Error ? err.message : 'Something went wrong.';
}

export const isForbidden = (err: unknown) => err instanceof ApiError && err.status === 403;

/**
 * Mutation that shows a toast and refreshes every staff query afterwards
 * (all operations queries share the `['ops', …]` key prefix).
 */
export function useOpsMutation<TVars, TResult = unknown>(
  fn: (vars: TVars) => Promise<TResult>,
  opts: { success?: string | ((r: TResult, v: TVars) => string); invalidate?: QueryKey[]; onSuccess?: (r: TResult, v: TVars) => void } = {},
) {
  const qc = useQueryClient();
  return useMutation({
    mutationFn: fn,
    onSuccess: async (r, v) => {
      const msg = typeof opts.success === 'function' ? opts.success(r, v) : opts.success;
      if (msg) toast.success(msg);
      opts.onSuccess?.(r, v);
      await Promise.all((opts.invalidate ?? [['ops']]).map((k) => qc.invalidateQueries({ queryKey: k })));
    },
    onError: (e) => toast.error(errorText(e)),
  });
}

/* ─── Layout ───────────────────────────────────────────────────────────── */

export function OpsPage({ children, className }: { children: React.ReactNode; className?: string }) {
  return <div className={cn('mx-auto w-full max-w-[1600px] space-y-5 p-4 sm:p-6', className)}>{children}</div>;
}

export function PageHeader({
  icon: Icon,
  title,
  subtitle,
  actions,
}: {
  icon: LucideIcon;
  title: string;
  subtitle?: React.ReactNode;
  actions?: React.ReactNode;
}) {
  return (
    <div className="flex flex-col gap-3 border-b border-border pb-4 sm:flex-row sm:items-center sm:justify-between">
      <div className="flex min-w-0 items-center gap-3">
        <div className="flex size-10 shrink-0 items-center justify-center rounded-xl bg-[var(--navy)] text-white shadow-sm">
          <Icon className="size-5" />
        </div>
        <div className="min-w-0">
          <h1 className="truncate font-heading text-xl font-bold text-[var(--navy)] dark:text-white">{title}</h1>
          {subtitle && <p className="mt-0.5 text-xs text-muted-foreground">{subtitle}</p>}
        </div>
      </div>
      {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
    </div>
  );
}

const toneColor: Record<string, string> = {
  navy: 'var(--navy)',
  orange: 'var(--brand-orange)',
  red: 'var(--priority-critical)',
  green: 'var(--priority-low)',
  amber: '#B7791F',
  blue: '#2563EB',
  purple: '#7C3AED',
};

export function StatTile({
  label,
  value,
  icon: Icon,
  tone = 'navy',
  hint,
  loading,
}: {
  label: string;
  value: React.ReactNode;
  icon: LucideIcon;
  tone?: keyof typeof toneColor;
  hint?: React.ReactNode;
  loading?: boolean;
}) {
  const color = toneColor[tone];
  return (
    <div className="rounded-xl border border-border bg-card p-3.5 shadow-sm">
      <div className="flex items-center justify-between gap-2">
        <span className="text-[11px] font-medium uppercase tracking-wide text-muted-foreground">{label}</span>
        <span className="flex size-7 items-center justify-center rounded-lg" style={{ background: `color-mix(in srgb, ${color} 12%, transparent)` }}>
          <Icon className="size-3.5" style={{ color }} />
        </span>
      </div>
      {loading ? (
        <Skeleton className="mt-2 h-7 w-20" />
      ) : (
        <div className="mt-1.5 font-heading text-2xl font-bold tabular-nums" style={{ color }}>
          {value}
        </div>
      )}
      {hint && <div className="mt-0.5 text-[11px] text-muted-foreground">{hint}</div>}
    </div>
  );
}

export function StatGrid({ children, className }: { children: React.ReactNode; className?: string }) {
  return <div className={cn('grid grid-cols-2 gap-3 md:grid-cols-3 xl:grid-cols-6', className)}>{children}</div>;
}

export function Panel({
  title,
  description,
  actions,
  children,
  className,
  bodyClassName,
}: {
  title?: React.ReactNode;
  description?: React.ReactNode;
  actions?: React.ReactNode;
  children: React.ReactNode;
  className?: string;
  bodyClassName?: string;
}) {
  return (
    <section className={cn('min-w-0 rounded-xl border border-border bg-card shadow-sm', className)}>
      {(title || actions) && (
        <header className="flex flex-wrap items-center justify-between gap-2 border-b border-border px-4 py-3">
          <div className="min-w-0">
            {title && <h2 className="font-heading text-sm font-semibold text-foreground">{title}</h2>}
            {description && <p className="text-[11px] text-muted-foreground">{description}</p>}
          </div>
          {actions && <div className="flex flex-wrap items-center gap-2">{actions}</div>}
        </header>
      )}
      <div className={cn('p-4', bodyClassName)}>{children}</div>
    </section>
  );
}

/* ─── Pills ────────────────────────────────────────────────────────────── */

const pillTones = {
  gray: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300',
  blue: 'bg-blue-100 text-blue-700 dark:bg-blue-900/40 dark:text-blue-300',
  amber: 'bg-amber-100 text-amber-800 dark:bg-amber-900/40 dark:text-amber-300',
  green: 'bg-emerald-100 text-emerald-700 dark:bg-emerald-900/40 dark:text-emerald-300',
  red: 'bg-red-100 text-red-700 dark:bg-red-900/40 dark:text-red-300',
  orange: 'bg-orange-100 text-orange-700 dark:bg-orange-900/40 dark:text-orange-300',
  purple: 'bg-purple-100 text-purple-700 dark:bg-purple-900/40 dark:text-purple-300',
  indigo: 'bg-indigo-100 text-indigo-700 dark:bg-indigo-900/40 dark:text-indigo-300',
} as const;
export type PillTone = keyof typeof pillTones;

const toneByValue: Record<string, PillTone> = {
  // priorities / severities
  critical: 'red',
  high: 'orange',
  medium: 'amber',
  low: 'green',
  // request statuses
  submitted: 'blue',
  underreview: 'amber',
  verified: 'indigo',
  approved: 'green',
  allocated: 'purple',
  dispatched: 'orange',
  delivered: 'green',
  closed: 'gray',
  rejected: 'red',
  escalated: 'red',
  merged: 'gray',
  // generic
  active: 'green',
  open: 'green',
  available: 'green',
  verified_ok: 'green',
  pending: 'amber',
  planned: 'blue',
  draft: 'gray',
  full: 'orange',
  contained: 'blue',
  completed: 'green',
  cancelled: 'gray',
  accepted: 'green',
  declined: 'red',
  sent: 'green',
  failed: 'red',
  retrying: 'amber',
  requested: 'blue',
  scheduled: 'blue',
  in_transit: 'orange',
  in_progress: 'orange',
  assigned: 'blue',
  offered: 'blue',
  on_task: 'orange',
  unavailable: 'gray',
  reserved: 'blue',
  checked_in: 'green',
  checked_out: 'gray',
  received: 'blue',
  utilized: 'green',
  modified: 'amber',
  deferred: 'gray',
  healthy: 'green',
  operational: 'green',
  degraded: 'amber',
  down: 'red',
  unhealthy: 'red',
  no_show: 'red',
};

export function Pill({ value, tone, label, className }: { value?: string | null; tone?: PillTone; label?: React.ReactNode; className?: string }) {
  const key = (value ?? '').toLowerCase();
  const t = tone ?? toneByValue[key] ?? 'gray';
  return (
    <span className={cn('inline-flex items-center whitespace-nowrap rounded-full px-2 py-0.5 text-[11px] font-medium', pillTones[t], className)}>
      {label ?? (key === 'underreview' ? 'Under Review' : humanize(value))}
    </span>
  );
}

/* ─── Data states ──────────────────────────────────────────────────────── */

export function DataState({
  query,
  empty,
  emptyTitle = 'Nothing here yet',
  emptyText = 'No records match the current filters.',
  rows = 4,
  children,
}: {
  query: { isLoading: boolean; error: unknown; refetch: () => unknown };
  empty?: boolean;
  emptyTitle?: string;
  emptyText?: string;
  rows?: number;
  children: React.ReactNode;
}) {
  if (query.isLoading)
    return (
      <div className="space-y-2">
        {Array.from({ length: rows }).map((_, i) => (
          <Skeleton key={i} className="h-10 w-full rounded-lg" />
        ))}
      </div>
    );
  if (query.error) {
    if (isForbidden(query.error))
      return (
        <div className="flex items-center gap-3 rounded-lg border border-border bg-[var(--surface)] p-4 text-xs text-muted-foreground dark:bg-background">
          <Lock className="size-4 shrink-0" />
          Your role does not have access to this data.
        </div>
      );
    return (
      <div className="flex flex-col items-center gap-2 rounded-lg border border-destructive/20 bg-destructive/5 p-6 text-center">
        <AlertTriangle className="size-6 text-destructive" />
        <p className="text-sm font-medium">Could not load data</p>
        <p className="max-w-md text-xs text-muted-foreground">{errorText(query.error)}</p>
        <Button variant="outline" size="sm" onClick={() => query.refetch()} className="mt-1 gap-1.5">
          <RefreshCw className="size-3.5" /> Retry
        </Button>
      </div>
    );
  }
  if (empty)
    return (
      <div className="flex flex-col items-center gap-1.5 rounded-lg border border-dashed border-border p-8 text-center">
        <Inbox className="size-6 text-muted-foreground" />
        <p className="text-sm font-medium">{emptyTitle}</p>
        <p className="max-w-sm text-xs text-muted-foreground">{emptyText}</p>
      </div>
    );
  return <>{children}</>;
}

/* ─── Table ────────────────────────────────────────────────────────────── */

export type Column<R> = {
  key: string;
  header: React.ReactNode;
  cell: (row: R) => React.ReactNode;
  className?: string;
  /** hide below md */
  hideSm?: boolean;
};

export function DataTable<R>({
  rows,
  columns,
  rowKey,
  onRowClick,
  selectedKey,
  dense,
}: {
  rows: R[];
  columns: Column<R>[];
  rowKey: (r: R) => string;
  onRowClick?: (r: R) => void;
  selectedKey?: string | null;
  dense?: boolean;
}) {
  return (
    <div className="overflow-x-auto rounded-lg border border-border">
      <table className="w-full text-left text-xs">
        <thead className="bg-[var(--surface)] text-[11px] uppercase tracking-wide text-muted-foreground dark:bg-background">
          <tr>
            {columns.map((c) => (
              <th key={c.key} className={cn('whitespace-nowrap px-3 py-2 font-medium', c.hideSm && 'hidden md:table-cell', c.className)}>
                {c.header}
              </th>
            ))}
          </tr>
        </thead>
        <tbody className="divide-y divide-border">
          {rows.map((r) => {
            const k = rowKey(r);
            return (
              <tr
                key={k}
                onClick={onRowClick ? () => onRowClick(r) : undefined}
                className={cn(
                  'bg-card transition-colors',
                  onRowClick && 'cursor-pointer hover:bg-[var(--surface)] dark:hover:bg-background',
                  selectedKey === k && 'bg-orange-50 dark:bg-orange-950/20',
                )}
              >
                {columns.map((c) => (
                  <td key={c.key} className={cn('px-3 align-middle', dense ? 'py-1.5' : 'py-2.5', c.hideSm && 'hidden md:table-cell', c.className)}>
                    {c.cell(r)}
                  </td>
                ))}
              </tr>
            );
          })}
        </tbody>
      </table>
    </div>
  );
}

/* ─── Filters ──────────────────────────────────────────────────────────── */

export function FilterBar({ children }: { children: React.ReactNode }) {
  return <div className="flex flex-wrap items-center gap-2">{children}</div>;
}

export function SearchInput({ value, onChange, placeholder = 'Search…', className }: { value: string; onChange: (v: string) => void; placeholder?: string; className?: string }) {
  return (
    <div className={cn('relative w-full sm:w-64', className)}>
      <Search className="pointer-events-none absolute left-2.5 top-1/2 size-3.5 -translate-y-1/2 text-muted-foreground" />
      <Input value={value} onChange={(e) => onChange(e.target.value)} placeholder={placeholder} className="h-8 pl-8 text-xs" aria-label={placeholder} />
    </div>
  );
}

export type Option = { value: string; label: string };
export const opts = (values: readonly string[], withAll?: string): Option[] => [
  ...(withAll ? [{ value: 'all', label: withAll }] : []),
  ...values.map((v) => ({ value: v, label: v === 'underreview' ? 'Under Review' : humanize(v) })),
];

export function NativeSelect({
  value,
  onChange,
  options,
  className,
  ariaLabel,
  placeholder,
  disabled,
  required,
  id,
}: {
  value: string;
  onChange: (v: string) => void;
  options: Option[];
  className?: string;
  ariaLabel?: string;
  placeholder?: string;
  disabled?: boolean;
  required?: boolean;
  id?: string;
}) {
  return (
    <select
      id={id}
      value={value}
      disabled={disabled}
      required={required}
      aria-label={ariaLabel}
      onChange={(e) => onChange(e.target.value)}
      className={cn(
        'h-8 rounded-lg border border-input bg-background px-2.5 text-xs text-foreground outline-none transition-colors focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 disabled:opacity-50',
        className,
      )}
    >
      {placeholder !== undefined && <option value="">{placeholder}</option>}
      {options.map((o) => (
        <option key={o.value} value={o.value}>
          {o.label}
        </option>
      ))}
    </select>
  );
}

/* ─── Forms ────────────────────────────────────────────────────────────── */

export function Field({ label, htmlFor, hint, children, className }: { label: string; htmlFor?: string; hint?: React.ReactNode; children: React.ReactNode; className?: string }) {
  return (
    <div className={cn('space-y-1', className)}>
      <label htmlFor={htmlFor} className="text-xs font-medium text-foreground">
        {label}
      </label>
      {children}
      {hint && <p className="text-[11px] text-muted-foreground">{hint}</p>}
    </div>
  );
}

export const TextInput = (p: React.ComponentProps<typeof Input>) => <Input {...p} className={cn('h-8 text-xs', p.className)} />;
export const TextArea = (p: React.ComponentProps<typeof Textarea>) => <Textarea {...p} className={cn('min-h-20 text-xs', p.className)} />;

export function FormDialog({
  open,
  onOpenChange,
  title,
  description,
  submitLabel = 'Save',
  pending,
  onSubmit,
  children,
  wide,
  extraWide,
  destructive,
}: {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  title: string;
  description?: React.ReactNode;
  submitLabel?: string;
  pending?: boolean;
  onSubmit: () => void;
  children: React.ReactNode;
  wide?: boolean;
  extraWide?: boolean;
  destructive?: boolean;
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className={cn('max-h-[90vh] overflow-hidden p-0 gap-0', extraWide ? 'sm:max-w-3xl' : wide ? 'sm:max-w-2xl' : 'sm:max-w-lg')}>
        <form
          onSubmit={(e) => {
            e.preventDefault();
            onSubmit();
          }}
          className="flex max-h-[88vh] flex-col"
        >
          <DialogHeader className="border-b border-border/80 bg-gradient-to-r from-[var(--navy)]/[0.06] via-transparent to-[var(--brand-orange)]/[0.06] px-6 py-4 pr-12">
            <DialogTitle className="font-heading text-base font-bold tracking-tight">{title}</DialogTitle>
            {description && <DialogDescription className="text-xs leading-relaxed">{description}</DialogDescription>}
          </DialogHeader>
          <div className="grid gap-3.5 overflow-y-auto px-6 py-5">{children}</div>
          <DialogFooter className="border-t border-border/70 bg-muted/25 px-6 py-3.5">
            <Button type="button" variant="outline" onClick={() => onOpenChange(false)} disabled={pending}>
              Cancel
            </Button>
            <Button type="submit" disabled={pending} variant={destructive ? 'destructive' : 'default'} className={destructive ? '' : 'bg-[var(--navy)] text-white hover:bg-[var(--navy)]/90'}>
              {pending && <Loader2 className="size-3.5 animate-spin" />}
              {submitLabel}
            </Button>
          </DialogFooter>
        </form>
      </DialogContent>
    </Dialog>
  );
}

/** Confirmation with an optional free-text note (passed to the backend as the audit note/reason). */
export function ConfirmDialog({
  open,
  onOpenChange,
  title,
  description,
  confirmLabel = 'Confirm',
  noteLabel,
  noteRequired,
  pending,
  destructive,
  onConfirm,
}: {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  title: string;
  description?: React.ReactNode;
  confirmLabel?: string;
  noteLabel?: string;
  noteRequired?: boolean;
  pending?: boolean;
  destructive?: boolean;
  onConfirm: (note: string) => void;
}) {
  // The note lives in a child that unmounts with the dialog, so every opening starts empty.
  const noteRef = React.useRef('');
  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={title}
      description={description}
      submitLabel={confirmLabel}
      pending={pending}
      destructive={destructive}
      onSubmit={() => {
        const note = noteRef.current.trim();
        if (noteRequired && !note) {
          toast.error(`${noteLabel ?? 'A note'} is required.`);
          return;
        }
        onConfirm(note);
      }}
    >
      {noteLabel && <NoteField label={noteLabel + (noteRequired ? ' *' : '')} onChange={(v) => (noteRef.current = v)} />}
    </FormDialog>
  );
}

function NoteField({ label, onChange }: { label: string; onChange: (v: string) => void }) {
  const [v, setV] = React.useState('');
  const cb = React.useRef(onChange);
  // Mounted fresh on each opening: clear any note left from a previous, cancelled opening.
  React.useEffect(() => {
    cb.current('');
  }, []);
  return (
    <Field label={label} htmlFor="confirm-note">
      <TextArea
        id="confirm-note"
        value={v}
        onChange={(e) => {
          setV(e.target.value);
          onChange(e.target.value);
        }}
        maxLength={1000}
      />
    </Field>
  );
}

export function DetailSheet({
  open,
  onOpenChange,
  title,
  description,
  headerExtra,
  footer,
  children,
}: {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  title: React.ReactNode;
  description?: React.ReactNode;
  headerExtra?: React.ReactNode;
  footer?: React.ReactNode;
  children: React.ReactNode;
}) {
  return (
    <Dialog open={open} onOpenChange={onOpenChange}>
      <DialogContent className="flex max-h-[88vh] w-full max-w-[calc(100%-2rem)] flex-col gap-0 overflow-hidden p-0 sm:max-w-2xl">
        <DialogHeader className="shrink-0 border-b border-border/80 bg-gradient-to-r from-[var(--navy)]/[0.06] via-transparent to-[var(--brand-orange)]/[0.06] px-6 py-4 pr-12">
          <DialogTitle className="font-heading text-base font-bold tracking-tight">{title}</DialogTitle>
          {description && <DialogDescription className="text-xs leading-relaxed">{description}</DialogDescription>}
          {headerExtra && <div className="mt-2 flex flex-wrap items-center gap-1.5">{headerExtra}</div>}
        </DialogHeader>
        <div className="space-y-5 overflow-y-auto px-6 py-5">{children}</div>
        {footer && <div className="shrink-0 border-t border-border/80 px-6 py-3">{footer}</div>}
      </DialogContent>
    </Dialog>
  );
}

export function KV({ items, cols = 2 }: { items: [React.ReactNode, React.ReactNode][]; cols?: 1 | 2 | 3 }) {
  return (
    <dl className={cn('grid gap-x-4 gap-y-2.5 text-xs', cols === 1 ? 'grid-cols-1' : cols === 2 ? 'grid-cols-2' : 'grid-cols-2 sm:grid-cols-3')}>
      {items.map(([k, v], i) => (
        <div key={i} className="min-w-0">
          <dt className="text-[11px] text-muted-foreground">{k}</dt>
          <dd className="mt-0.5 break-words font-medium text-foreground">{v ?? '—'}</dd>
        </div>
      ))}
    </dl>
  );
}

export function SectionTitle({ children, actions }: { children: React.ReactNode; actions?: React.ReactNode }) {
  return (
    <div className="flex items-center justify-between gap-2">
      <h3 className="text-[11px] font-semibold uppercase tracking-wide text-muted-foreground">{children}</h3>
      {actions}
    </div>
  );
}

export function Meter({ value, max = 100, tone = 'navy' }: { value: number; max?: number; tone?: keyof typeof toneColor }) {
  const pct = max > 0 ? Math.max(0, Math.min(100, (value / max) * 100)) : 0;
  return (
    <div className="h-1.5 w-full overflow-hidden rounded-full bg-muted" role="meter" aria-valuenow={Math.round(pct)} aria-valuemin={0} aria-valuemax={100}>
      <div className="h-full rounded-full transition-all" style={{ width: `${pct}%`, background: toneColor[tone] }} />
    </div>
  );
}

export function PrimaryButton(p: React.ComponentProps<typeof Button>) {
  return <Button size="sm" {...p} className={cn('gap-1.5 bg-[var(--navy)] text-white hover:bg-[var(--navy)]/90', p.className)} />;
}

export function NoAccess({ what }: { what: string }) {
  return (
    <div className="flex items-center gap-3 rounded-lg border border-border bg-[var(--surface)] p-3 text-xs text-muted-foreground dark:bg-background">
      <Lock className="size-4 shrink-0" />
      {what}
    </div>
  );
}
