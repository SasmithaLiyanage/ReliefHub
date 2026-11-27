'use client';

// Reusable building blocks for the user portal pages.

import Link from 'next/link';
import { motion, type Variants } from 'motion/react';
import type { ReactNode } from 'react';
import { AlertTriangle, ArrowRight, RotateCw, type LucideIcon } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import { CountUp } from '@/components/landing/motion-primitives';
import { ApiError } from '@/lib/api/user-portal';
import { TONE_CLASSES, type Tone } from './status';

/* ─── Motion presets ────────────────────────────────────────────────────── */

export const stagger: Variants = { hidden: {}, show: { transition: { staggerChildren: 0.07, delayChildren: 0.05 } } };
export const fadeUp: Variants = {
  hidden: { opacity: 0, y: 14 },
  show: { opacity: 1, y: 0, transition: { duration: 0.55, ease: EASE_OUT } },
};

/** Page wrapper: staggered entrance for its direct `motion` children. */
export function Page({ children, className }: { children: ReactNode; className?: string }) {
  return (
    <motion.div
      variants={stagger}
      initial="hidden"
      animate="show"
      className={cn('mx-auto w-full max-w-[1240px] px-4 py-6 sm:px-6 sm:py-8 lg:px-10 lg:py-10', className)}
    >
      {children}
    </motion.div>
  );
}

export function PageHeader({
  eyebrow,
  title,
  description,
  actions,
}: {
  eyebrow?: string;
  title: ReactNode;
  description?: ReactNode;
  actions?: ReactNode;
}) {
  return (
    <motion.header
      variants={fadeUp}
      className="mb-7 flex flex-col gap-4 sm:mb-9 lg:flex-row lg:items-end lg:justify-between"
    >
      <div className="min-w-0">
        {eyebrow && (
          <p className="mb-2 text-xs font-semibold uppercase tracking-[0.18em] text-[var(--brand-orange)]">{eyebrow}</p>
        )}
        <h1 className="font-heading text-[1.75rem] font-semibold leading-tight tracking-[-0.025em] text-[var(--navy)] sm:text-[2.1rem]">
          {title}
        </h1>
        {description && <p className="mt-2 max-w-2xl text-[15px] text-[var(--muted-text)]">{description}</p>}
      </div>
      {actions && <div className="flex shrink-0 flex-wrap gap-2.5">{actions}</div>}
    </motion.header>
  );
}

/* ─── Panel ─────────────────────────────────────────────────────────────── */

export function Panel({
  title,
  description,
  action,
  children,
  className,
  bodyClassName,
}: {
  title?: ReactNode;
  description?: ReactNode;
  action?: { href: string; label: string };
  children: ReactNode;
  className?: string;
  bodyClassName?: string;
}) {
  return (
    <motion.section
      variants={fadeUp}
      className={cn(
        'rounded-2xl border border-[var(--border-brand)] bg-white shadow-[0_1px_2px_rgba(34,35,74,0.04),0_12px_32px_-18px_rgba(34,35,74,0.18)]',
        className,
      )}
    >
      {(title || action) && (
        <div className="flex items-start justify-between gap-4 border-b border-[var(--border-brand)] px-5 py-4 sm:px-6">
          <div className="min-w-0">
            {title && <h2 className="font-heading text-base font-semibold text-[var(--navy)]">{title}</h2>}
            {description && <p className="mt-0.5 text-[13px] text-[var(--muted-text)]">{description}</p>}
          </div>
          {action && (
            <Link
              href={action.href}
              className="group inline-flex shrink-0 items-center gap-1 rounded-md text-[13px] font-semibold text-[var(--navy)] transition-colors hover:text-[var(--brand-orange)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
            >
              {action.label}
              <ArrowRight className="size-3.5 transition-transform group-hover:translate-x-0.5" />
            </Link>
          )}
        </div>
      )}
      <div className={cn('p-5 sm:p-6', bodyClassName)}>{children}</div>
    </motion.section>
  );
}

/* ─── Status badge ──────────────────────────────────────────────────────── */

