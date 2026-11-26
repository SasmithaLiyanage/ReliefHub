'use client';

import { useState, useMemo } from 'react';
import { AssistanceRequest, Priority, RequestCategory, RequestStatus } from '@/types';
import { cn } from '@/lib/utils';
import { PriorityBadge, CategoryIcon, ConfidenceRing, AiSuggestedBadge } from '@/components/shared/badges';
import {
  Search, Filter, Flame, AlertCircle, Clock, MapPin, Users,
  ChevronRight, Sparkles, CopyCheck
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
  const [selectedCategory, setSelectedCategory] = useState<string>('all');
  const [selectedStatus, setSelectedStatus] = useState<string>('all');

  // Counts for triage overview
  const criticalCount = useMemo(
    () => requests.filter((r) => r.priority === 'critical').length,
    [requests]
  );
  const unreviewedCount = useMemo(
    () => requests.filter((r) => r.status === 'submitted' || r.status === 'under_review').length,
    [requests]
  );

  const filteredRequests = useMemo(() => {
    return requests.filter((req) => {
      if (search) {
        const query = search.toLowerCase();
        const matchesName = req.citizenName.toLowerCase().includes(query);
        const matchesRef = req.referenceNumber?.toLowerCase().includes(query) ?? false;
        const matchesId = req.id.toLowerCase().includes(query) || matchesRef;
        const matchesDesc = req.description.toLowerCase().includes(query);
        const matchesDist = req.location.district ? req.location.district.toLowerCase().includes(query) : false;
        if (!matchesName && !matchesId && !matchesDesc && !matchesDist) return false;
      }
      if (selectedPriority !== 'all' && req.priority !== selectedPriority) return false;
      if (selectedCategory !== 'all' && req.category !== selectedCategory) return false;
      if (selectedStatus !== 'all' && req.status !== selectedStatus) return false;
      return true;
    });
  }, [requests, search, selectedPriority, selectedCategory, selectedStatus]);

  return (
    <div className="flex h-full flex-col border-r border-border bg-card">
      {/* ── Header with metrics ── */}
      <div className="border-b border-border p-3.5 space-y-3">
        <div className="flex items-center justify-between">
          <div>
            <h2 className="font-heading text-base font-bold text-foreground flex items-center gap-2">
              <span>Incident Queue</span>
              <span className="rounded-full bg-primary/10 px-2 py-0.5 text-xs font-semibold text-primary">
                {requests.length}
              </span>
            </h2>
            <p className="text-xs text-muted-foreground mt-0.5">
              Real-time triage & intake stream
            </p>
          </div>

          {criticalCount > 0 && (
            <div className="flex items-center gap-1.5 rounded-lg bg-red-500/10 px-2.5 py-1 text-xs font-semibold text-red-600 dark:text-red-400 border border-red-500/20">
              <Flame className="size-3.5 animate-pulse text-red-500" />
              <span>{criticalCount} Critical</span>
            </div>
          )}
        </div>

        {/* Search bar */}
        <div className="relative">
          <Search className="pointer-events-none absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
          <Input
            placeholder="Search incident ID, citizen, district..."
            value={search}
            onChange={(e) => setSearch(e.target.value)}
            className="h-8 pl-8 text-xs bg-[var(--surface)]"
          />
        </div>

        {/* Quick Priority Filter Pills */}
        <div className="flex items-center gap-1 overflow-x-auto pb-0.5 custom-scrollbar text-xs">
          {[
            { id: 'all', label: 'All' },
            { id: 'critical', label: 'Critical' },
            { id: 'high', label: 'High' },
            { id: 'medium', label: 'Med' },
            { id: 'low', label: 'Low' },
          ].map((pill) => (
            <button
              key={pill.id}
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

      {/* ── Request Stream Cards ── */}
      <div className="flex-1 overflow-y-auto p-2.5 space-y-2 custom-scrollbar">
        {filteredRequests.length === 0 ? (
          <div className="flex flex-col items-center justify-center p-8 text-center text-muted-foreground">
            <AlertCircle className="size-8 opacity-40 mb-2" />
            <p className="text-sm font-medium">No matching incidents found</p>
            <p className="text-xs mt-1">Try clearing filters or search queries.</p>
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
                    ? 'border-[var(--brand-orange)] bg-amber-500/5 shadow-md ring-2 ring-[var(--brand-orange)]/30'
                    : 'border-border bg-card hover:border-slate-400/50 hover:bg-[var(--surface)]',
                  isCritical && !isSelected && 'border-l-4 border-l-red-500'
                )}
              >
                {/* Top row: Priority, ID, Category */}
                <div className="flex items-center justify-between gap-1">
                  <div className="flex items-center gap-1.5">
                    <PriorityBadge priority={req.priority} size="sm" />
                    <span className="font-mono text-[11px] text-muted-foreground font-semibold">
                      {req.referenceNumber || `#${req.id.slice(0, 8).toUpperCase()}`}
                    </span>
                  </div>
                  <CategoryIcon category={req.category} showLabel />
                </div>

                {/* Citizen Name & Household */}
                <div className="mt-2 flex items-baseline justify-between">
                  <h4 className="text-xs font-bold text-foreground group-hover:text-[var(--brand-orange)] transition-colors truncate">
                    {req.citizenName}
                  </h4>
                  <div className="flex items-center gap-1 text-[11px] text-muted-foreground shrink-0">
                    <Users className="size-3" />
                    <span>{req.householdSize}</span>
                  </div>
                </div>

                {/* Brief description */}
                <p className="mt-1 text-xs text-muted-foreground line-clamp-2 leading-relaxed">
                  {req.description}
                </p>

                {/* Footer metadata: location, AI confidence, timestamp */}
                <div className="mt-2.5 flex items-center justify-between border-t border-border/60 pt-2 text-[11px] text-muted-foreground">
                  <div className="flex items-center gap-1 truncate">
                    <MapPin className="size-3 shrink-0 text-slate-400" />
                    <span className="truncate">{req.location.district}</span>
                  </div>

                  <div className="flex items-center gap-2 shrink-0">
                    {req.aiRecommendation && (
                      <span className="flex items-center gap-0.5 rounded bg-violet-500/10 px-1.5 py-0.5 font-mono text-[10px] font-semibold text-violet-600 dark:text-violet-400">
                        <Sparkles className="size-2.5" />
                        {req.aiRecommendation.confidence}%
                      </span>
                    )}

                    {req.duplicateFlags && req.duplicateFlags.length > 0 && (
                      <span className="rounded bg-amber-500/15 px-1 py-0.5 text-[9px] font-bold text-amber-700 dark:text-amber-400">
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
