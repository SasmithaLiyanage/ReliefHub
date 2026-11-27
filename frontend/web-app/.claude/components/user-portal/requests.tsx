'use client';

import Link from 'next/link';
import { motion } from 'motion/react';
import { Check, ChevronRight, CircleSlash, HandHeart, type LucideIcon } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import type { AssistanceRequest, VolunteerTask } from '@/lib/api/user-portal';
import { CATEGORY, REQUEST_STAGES, statusMeta, TASK_STATUS, timeAgo, type Tone } from './status';
import { StatusBadge } from './ui';

/* ─── Progress tracker ──────────────────────────────────────────────────── */

/**
 * Five-step journey (Submitted → Under review → Approved → In progress →
 * Completed). Rejected / merged requests show a stopped state instead.
 */
export function RequestTracker({ status, compact = false }: { status: string; compact?: boolean }) {
  const meta = statusMeta(status);
  const stopped = meta.stage < 0;
  const current = stopped ? 0 : meta.stage;
  const pct = stopped ? 0 : (current / (REQUEST_STAGES.length - 1)) * 100;

  if (stopped) {
    return (
      <div className="flex items-center gap-3 rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] px-4 py-3 text-sm text-[var(--navy)]/80">
        <CircleSlash className="size-4 shrink-0 text-[var(--muted-text)]" />
        {meta.hint}
      </div>
    );
  }

  return (
    <div
      className="relative"
      role="img"
      aria-label={`Progress: ${REQUEST_STAGES[current]} (step ${current + 1} of ${REQUEST_STAGES.length})`}
    >
      <div className="absolute left-[10%] right-[10%] top-4 h-[3px] rounded-full bg-[var(--navy)]/[0.08]">
        <motion.div
          className="h-full rounded-full brand-gradient"
          initial={{ width: 0 }}
          animate={{ width: `${pct}%` }}
          transition={{ duration: 1.1, ease: EASE_OUT, delay: 0.2 }}
        />
      </div>
      <ol className="relative grid grid-cols-5" aria-hidden>
        {REQUEST_STAGES.map((label, i) => {
          const done = i < current || (i === current && meta.stage === 4);
          const now = i === current && meta.stage !== 4;
          return (
            <li key={label} className="flex flex-col items-center text-center">
              <motion.span
                initial={{ scale: 0.6, opacity: 0 }}
                animate={{ scale: 1, opacity: 1 }}
                transition={{ duration: 0.4, ease: EASE_OUT, delay: 0.15 + i * 0.08 }}
                className={cn(
                  'relative grid size-8 place-items-center rounded-full border-2 text-xs font-semibold transition-colors',
                  done && 'border-transparent brand-gradient text-white',
                  now && 'border-[var(--brand-orange)] bg-white text-[var(--brand-orange)]',
                  !done && !now && 'border-[var(--navy)]/12 bg-white text-[var(--muted-text)]',
                )}
              >
                {now && (
                  <span className="absolute inset-0 animate-ping rounded-full bg-[var(--brand-orange)]/25 motion-reduce:animate-none" />
                )}
                {done ? <Check className="size-4" strokeWidth={3} /> : i + 1}
              </motion.span>
              {!compact && (
                <span
                  className={cn(
                    'mt-2 text-[11px] font-medium leading-tight sm:text-xs',
                    done || now ? 'text-[var(--navy)]' : 'text-[var(--muted-text)]',
                  )}
                >
                  {label}
                </span>
              )}
            </li>
          );
        })}
      </ol>
    </div>
  );
}

/* ─── Request row ───────────────────────────────────────────────────────── */

export function CategoryBadgeIcon({ category, className }: { category: string; className?: string }) {
  const meta = CATEGORY[category as keyof typeof CATEGORY] ?? CATEGORY.other;
  return (
    <span
      className={cn(
        'grid size-11 shrink-0 place-items-center rounded-xl bg-[var(--brand-orange)]/10 text-[var(--brand-orange)] transition-transform duration-300 group-hover:scale-105',
        className,
      )}
    >
      <meta.icon className="size-5" />
    </span>
  );
}