export function StatusBadge({
  tone,
  label,
  live,
  className,
}: {
  tone: Tone;
  label: string;
  live?: boolean;
  className?: string;
}) {
  const t = TONE_CLASSES[tone];
  return (
    <span
      className={cn(
        'inline-flex shrink-0 items-center gap-1.5 whitespace-nowrap rounded-full px-2.5 py-1 text-xs font-semibold ring-1 ring-inset',
        t.badge,
        className,
      )}
    >
      <span className="relative flex size-1.5">
        {live && (
          <span
            className={cn('absolute inset-0 animate-ping rounded-full opacity-60 motion-reduce:animate-none', t.dot)}
          />
        )}
        <span className={cn('relative size-1.5 rounded-full', t.dot)} />
      </span>
      {label}
    </span>
  );
}

/* ─── Stat card ─────────────────────────────────────────────────────────── */

export function StatCard({
  label,
  value,
  icon: Icon,
  hint,
  href,
  loading,
  accent = false,
}: {
  label: string;
  value: number | null | undefined;
  icon: LucideIcon;
  hint?: string;
  href?: string;
  loading?: boolean;
  accent?: boolean;
}) {
  const body = (
    <>
      <div className="flex items-start justify-between">
        <span
          className={cn(
            'grid size-10 place-items-center rounded-xl transition-transform duration-500 group-hover:-rotate-6 group-hover:scale-110',
            accent
              ? 'brand-gradient text-white shadow-[0_8px_20px_-8px_rgba(229,32,32,0.6)]'
              : 'bg-[var(--surface)] text-[var(--navy)]',
          )}
        >
          <Icon className="size-5" />
        </span>
        {href && (
          <ArrowRight className="size-4 -translate-x-1 text-[var(--muted-text)] opacity-0 transition-all duration-300 group-hover:translate-x-0 group-hover:opacity-100" />
        )}
      </div>
      <div className="mt-5">
        {loading || value === undefined ? (
          <span className="block h-9 w-14 animate-pulse rounded-lg bg-[var(--navy)]/[0.07]" />
        ) : (
          <span className="font-heading text-[2rem] font-semibold leading-none tracking-tight text-[var(--navy)]">
            {value === null ? '—' : <CountUp value={value} duration={1.1} />}
          </span>
        )}
        <p className="mt-2 text-sm font-medium text-[var(--navy)]">{label}</p>
        {hint && <p className="mt-0.5 text-xs text-[var(--muted-text)]">{hint}</p>}
      </div>
    </>
  );
  const cls =
    'group relative block h-full overflow-hidden rounded-2xl border border-[var(--border-brand)] bg-white p-5 shadow-[0_1px_2px_rgba(34,35,74,0.04)] transition-all duration-300 hover:-translate-y-0.5 hover:border-[var(--brand-orange)]/30 hover:shadow-[0_18px_40px_-20px_rgba(34,35,74,0.35)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40';
  return (
    <motion.div variants={fadeUp} className="h-full">
      {href ? (
        <Link href={href} className={cls}>
          {body}
        </Link>
      ) : (
        <div className={cls}>{body}</div>
      )}
    </motion.div>
  );
}

/* ─── Empty / error / loading ───────────────────────────────────────────── */

export function EmptyState({
  icon: Icon,
  title,
  description,
  action,
  compact,
}: {
  icon: LucideIcon;
  title: string;
  description?: string;
  action?: ReactNode;
  compact?: boolean;
}) {
  return (
    <div className={cn('flex flex-col items-center text-center', compact ? 'py-6' : 'py-10 sm:py-14')}>
      <div className="relative mb-4">
        <span aria-hidden className="absolute inset-0 rounded-2xl bg-[var(--brand-orange)]/15 blur-xl" />
        <span className="relative grid size-14 place-items-center rounded-2xl border border-[var(--border-brand)] bg-white text-[var(--brand-orange)] shadow-sm">
          <Icon className="size-6" />
        </span>
      </div>
      <p className="font-heading text-base font-semibold text-[var(--navy)]">{title}</p>
      {description && <p className="mt-1 max-w-sm text-sm text-[var(--muted-text)]">{description}</p>}
      {action && <div className="mt-5">{action}</div>}
    </div>
  );
}

