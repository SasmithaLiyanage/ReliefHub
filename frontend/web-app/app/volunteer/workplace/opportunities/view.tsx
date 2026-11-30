'use client';

import { AnimatePresence, motion } from 'motion/react';
import { useMemo, useState } from 'react';
import { Compass, Search } from 'lucide-react';
import { cn } from '@/lib/utils';
import { useOpportunities } from '@/components/user-portal/queries';
import { fadeUp, Page, PageHeader, Panel } from '@/components/user-portal/ui';
import { ListState, OpportunityCard, RestrictionBanner, WorkplaceGate } from '@/components/volunteer-workplace/workplace-ui';

type Filter = 'all' | 'skills' | 'nearby';
const FILTERS: [Filter, string][] = [
  ['all', 'All'],
  ['skills', 'Matches my skills'],
  ['nearby', 'Within my travel range'],
];

function Opportunities() {
  const query = useOpportunities();
  const [filter, setFilter] = useState<Filter>('all');
  const [q, setQ] = useState('');

  const items = useMemo(() => {
    const term = q.trim().toLowerCase();
    return (query.data?.items ?? []).filter((o) => {
      if (filter === 'skills' && !(o.skillMatch && o.requiredSkill)) return false;
      if (filter === 'nearby' && !o.withinTravelRange) return false;
      if (!term) return true;
      return [o.title, o.description, o.crisisName, o.location?.district, o.requiredSkill]
        .filter(Boolean)
        .some((v) => v!.toLowerCase().includes(term));
    });
  }, [query.data, filter, q]);

  return (
    <>
      {query.data && <RestrictionBanner restriction={query.data.restriction} />}
      <Panel bodyClassName="p-4 sm:p-6">
        <motion.div variants={fadeUp} className="mb-5 flex flex-col gap-3 lg:flex-row lg:items-center lg:justify-between">
          <div role="tablist" aria-label="Filter opportunities" className="inline-flex w-fit flex-wrap rounded-xl bg-[var(--surface)] p-1">
            {FILTERS.map(([id, label]) => (
              <button
                key={id}
                type="button"
                role="tab"
                aria-selected={filter === id}
                onClick={() => setFilter(id)}
                className={cn(
                  'relative h-9 rounded-lg px-3.5 text-sm font-medium transition-colors',
                  filter === id ? 'text-[var(--navy)]' : 'text-[var(--muted-text)] hover:text-[var(--navy)]',
                )}
              >
                {filter === id && (
                  <motion.span
                    layoutId="opp-filter"
                    className="absolute inset-0 rounded-lg bg-white shadow-sm"
                    transition={{ type: 'spring', stiffness: 420, damping: 36 }}
                  />
                )}
                <span className="relative">{label}</span>
              </button>
            ))}
          </div>
          <div className="relative w-full lg:max-w-xs">
            <label htmlFor="opp-search" className="sr-only">
              Search opportunities
            </label>
            <Search className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
            <input
              id="opp-search"
              type="search"
              value={q}
              onChange={(e) => setQ(e.target.value)}
              placeholder="Search by task, place or skill…"
              className="h-10 w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] pl-10 pr-3 text-sm text-[var(--navy)] outline-none transition-[background-color,border-color,box-shadow] placeholder:text-[var(--muted-text)]/80 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12"
            />
          </div>
        </motion.div>

        <ListState
          query={query}
          items={items}
          empty={{
            icon: Compass,
            title: query.data?.items.length ? 'No opportunities match these filters' : 'No open opportunities right now',
            description: query.data?.items.length
              ? 'Try another filter or clear your search.'
              : 'When coordinators post tasks that still need volunteers, they will appear here for you to review.',
          }}
        >
          {(rows) => (
            <>
              <p className="mb-3 text-sm text-[var(--muted-text)]" aria-live="polite">
                {rows.length} {rows.length === 1 ? 'opportunity' : 'opportunities'}
              </p>
              <ul className="grid gap-3 xl:grid-cols-2">
                <AnimatePresence initial={false}>
                  {rows.map((o, i) => (
                    <OpportunityCard key={o.taskId} opp={o} index={i} canAccept={!!query.data?.canAccept} />
                  ))}
                </AnimatePresence>
              </ul>
            </>
          )}
        </ListState>
      </Panel>
    </>
  );
}

export default function OpportunitiesView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Volunteer Workplace"
        title="Available Opportunities"
        description="Open volunteer tasks in your community. Review each one and choose what you can commit to — nothing is assigned to you automatically."
      />
      <WorkplaceGate>{() => <Opportunities />}</WorkplaceGate>
    </Page>
  );
}
