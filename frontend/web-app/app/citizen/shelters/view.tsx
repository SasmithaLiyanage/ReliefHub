'use client';

import { AnimatePresence, motion } from 'motion/react';
import { useState } from 'react';
import dynamic from 'next/dynamic';
import { useQuery } from '@tanstack/react-query';
import { Accessibility, Home, LayoutGrid, Map as MapIcon, MapPin, Phone, Search, SearchX, User, Users } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import { SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';
import { getActiveCrises, type Shelter } from '@/lib/api/user-portal';
import { useShelters } from '@/components/user-portal/queries';
import { SHELTER_STATUS } from '@/components/user-portal/status';

const CitizenMap = dynamic(
  () => import('@/components/map/citizen-map').then((m) => ({ default: m.CitizenMap })),
  {
    ssr: false,
    loading: () => (
      <div className="flex h-[440px] w-full items-center justify-center rounded-2xl border border-[var(--border-brand)] bg-white">
        <div className="flex flex-col items-center gap-2 text-xs text-[var(--muted-text)]">
          <div className="size-8 rounded-full border-4 border-[var(--brand-orange)] border-t-transparent animate-spin" />
          <span>Loading interactive shelter & disaster map…</span>
        </div>
      </div>
    ),
  }
);
import {
  EmptyState,
  ErrorState,
  fadeUp,
  Page,
  PageHeader,
  SkeletonRows,
  StatusBadge,
} from '@/components/user-portal/ui';

function ShelterCard({ s, index }: { s: Shelter; index: number }) {
  const meta = SHELTER_STATUS[s.status] ?? SHELTER_STATUS.open;
  const pct = s.totalCapacity > 0 ? Math.min(100, Math.round((s.currentOccupancy / s.totalCapacity) * 100)) : 0;
  const place = [s.location?.address, s.location?.district].filter(Boolean).join(', ');
  return (
    <motion.li
      layout
      initial={{ opacity: 0, y: 14 }}
      animate={{ opacity: 1, y: 0, transition: { duration: 0.45, ease: EASE_OUT, delay: Math.min(index, 8) * 0.05 } }}
      exit={{ opacity: 0, transition: { duration: 0.15 } }}
      className="group flex flex-col rounded-2xl border border-[var(--border-brand)] bg-white p-5 shadow-[0_1px_2px_rgba(34,35,74,0.04)] transition-all duration-300 hover:-translate-y-0.5 hover:shadow-[0_20px_44px_-26px_rgba(34,35,74,0.45)]"
    >
      <div className="flex items-start justify-between gap-3">
        <div className="flex min-w-0 gap-3">
          <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-[var(--navy)] text-white transition-transform duration-300 group-hover:-rotate-6">
            <Home className="size-5" />
          </span>
          <div className="min-w-0">
            <h3 className="font-heading text-base font-semibold leading-snug text-[var(--navy)]">{s.name}</h3>
            {place && (
              <p className="mt-0.5 flex items-center gap-1 text-xs text-[var(--muted-text)]">
                <MapPin className="size-3 shrink-0" />
                <span className="truncate">{place}</span>
              </p>
            )}
          </div>
        </div>
        <StatusBadge tone={meta.tone} label={meta.label} />
      </div>

      <div className="mt-5">
        <div className="flex items-baseline justify-between text-xs">
          <span className="flex items-center gap-1.5 text-[var(--muted-text)]">
            <Users className="size-3.5" /> Occupancy
          </span>
          <span className="font-medium text-[var(--navy)]">
            <strong className="font-heading text-base">{s.availableCapacity}</strong> spaces free of {s.totalCapacity}
          </span>
        </div>
        <div
          className="mt-2 h-2 overflow-hidden rounded-full bg-[var(--navy)]/[0.07]"
          role="img"
          aria-label={`${pct}% full`}
        >
          <motion.div
            className={cn(
              'h-full rounded-full',
              pct >= 90 ? 'bg-[var(--brand-red)]' : pct >= 70 ? 'bg-[var(--brand-orange)]' : 'bg-[var(--priority-low)]',
            )}
            initial={{ width: 0 }}
            animate={{ width: `${pct}%` }}
            transition={{ duration: 1, ease: EASE_OUT, delay: 0.2 }}
          />
        </div>
      </div>

      {(!!s.facilities.length || s.isAccessible) && (
        <ul className="mt-4 flex flex-wrap gap-1.5">
          {s.isAccessible && (
            <li className="inline-flex items-center gap-1 rounded-full bg-[var(--priority-low)]/12 px-2.5 py-1 text-[11px] font-medium text-[#1F7360]">
              <Accessibility className="size-3" /> Accessible
            </li>
          )}
          {s.facilities.slice(0, 5).map((f) => (
            <li
              key={f}
              className="rounded-full bg-[var(--surface)] px-2.5 py-1 text-[11px] font-medium capitalize text-[var(--navy)]/75"
            >
              {f.replace(/_/g, ' ')}
            </li>
          ))}
        </ul>
      )}

      {(s.contactPerson || s.contactPhone) && (
        <div className="mt-auto flex flex-wrap items-center justify-between gap-2 border-t border-[var(--border-brand)] pt-4 text-sm [&:not(:first-child)]:mt-5">
          <span className="flex items-center gap-1.5 text-[var(--navy)]/75">
            <User className="size-3.5" /> {s.contactPerson}
          </span>
          {s.contactPhone && (
            <a
              href={`tel:${s.contactPhone.replace(/\s/g, '')}`}
              className="inline-flex items-center gap-1.5 rounded-lg font-semibold text-[var(--navy)] transition-colors hover:text-[var(--brand-orange)]"
            >
              <Phone className="size-3.5" /> {s.contactPhone}
            </a>
          )}
        </div>
      )}
    </motion.li>
  );
}

export default function SheltersView() {
  const [district, setDistrict] = useState('');
  const [query, setQuery] = useState('');
  const [viewMode, setViewMode] = useState<'both' | 'map' | 'list'>('both');
  const shelters = useShelters(district || undefined);
  const crises = useQuery({ queryKey: ['active-crises'], queryFn: getActiveCrises });

  const q = query.trim().toLowerCase();
  const rows = (shelters.data ?? [])
    .filter((s) => !q || [s.name, s.location?.address, s.location?.district].join(' ').toLowerCase().includes(q))
    .sort(
      (a, b) =>
        (a.status === 'open' ? 0 : 1) - (b.status === 'open' ? 0 : 1) || b.availableCapacity - a.availableCapacity,
    );

  return (
    <Page>
      <PageHeader
        eyebrow="Safety"
        title="Find Shelters"
        description="Open emergency shelters, live occupancy, distance from your location, and active disaster zones."
      />

      <motion.div variants={fadeUp} className="mb-6 flex flex-col gap-3 sm:flex-row">
        <div className="relative sm:w-64">
          <label htmlFor="sh-district" className="sr-only">
            District
          </label>
          <MapPin className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
          <select
            id="sh-district"
            value={district}
            onChange={(e) => setDistrict(e.target.value)}
            className="h-11 w-full appearance-none rounded-xl border border-[var(--border-brand)] bg-white pl-10 pr-3 text-sm text-[var(--navy)] outline-none transition focus:border-[var(--brand-orange)] focus:ring-4 focus:ring-[var(--brand-orange)]/12"
          >
            <option value="">All districts</option>
            {SRI_LANKA_DISTRICTS.map((d) => (
              <option key={d.name} value={d.name}>
                {d.name}
              </option>
            ))}
          </select>
        </div>
        <div className="relative flex-1">
          <label htmlFor="sh-search" className="sr-only">
            Search shelters
          </label>
          <Search className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
          <input
            id="sh-search"
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search by name or area"
            className="h-11 w-full rounded-xl border border-[var(--border-brand)] bg-white pl-10 pr-3 text-sm text-[var(--navy)] outline-none transition focus:border-[var(--brand-orange)] focus:ring-4 focus:ring-[var(--brand-orange)]/12"
          />
        </div>

        {/* View Mode Toggle */}
        <div className="flex items-center gap-1 rounded-xl border border-[var(--border-brand)] bg-white p-1">
          <button
            type="button"
            onClick={() => setViewMode(viewMode === 'map' ? 'both' : 'map')}
            className={cn(
              'flex items-center gap-1.5 rounded-lg px-3 py-2 text-xs font-semibold transition-colors',
              viewMode === 'map' ? 'bg-[var(--navy)] text-white' : 'text-[var(--navy)] hover:bg-[var(--surface)]'
            )}
          >
            <MapIcon className="size-3.5" /> Map View
          </button>
          <button
            type="button"
            onClick={() => setViewMode(viewMode === 'list' ? 'both' : 'list')}
            className={cn(
              'flex items-center gap-1.5 rounded-lg px-3 py-2 text-xs font-semibold transition-colors',
              viewMode === 'list' ? 'bg-[var(--navy)] text-white' : 'text-[var(--navy)] hover:bg-[var(--surface)]'
            )}
          >
            <LayoutGrid className="size-3.5" /> List View
          </button>
        </div>
      </motion.div>

      {/* Interactive Citizen Map */}
      {viewMode !== 'list' && (
        <motion.div variants={fadeUp} className="mb-6">
          <CitizenMap
            shelters={rows}
            crises={crises.data ?? []}
            initialDistrict={district}
            height={viewMode === 'map' ? '580px' : '440px'}
          />
        </motion.div>
      )}

      {/* Shelter Cards List */}
      {viewMode !== 'map' && (
        <>
          {shelters.isLoading ? (
            <div className="rounded-2xl border border-[var(--border-brand)] bg-white p-5">
              <SkeletonRows rows={3} />
            </div>
          ) : shelters.isError ? (
            <div className="rounded-2xl border border-[var(--border-brand)] bg-white">
              <ErrorState error={shelters.error} onRetry={() => shelters.refetch()} />
            </div>
          ) : rows.length ? (
            <motion.ul layout className="grid gap-4 md:grid-cols-2 xl:grid-cols-3">
              <AnimatePresence initial={false}>
                {rows.map((s, i) => (
                  <ShelterCard key={s.id} s={s} index={i} />
                ))}
              </AnimatePresence>
            </motion.ul>
          ) : (
            <div className="rounded-2xl border border-[var(--border-brand)] bg-white">
              <EmptyState
                icon={SearchX}
                title={district ? `No open shelters listed in ${district}` : 'No shelters found'}
                description="Try another district, or call the disaster hotline for the nearest safe location."
              />
            </div>
          )}
        </>
      )}
    </Page>
  );
}
