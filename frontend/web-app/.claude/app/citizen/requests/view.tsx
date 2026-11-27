'use client';

import { useRouter, useSearchParams } from 'next/navigation';
import { AnimatePresence, LayoutGroup, motion } from 'motion/react';
import { Suspense, useMemo, useState, type FormEvent } from 'react';
import { ClipboardList, Hash, LifeBuoy, Loader2, Search, SearchX } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import { ApiError, trackRequest, type AssistanceRequest } from '@/lib/api/user-portal';
import { useMyRequests } from '@/components/user-portal/queries';
import { RequestRow } from '@/components/user-portal/requests';
import { CATEGORY, isActiveRequest, isResolvedRequest, statusMeta } from '@/components/user-portal/status';
import {
  ButtonLink,
  EmptyState,
  ErrorState,
  fadeUp,
  Page,
  PageHeader,
  Panel,
  SkeletonRows,
} from '@/components/user-portal/ui';

const FILTERS = [
  { id: 'all', label: 'All', test: () => true },
  { id: 'active', label: 'Active', test: (r: AssistanceRequest) => isActiveRequest(r.status) },
  { id: 'resolved', label: 'Resolved', test: (r: AssistanceRequest) => isResolvedRequest(r.status) },
  {
    id: 'other',
    label: 'Rejected / merged',
    test: (r: AssistanceRequest) => r.status === 'rejected' || r.status === 'merged',
  },
] as const;
type FilterId = (typeof FILTERS)[number]['id'];

function FindByReference() {
  const router = useRouter();
  const [ref, setRef] = useState('');
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const onSubmit = async (e: FormEvent) => {
    e.preventDefault();
    const value = ref.trim();
    if (!value) {
      setError('Enter a reference number, like REQ-2026-000123.');
      return;
    }
    setBusy(true);
    setError(null);
    try {
      const found = await trackRequest(value);
      router.push(`/citizen/requests/${found.id}`);
    } catch (err) {
      setError(
        err instanceof ApiError && (err.status === 404 || err.status === 403)
          ? `No request of yours matches “${value}”.`
          : err instanceof Error
            ? err.message
            : 'Something went wrong.',
      );
      setBusy(false);
    }
  };

  return (
    <form onSubmit={onSubmit} noValidate className="flex flex-col gap-2 sm:flex-row sm:items-start">
      <div className="flex-1">
        <label htmlFor="ref-search" className="sr-only">
          Reference number
        </label>
        <div className="relative">
          <Hash className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
          <input
            id="ref-search"
            value={ref}
            onChange={(e) => {
              setRef(e.target.value);
              if (error) setError(null);
            }}
            placeholder="Find by reference, e.g. REQ-2026-000123"
            aria-invalid={!!error}
            aria-describedby={error ? 'ref-error' : undefined}
            className="h-11 w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] pl-10 pr-3 font-mono text-sm text-[var(--navy)] outline-none transition placeholder:font-sans placeholder:text-[var(--muted-text)]/80 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12"
          />
        </div>
        {error && (
          <p id="ref-error" role="alert" className="mt-1.5 text-[13px] text-destructive">
            {error}
          </p>
        )}
      </div>
      <button
        type="submit"
        disabled={busy}
        className="inline-flex h-11 items-center justify-center gap-2 rounded-xl bg-[var(--navy)] px-5 text-sm font-semibold text-white transition hover:bg-[#2c2d5c] disabled:opacity-60"
      >
        {busy ? <Loader2 className="size-4 animate-spin" /> : <Search className="size-4" />}
        Find
      </button>
    </form>
  );
}