export function RequestRow({ request }: { request: AssistanceRequest }) {
  const meta = statusMeta(request.status);
  const cat = CATEGORY[request.category] ?? CATEGORY.other;
  return (
    <Link
      href={`/citizen/requests/${request.id}`}
      className="group flex items-center gap-4 rounded-xl border border-transparent p-3 transition-all duration-300 hover:border-[var(--border-brand)] hover:bg-[var(--surface)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40 sm:p-3.5"
    >
      <CategoryBadgeIcon category={request.category} />
      <div className="min-w-0 flex-1">
        <p className="truncate text-sm font-semibold text-[var(--navy)]">
          {request.title || `${cat.label} assistance`}
        </p>
        <p className="mt-0.5 truncate text-xs text-[var(--muted-text)]">
          <span className="font-mono">{request.referenceNumber}</span> · Updated {timeAgo(request.updatedAt)}
        </p>
      </div>
      <StatusBadge tone={meta.tone} label={meta.label} live={meta.live} className="hidden sm:inline-flex" />
      <ChevronRight className="size-4 shrink-0 text-[var(--muted-text)] transition-transform group-hover:translate-x-0.5" />
    </Link>
  );
}

/* ─── Activity feed (built from real request history + volunteer tasks) ─── */

export type ActivityItem = {
  id: string;
  at: string;
  title: string;
  detail: string;
  href: string;
  tone: Tone;
  icon: LucideIcon;
  badge: string;
};

export function buildActivity(requests: AssistanceRequest[] = [], tasks: VolunteerTask[] = []): ActivityItem[] {
  const items: ActivityItem[] = [];
  for (const r of requests) {
    const cat = CATEGORY[r.category] ?? CATEGORY.other;
    const history = r.statusHistory?.length
      ? r.statusHistory
      : [{ status: r.status, timestamp: r.createdAt, userId: '', userName: '', note: null }];
    for (const h of history) {
      const meta = statusMeta(h.status);
      items.push({
        id: `${r.id}-${h.status}-${h.timestamp}`,
        at: h.timestamp,
        title:
          h.status === 'submitted'
            ? `You requested ${cat.label.toLowerCase()} assistance`
            : `Request ${meta.label.toLowerCase()}`,
        detail: h.note || `${r.referenceNumber} · ${r.title}`,
        href: `/citizen/requests/${r.id}`,
        tone: meta.tone,
        icon: cat.icon,
        badge: meta.label,
      });
    }
  }
  for (const t of tasks) {
    const meta = TASK_STATUS[t.status] ?? TASK_STATUS.assigned;
    const events: [string | null | undefined, string][] = [
      [t.assignedAt, 'Volunteer task offered to you'],
      [t.acceptedAt, 'You accepted a volunteer task'],
      [t.completedAt, 'You completed a volunteer task'],
    ];
    for (const [at, title] of events) {
      if (!at) continue;
      items.push({
        id: `${t.id}-${title}`,
        at,
        title,
        detail: t.title,
        href: '/citizen/volunteer',
        tone: meta.tone,
        icon: HandHeart,
        badge: meta.label,
      });
    }
  }
  return items.sort((a, b) => +new Date(b.at) - +new Date(a.at));
}

export function ActivityFeed({ items }: { items: ActivityItem[] }) {
  return (
    <ol className="relative space-y-1">
      <span aria-hidden className="absolute bottom-4 left-[21px] top-4 w-px bg-[var(--border-brand)]" />
      {items.map((it, i) => (
        <motion.li
          key={it.id}
          initial={{ opacity: 0, x: -8 }}
          animate={{ opacity: 1, x: 0 }}
          transition={{ duration: 0.45, ease: EASE_OUT, delay: 0.1 + i * 0.05 }}
        >
          <Link
            href={it.href}
            className="group relative flex items-start gap-4 rounded-xl p-2.5 transition-colors hover:bg-[var(--surface)] focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
          >
            <span className="relative z-10 grid size-[26px] shrink-0 translate-x-[4px] place-items-center rounded-full border border-[var(--border-brand)] bg-white text-[var(--brand-orange)] shadow-sm">
              <it.icon className="size-3.5" />
            </span>
            <div className="min-w-0 flex-1">
              <div className="flex flex-wrap items-center gap-x-2 gap-y-1">
                <p className="text-sm font-medium text-[var(--navy)]">{it.title}</p>
                <StatusBadge tone={it.tone} label={it.badge} className="py-0.5 text-[10px]" />
              </div>
              <p className="mt-0.5 line-clamp-1 text-xs text-[var(--muted-text)]">{it.detail}</p>
            </div>
            <time dateTime={it.at} className="shrink-0 pt-0.5 text-[11px] text-[var(--muted-text)]">
              {timeAgo(it.at)}
            </time>
          </Link>
        </motion.li>
      ))}
    </ol>
  );
}