export function ErrorState({ error, onRetry, compact }: { error: unknown; onRetry?: () => void; compact?: boolean }) {
  const message =
    error instanceof ApiError || error instanceof Error ? error.message : 'Something went wrong. Please try again.';
  return (
    <div role="alert" className={cn('flex flex-col items-center text-center', compact ? 'py-6' : 'py-10')}>
      <span className="mb-3 grid size-12 place-items-center rounded-2xl bg-[var(--brand-red)]/10 text-[var(--brand-red)]">
        <AlertTriangle className="size-5" />
      </span>
      <p className="font-heading text-[15px] font-semibold text-[var(--navy)]">We couldn&apos;t load this</p>
      <p className="mt-1 max-w-sm text-sm text-[var(--muted-text)]">{message}</p>
      {onRetry && (
        <button
          type="button"
          onClick={onRetry}
          className="mt-4 inline-flex items-center gap-2 rounded-full border border-[var(--border-brand)] px-4 py-2 text-sm font-semibold text-[var(--navy)] transition-colors hover:border-[var(--navy)]/30 hover:bg-[var(--surface)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
        >
          <RotateCw className="size-3.5" />
          Try again
        </button>
      )}
    </div>
  );
}

export function SkeletonRows({ rows = 3 }: { rows?: number }) {
  return (
    <div className="space-y-3" aria-busy="true" aria-label="Loading">
      {Array.from({ length: rows }).map((_, i) => (
        <div key={i} className="flex items-center gap-4 rounded-xl border border-[var(--border-brand)] p-4">
          <span className="size-10 shrink-0 animate-pulse rounded-xl bg-[var(--navy)]/[0.07]" />
          <div className="flex-1 space-y-2">
            <span className="block h-3.5 w-2/5 animate-pulse rounded bg-[var(--navy)]/[0.07]" />
            <span className="block h-3 w-3/5 animate-pulse rounded bg-[var(--navy)]/[0.05]" />
          </div>
          <span className="hidden h-6 w-20 animate-pulse rounded-full bg-[var(--navy)]/[0.06] sm:block" />
        </div>
      ))}
    </div>
  );
}

/* ─── Buttons ───────────────────────────────────────────────────────────── */

const btnBase =
  'group/btn relative inline-flex items-center justify-center gap-2 overflow-hidden rounded-xl font-semibold transition-[transform,box-shadow,background-color,border-color] duration-300 active:scale-[0.98] focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/25 disabled:pointer-events-none disabled:opacity-60';
export const btn = {
  primary: cn(
    btnBase,
    'brand-gradient h-11 px-5 text-sm text-white shadow-[0_12px_28px_-14px_rgba(229,32,32,0.75)] hover:-translate-y-0.5 hover:shadow-[0_16px_34px_-12px_rgba(226,98,14,0.75)]',
  ),
  secondary: cn(
    btnBase,
    'h-11 border border-[var(--border-brand)] bg-white px-5 text-sm text-[var(--navy)] hover:-translate-y-0.5 hover:border-[var(--navy)]/25 hover:shadow-[0_10px_24px_-16px_rgba(34,35,74,0.5)]',
  ),
  ghost: cn(btnBase, 'h-9 px-3 text-sm text-[var(--navy)] hover:bg-[var(--navy)]/[0.05]'),
  danger: cn(
    btnBase,
    'h-11 border border-[var(--brand-red)]/25 bg-white px-5 text-sm text-[#B81818] hover:bg-[var(--brand-red)]/[0.06]',
  ),
};

export function ButtonLink({
  href,
  variant = 'primary',
  icon: Icon,
  children,
  className,
}: {
  href: string;
  variant?: keyof typeof btn;
  icon?: LucideIcon;
  children: ReactNode;
  className?: string;
}) {
  return (
    <Link href={href} className={cn(btn[variant], className)}>
      {Icon && <Icon className="size-4" />}
      {children}
    </Link>
  );
}
