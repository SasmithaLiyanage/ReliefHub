'use client';

import { useMemo, useState } from 'react';
import type { AssistanceRequest } from '@/lib/ops/types';
import { cn } from '@/lib/utils';
import { PriorityBadge, CategoryIcon } from '@/components/shared/badges';
import {
  AlertCircle, Flame, MapPin, Search, Sparkles, Users,
} from 'lucide-react';
import { Input } from '@/components/ui/input';

interface CrisisControlPanelProps {
  requests: AssistanceRequest[];
  selectedRequestId: string | null;
  onSelectRequest: (id: string) => void;
}

export function CrisisControlPanel({
  requests,
  selectedRequestId,
  onSelectRequest,
}: CrisisControlPanelProps) {
  const [search, setSearch] = useState('');
  const [selectedPriority, setSelectedPriority] = useState<string>('all');

  const criticalCount = useMemo(
    () => requests.filter((r) => r.priority === 'critical').length,
    [requests]
  );

  const filteredRequests = useMemo(() => {
    return requests.filter((req) => {
      if (search) {
        const query = search.toLowerCase();
        const matchesName = (req.citizenName || '').toLowerCase().includes(query);
        const matchesTitle = (req.title || '').toLowerCase().includes(query);
        const matchesRef = (req.referenceNumber || req.id).toLowerCase().includes(query);
        const matchesDesc = (req.description || '').toLowerCase().includes(query);
        const matchesDist = (req.location?.district || '').toLowerCase().includes(query);
        if (!matchesName && !matchesTitle && !matchesRef && !matchesDesc && !matchesDist) return false;
      }
      if (selectedPriority !== 'all' && req.priority !== selectedPriority) return false;
      return true;
    });
  }, [requests, search, selectedPriority]);

  return (
    <div className="flex h-full flex-col border-r border-border bg-card">
      <div className="space-y-3 border-b border-border p-3.5">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="flex items-center gap-2 font-heading text-base font-bold text-foreground">
              <span>Incident Queue</span>
              <span className="rounded-full bg-primary/10 px-2 py-0.5 text-xs font-semibold text-primary">
                {requests.length}
              </span>
            </h2>
            <p className="mt-0.5 text-xs text-muted-foreground">
              Real-time triage & intake stream
            </p>
          </div>

          {criticalCount > 0 && (
            <div className="flex items-center gap-1.5 rounded-lg border border-red-500/20 bg-red-500/10 px-2.5 py-1 text-xs font-semibold text-red-600 dark:text-red-400">
              <Flame className="size-3.5 animate-pulse text-red-500" />
              <span>{criticalCount} Critical</span>
            </div>
          )}
        </div>

        <div className="relative">
          <Search className="pointer-events-none absolute top-1/2 left-2.5 size-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            placeholder="Search reference, citizen, district..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            className="h-8 bg-[var(--surface)] pl-8 text-xs"
          />
        </div>

        <div className="custom-scrollbar flex items-center gap-1 overflow-x-auto pb-0.5 text-xs">
          {[
            { id: 'all', label: 'All' },
            { id: 'critical', label: 'Critical' },
            { id: 'high', label: 'High' },
            { id: 'medium', label: 'Med' },
            { id: 'low', label: 'Low' },
          ].map((pill) => (
            <button
              key={pill.id}
              type="button"
              onClick={() => setSelectedPriority(pill.id)}
              className={cn(
                'rounded-lg px-2.5 py-1 text-xs font-medium whitespace-nowrap transition-colors',
                selectedPriority === pill.id
                  ? 'bg-foreground text-background shadow-xs'
                  : 'bg-[var(--surface)] text-muted-foreground hover:text-foreground'
              )}
            >
              {pill.label}
            </button>
          ))}
        </div>
      </div>

      <div className="custom-scrollbar flex-1 space-y-2 overflow-y-auto p-2.5">
        {filteredRequests.length === 0 ? (
          <div className="flex flex-col items-center justify-center p-8 text-center text-muted-foreground">
            <AlertCircle className="mb-2 size-8 opacity-40" />
            <p className="text-sm font-medium">No matching incidents found</p>
            <p className="mt-1 text-xs">Try clearing filters or changing the crisis scope.</p>
          </div>
        ) : (
          filteredRequests.map((req) => {
            const isSelected = selectedRequestId === req.id;
            const isCritical = req.priority === 'critical';

            return (
              <div
                key={req.id}
                onClick={() => onSelectRequest(req.id)}
                className={cn(
                  'group relative cursor-pointer rounded-xl border p-3 transition-all duration-200',
                  isSelected
                    ? 'border-[var(--brand-orange)] bg-[color-mix(in_srgb,var(--brand-orange)_8%,var(--card))] shadow-sm ring-1 ring-[var(--brand-orange)]/40'
                    : 'border-border bg-card hover:border-foreground/25 hover:bg-[var(--surface)]',
                  isCritical && !isSelected && 'border-l-4 border-l-[var(--priority-critical)]'
                )}
              >
                <div className="flex items-center justify-between gap-1">
                  <div className="flex items-center gap-1.5">
                    <PriorityBadge priority={req.priority} size="sm" />
                    <span className="font-mono text-[11px] font-semibold text-muted-foreground">
                      {req.referenceNumber}
                    </span>
                  </div>
                  <CategoryIcon category={req.category} showLabel />
                </div>

                <div className="mt-2 flex items-baseline justify-between gap-2">
                  <h4 className="truncate text-xs font-bold text-foreground transition-colors group-hover:text-[var(--brand-orange)]">
                    {req.citizenName || req.title}
                  </h4>
                  {req.householdSize ? (
                    <div className="flex shrink-0 items-center gap-1 text-[11px] text-muted-foreground">
                      <Users className="size-3" />
                      <span>{req.householdSize}</span>
                    </div>
                  ) : null}
                </div>

                <p className="mt-1 line-clamp-2 text-xs leading-relaxed text-muted-foreground">
                  {req.description}
                </p>

                <div className="mt-2.5 flex items-center justify-between border-t border-border/60 pt-2 text-[11px] text-muted-foreground">
                  <div className="flex items-center gap-1 truncate">
                    <MapPin className="size-3 shrink-0 text-muted-foreground" />
                    <span className="truncate">{req.location?.district || req.location?.address || 'Sri Lanka'}</span>
                  </div>

                  <div className="flex shrink-0 items-center gap-2">
                    {req.aiRecommendation && (
                      <span className="flex items-center gap-0.5 rounded bg-[var(--ai-surface)] px-1.5 py-0.5 font-mono text-[10px] font-semibold text-[var(--ai-foreground)] ring-1 ring-inset ring-[var(--ai-border)]">
                        <Sparkles className="size-2.5 text-[var(--ai)]" />
                        {Math.round(req.aiRecommendation.confidence > 1 ? req.aiRecommendation.confidence : req.aiRecommendation.confidence * 100)}%
                      </span>
                    )}
                    {req.duplicateFlags && req.duplicateFlags.length > 0 && (
                      <span className="rounded bg-[color-mix(in_srgb,var(--priority-medium)_18%,var(--card))] px-1.5 py-0.5 text-[9px] font-bold text-[color-mix(in_srgb,var(--priority-medium)_48%,black)] dark:text-[color-mix(in_srgb,var(--priority-medium)_45%,white)]">
                        DUP
                      </span>
                    )}
                  </div>
                </div>
              </div>
            );
          })
        )}
      </div>
    </div>
  );
}
