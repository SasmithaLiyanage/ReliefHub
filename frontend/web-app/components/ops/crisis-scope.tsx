'use client';

// Selected crisis event shared by the TopBar switcher and every dashboard.
// The list comes from GET /api/crisis-events; the choice is remembered per browser.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { crisis } from '@/lib/ops/api';
import type { CrisisEvent } from '@/lib/ops/types';
import { useAuth } from '@/lib/auth';

const KEY = 'reliefhub.crisisScope';
const EVT = 'reliefhub:crisis-scope';

function read(): string {
  try {
    return localStorage.getItem(KEY) ?? '';
  } catch {
    return '';
  }
}

function subscribe(cb: () => void) {
  window.addEventListener(EVT, cb);
  window.addEventListener('storage', cb);
  return () => {
    window.removeEventListener(EVT, cb);
    window.removeEventListener('storage', cb);
  };
}

export function setCrisisScope(id: string) {
  try {
    localStorage.setItem(KEY, id);
  } catch {
    /* storage unavailable — selection lasts for this page only */
  }
  window.dispatchEvent(new Event(EVT));
}

export function useCrisisEvents() {
  const { isAuthenticated } = useAuth();
  return useQuery({
    queryKey: ['ops', 'crisis-events'],
    queryFn: () => crisis.list(),
    enabled: isAuthenticated,
    staleTime: 60_000,
  });
}

/**
 * `crisisId` is '' when "All crisis events" is selected.
 * `defaultCrisis` is the selected event, or the first active one — used where the API needs a crisis id.
 */
export function useCrisisScope() {
  const stored = React.useSyncExternalStore(subscribe, read, () => '');
  const q = useCrisisEvents();
  const events: CrisisEvent[] = React.useMemo(() => q.data ?? [], [q.data]);
  const valid = stored === '' || events.some((e) => e.id === stored);
  const crisisId = valid ? stored : '';
  const selected = events.find((e) => e.id === crisisId) ?? null;
  const defaultCrisis = selected ?? events.find((e) => e.isActive) ?? events[0] ?? null;
  return { crisisId, selected, defaultCrisis, events, query: q, setCrisisId: setCrisisScope };
}

export function CrisisPicker({ value, onChange, allowAll, className, id }: { value: string; onChange: (v: string) => void; allowAll?: boolean; className?: string; id?: string }) {
  const { events } = useCrisisScope();
  return (
    <select
      id={id}
      value={value}
      onChange={(e) => onChange(e.target.value)}
      className={
        'h-8 w-full rounded-lg border border-input bg-background px-2.5 text-xs outline-none focus-visible:border-ring focus-visible:ring-3 focus-visible:ring-ring/50 ' +
        (className ?? '')
      }
    >
      {allowAll ? <option value="">All crisis events</option> : <option value="">Select crisis event…</option>}
      {events.map((e) => (
        <option key={e.id} value={e.id}>
          {e.name}
          {e.isActive ? '' : ` (${e.status})`}
        </option>
      ))}
    </select>
  );
}