function RequestsView() {
  const params = useSearchParams();
  const router = useRouter();
  const requests = useMyRequests();
  const filter = (FILTERS.find((f) => f.id === params.get('filter'))?.id ?? 'all') as FilterId;
  const [query, setQuery] = useState(params.get('q') ?? '');

  const setFilter = (id: FilterId) => {
    const next = new URLSearchParams(params.toString());
    if (id === 'all') next.delete('filter');
    else next.set('filter', id);
    router.replace(`/citizen/requests${next.toString() ? `?${next}` : ''}`, { scroll: false });
  };

  const rows = useMemo(() => requests.data ?? [], [requests.data]);
  const counts = useMemo(
    () => Object.fromEntries(FILTERS.map((f) => [f.id, rows.filter(f.test).length])) as Record<FilterId, number>,
    [rows],
  );
  const q = query.trim().toLowerCase();
  const visible = rows
    .filter(FILTERS.find((f) => f.id === filter)!.test)
    .filter(
      (r) =>
        !q ||
        [r.title, r.referenceNumber, r.description, CATEGORY[r.category]?.label, statusMeta(r.status).label]
          .join(' ')
          .toLowerCase()
          .includes(q),
    );

  return (
    <Page>
      <PageHeader
        eyebrow="Assistance"
        title="My Requests"
        description="Track every request you've submitted and see where it is in the process."
        actions={
          <ButtonLink href="/citizen/requests/new" icon={LifeBuoy}>
            New request
          </ButtonLink>
        }
      />

      <Panel className="mb-6" title="Find a request" description="Use the reference number from your confirmation.">
        <FindByReference />
      </Panel>

      <motion.section
        variants={fadeUp}
        className="rounded-2xl border border-[var(--border-brand)] bg-white shadow-[0_1px_2px_rgba(34,35,74,0.04),0_12px_32px_-18px_rgba(34,35,74,0.18)]"
      >
        <div className="flex flex-col gap-3 border-b border-[var(--border-brand)] p-4 sm:p-5 lg:flex-row lg:items-center lg:justify-between">
          <LayoutGroup id="request-filters">
            <div
              role="tablist"
              aria-label="Filter requests"
              className="-mx-1 flex gap-1 overflow-x-auto px-1 pb-1 lg:pb-0"
            >
              {FILTERS.map((f) => {
                const on = filter === f.id;
                return (
                  <button
                    key={f.id}
                    type="button"
                    role="tab"
                    aria-selected={on}
                    onClick={() => setFilter(f.id)}
                    className={cn(
                      'relative flex h-9 shrink-0 items-center gap-2 rounded-lg px-3.5 text-sm font-medium transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40',
                      on ? 'text-white' : 'text-[var(--navy)]/65 hover:bg-[var(--surface)] hover:text-[var(--navy)]',
                    )}
                  >
                    {on && (
                      <motion.span
                        layoutId="filter-pill"
                        className="absolute inset-0 rounded-lg bg-[var(--navy)]"
                        transition={{ type: 'spring', stiffness: 420, damping: 36 }}
                      />
                    )}
                    <span className="relative">{f.label}</span>
                    {requests.data && (
                      <span
                        className={cn(
                          'relative text-xs tabular-nums',
                          on ? 'text-white/70' : 'text-[var(--muted-text)]',
                        )}
                      >
                        {counts[f.id]}
                      </span>
                    )}
                  </button>
                );
              })}
            </div>
          </LayoutGroup>
          <div className="relative w-full lg:max-w-xs">
            <label htmlFor="req-filter" className="sr-only">
              Search your requests
            </label>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
            <input
              id="req-filter"
              type="search"
              value={query}
              onChange={(e) => setQuery(e.target.value)}
              placeholder="Search title, reference, status…"
              className="h-10 w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] pl-10 pr-3 text-sm text-[var(--navy)] outline-none transition placeholder:text-[var(--muted-text)]/80 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12"
            />
          </div>
        </div>

        <div className="p-2 sm:p-3">
          {requests.isLoading ? (
            <div className="p-2">
              <SkeletonRows rows={4} />
            </div>
          ) : requests.isError ? (
            <ErrorState error={requests.error} onRetry={() => requests.refetch()} />
          ) : !rows.length ? (
            <EmptyState
              icon={ClipboardList}
              title="You haven't submitted any assistance requests yet."
              description="If you or your family need food, water, shelter, medical care or other support, let us know."
              action={
                <ButtonLink href="/citizen/requests/new" icon={LifeBuoy}>
                  Request Assistance
                </ButtonLink>
              }
            />
          ) : !visible.length ? (
            <EmptyState
              icon={SearchX}
              title="No requests match"
              description={q ? `Nothing matches “${query}” in this view.` : 'There are no requests in this view.'}
            />
          ) : (
            <motion.ul layout className="space-y-0.5">
              <AnimatePresence initial={false}>
                {visible.map((r, i) => (
                  <motion.li
                    key={r.id}
                    layout
                    initial={{ opacity: 0, y: 8 }}
                    animate={{
                      opacity: 1,
                      y: 0,
                      transition: { duration: 0.35, ease: EASE_OUT, delay: Math.min(i, 8) * 0.03 },
                    }}
                    exit={{ opacity: 0, transition: { duration: 0.15 } }}
                  >
                    <RequestRow request={r} />
                  </motion.li>
                ))}
              </AnimatePresence>
            </motion.ul>
          )}
        </div>
      </motion.section>
    </Page>
  );
}

export default function MyRequestsView() {
  return (
    <Suspense fallback={null}>
      <RequestsView />
    </Suspense>
  );
}
