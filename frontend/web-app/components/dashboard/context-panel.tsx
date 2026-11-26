'use client';

import { useState } from 'react';
import { AssistanceRequest, Shelter, ResourceDepot, Priority } from '@/types';
import { cn } from '@/lib/utils';
import {
  PriorityBadge, StatusBadge, CategoryIcon, ConfidenceRing,
  AiSuggestedBadge, KpiCard
} from '@/components/shared/badges';
import {
  Sparkles, AlertTriangle, CheckCircle2, XCircle, ArrowUpRight,
  ShieldAlert, Clock, Phone, MapPin, Users, Package, FileText,
  History, ArrowRight, ExternalLink, ThumbsUp, GitMerge, AlertCircle
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { toast } from 'sonner';

interface ContextPanelProps {
  request: AssistanceRequest | null;
  onClose: () => void;
  onApproveAi: (requestId: string) => void;
  onOverridePriority: (requestId: string, newPriority: Priority) => void;
  shelters?: Shelter[];
  depots?: ResourceDepot[];
}

export function ContextPanel({
  request,
  onClose,
  onApproveAi,
  onOverridePriority,
  shelters = [],
  depots = [],
}: ContextPanelProps) {
  const [activeTab, setActiveTab] = useState<'details' | 'ai' | 'audit'>('ai');
  const [overrideOpen, setOverrideOpen] = useState(false);

  // If no case is selected, render Operational Overview
  if (!request) {
    return (
      <div className="flex h-full flex-col border-l border-border bg-card p-4 overflow-y-auto custom-scrollbar">
        <div className="border-b border-border pb-3">
          <h3 className="font-heading text-base font-bold text-foreground">
            Operational Summary
          </h3>
          <p className="text-xs text-muted-foreground mt-0.5">
            System pulse & automated triage telemetry
          </p>
        </div>

        {/* AI Triage Performance Stats */}
        <div className="mt-4 rounded-xl border border-violet-500/20 bg-violet-500/5 p-3.5 space-y-2.5">
          <div className="flex items-center justify-between">
            <span className="flex items-center gap-1.5 text-xs font-semibold text-violet-700 dark:text-violet-300">
              <Sparkles className="size-3.5 text-violet-500" />
              AI Assistant Health
            </span>
            <span className="rounded-full bg-emerald-500/10 px-2 py-0.5 text-[10px] font-bold text-emerald-600 dark:text-emerald-400">
              ONLINE
            </span>
          </div>
          <div className="grid grid-cols-2 gap-2 text-center">
            <div className="rounded-lg bg-card p-2 border border-border">
              <p className="text-[10px] text-muted-foreground">Triage Accuracy</p>
              <p className="text-base font-bold font-heading text-foreground">94.8%</p>
            </div>
            <div className="rounded-lg bg-card p-2 border border-border">
              <p className="text-[10px] text-muted-foreground">Avg Response</p>
              <p className="text-base font-bold font-heading text-foreground">4.2 min</p>
            </div>
          </div>
          <p className="text-[11px] text-muted-foreground">
            18 requests automatically classified this hour with zero safety overrides.
          </p>
        </div>

        {/* Stockpile & Resource Alerts */}
        <div className="mt-4 space-y-2">
          <h4 className="text-xs font-semibold text-foreground uppercase tracking-wider">
            Critical Alerts & Conflicts
          </h4>

          <div className="rounded-xl border border-amber-500/30 bg-amber-500/5 p-3">
            <div className="flex items-start gap-2">
              <AlertTriangle className="size-4 text-amber-500 shrink-0 mt-0.5" />
              <div>
                <p className="text-xs font-bold text-foreground">
                  Gampaha Depot Clean Water Reserve Low
                </p>
                <p className="text-[11px] text-muted-foreground mt-0.5">
                  Remaining: 340 units. Projected exhaustion in 6 hours if flood intake rate continues.
                </p>
              </div>
            </div>
          </div>

          <div className="rounded-xl border border-blue-500/30 bg-blue-500/5 p-3">
            <div className="flex items-start gap-2">
              <ShieldAlert className="size-4 text-blue-500 shrink-0 mt-0.5" />
              <div>
                <p className="text-xs font-bold text-foreground">
                  Shelter Maligawatta Near Capacity (78%)
                </p>
                <p className="text-[11px] text-muted-foreground mt-0.5">
                  156/200 occupants. Suggest rerouting upcoming family allocations to Kelaniya Temple Grounds.
                </p>
              </div>
            </div>
          </div>
        </div>

        {/* Instructions placeholder */}
        <div className="mt-auto border-t border-border pt-4 text-center">
          <p className="text-xs text-muted-foreground">
            👈 Select any incident on the map or left queue to inspect AI reasoning, approve triage, or dispatch aid.
          </p>
        </div>
      </div>
    );
  }

  const dup = request.duplicateFlags && request.duplicateFlags.length > 0 ? request.duplicateFlags[0] : null;

  // When a case IS selected
  return (
    <div className="flex h-full flex-col border-l border-border bg-card">
      {/* ── Header ── */}
      <div className="border-b border-border p-3.5">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <PriorityBadge priority={request.priority} />
            <span className="font-mono text-xs font-bold text-muted-foreground">
              {request.referenceNumber || `#${request.id.slice(0, 8).toUpperCase()}`}
            </span>
          </div>
          <button
            onClick={onClose}
            className="rounded-lg p-1 text-muted-foreground hover:bg-[var(--surface)] hover:text-foreground"
          >
            ✕
          </button>
        </div>

        <h3 className="mt-2 text-base font-bold font-heading text-foreground">
          {request.citizenName}
        </h3>
        <div className="mt-1 flex flex-wrap items-center gap-3 text-xs text-muted-foreground">
          <span className="flex items-center gap-1">
            <Users className="size-3.5" /> {request.householdSize || 4} members
          </span>
          <span className="flex items-center gap-1">
            <MapPin className="size-3.5" /> {request.location.district || 'Western'}
          </span>
        </div>

        {/* Tab switcher */}
        <div className="mt-3 flex rounded-lg bg-[var(--surface)] p-1 text-xs font-medium">
          <button
            onClick={() => setActiveTab('ai')}
            className={cn(
              'flex-1 rounded-md py-1 transition-colors',
              activeTab === 'ai'
                ? 'bg-card text-foreground shadow-xs font-semibold'
                : 'text-muted-foreground hover:text-foreground'
            )}
          >
            AI Triage
          </button>
          <button
            onClick={() => setActiveTab('details')}
            className={cn(
              'flex-1 rounded-md py-1 transition-colors',
              activeTab === 'details'
                ? 'bg-card text-foreground shadow-xs font-semibold'
                : 'text-muted-foreground hover:text-foreground'
            )}
          >
            Details
          </button>
          <button
            onClick={() => setActiveTab('audit')}
            className={cn(
              'flex-1 rounded-md py-1 transition-colors',
              activeTab === 'audit'
                ? 'bg-card text-foreground shadow-xs font-semibold'
                : 'text-muted-foreground hover:text-foreground'
            )}
          >
            Audit Log
          </button>
        </div>
      </div>

      {/* ── Tab Content ── */}
      <div className="flex-1 overflow-y-auto p-3.5 space-y-3.5 custom-scrollbar">
        {activeTab === 'ai' && (
          <>
            {/* AI Recommendation Summary Box */}
            <div className="rounded-xl border border-violet-500/30 bg-violet-500/5 p-3.5 space-y-3">
              <div className="flex items-center justify-between">
                <span className="flex items-center gap-1.5 text-xs font-bold text-violet-700 dark:text-violet-300">
                  <Sparkles className="size-4 text-violet-500" />
                  AI Triage Analysis
                </span>
                {request.aiRecommendation && (
                  <ConfidenceRing value={request.aiRecommendation.confidence} size={42} />
                )}
              </div>

              <div>
                <p className="text-[11px] font-semibold text-muted-foreground uppercase tracking-wider">
                  Reasoning & Evidence
                </p>
                <div className="mt-1 space-y-1">
                  {request.aiRecommendation?.rationale?.map((r, i) => (
                    <p key={i} className="text-xs text-foreground leading-relaxed flex items-start gap-1.5">
                      <span className="text-violet-500 font-bold">•</span>
                      <span>{r}</span>
                    </p>
                  )) || (
                    <p className="text-xs text-foreground leading-relaxed">
                      Urgent keywords detected: family without shelter, vulnerable dependents, rising flood level.
                    </p>
                  )}
                </div>
              </div>

              {/* Suggested Resources */}
              {request.aiRecommendation?.suggestedResources && request.aiRecommendation.suggestedResources.length > 0 && (
                <div className="rounded-lg bg-card/80 p-2.5 border border-border/80 text-xs space-y-1.5">
                  <p className="font-semibold text-foreground flex items-center gap-1.5">
                    <Package className="size-3.5 text-primary" />
                    Recommended Dispatch Matches
                  </p>
                  {request.aiRecommendation.suggestedResources.map((res, i) => (
                    <div key={i} className="flex items-center justify-between text-muted-foreground text-[11px]">
                      <span>{res.resourceName} ({res.quantity} units)</span>
                      <span className="text-foreground font-mono">{res.depotName}</span>
                    </div>
                  ))}
                </div>
              )}
            </div>

            {/* Duplicate Flag Alert */}
            {dup && (
              <div className="rounded-xl border border-amber-500/40 bg-amber-500/10 p-3 space-y-2">
                <div className="flex items-center gap-2 text-amber-700 dark:text-amber-400 font-semibold text-xs">
                  <GitMerge className="size-4" />
                  <span>Potential Duplicate Detected</span>
                </div>
                <p className="text-xs text-muted-foreground">
                  Matched with <strong className="text-foreground">{dup.duplicateRequestId}</strong> ({dup.similarity}% similarity).
                </p>
                <p className="text-[11px] text-muted-foreground italic">
                  Matched attributes: {dup.matchedFields.join(', ')}
                </p>
                <div className="flex gap-2 pt-1">
                  <Button
                    size="xs"
                    variant="outline"
                    onClick={() => toast.success(`Merged with ${dup.duplicateRequestId}`)}
                  >
                    Merge Incidents
                  </Button>
                  <Button
                    size="xs"
                    variant="ghost"
                    onClick={() => toast.info('Marked as distinct incident')}
                  >
                    Keep Distinct
                  </Button>
                </div>
              </div>
            )}

            {/* Human in the loop action buttons */}
            <div className="space-y-2 pt-2 border-t border-border">
              <p className="text-[11px] font-semibold text-muted-foreground uppercase tracking-wider">
                Human-in-the-Loop Actions
              </p>

              <Button
                className="w-full brand-gradient text-white font-medium shadow-sm hover:opacity-95"
                size="sm"
                onClick={() => {
                  onApproveAi(request.id);
                  toast.success('AI Triage classification approved and queued for dispatch!');
                }}
              >
                <ThumbsUp className="size-4 mr-1.5" />
                Approve AI Triage & Dispatch
              </Button>

              <div className="grid grid-cols-2 gap-2">
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => setOverrideOpen(!overrideOpen)}
                  className="text-xs"
                >
                  Override Priority
                </Button>
                <Button
                  variant="outline"
                  size="sm"
                  onClick={() => toast.success('Assigned to nearest Field Rescue Team')}
                  className="text-xs"
                >
                  Assign Unit
                </Button>
              </div>

              {overrideOpen && (
                <div className="rounded-lg border border-border bg-[var(--surface)] p-2.5 space-y-2 animate-in fade-in">
                  <p className="text-[11px] font-medium text-foreground">Select New Priority:</p>
                  <div className="grid grid-cols-4 gap-1">
                    {(['critical', 'high', 'medium', 'low'] as Priority[]).map((p) => (
                      <button
                        key={p}
                        onClick={() => {
                          onOverridePriority(request.id, p);
                          setOverrideOpen(false);
                          toast.warning(`Priority manually overridden to ${p.toUpperCase()}`);
                        }}
                        className="rounded px-2 py-1 text-[10px] font-bold uppercase bg-card border border-border hover:bg-primary hover:text-white transition-colors"
                      >
                        {p}
                      </button>
                    ))}
                  </div>
                </div>
              )}
            </div>
          </>
        )}

        {activeTab === 'details' && (
          <div className="space-y-3 text-xs">
            <div>
              <p className="font-semibold text-muted-foreground">Original Description</p>
              <div className="mt-1 rounded-lg bg-[var(--surface)] p-2.5 text-foreground leading-relaxed">
                {request.description}
              </div>
            </div>

            <div className="grid grid-cols-2 gap-2">
              <div className="rounded-lg border border-border p-2">
                <p className="text-muted-foreground">Category</p>
                <p className="font-semibold text-foreground capitalize">{request.category}</p>
              </div>
              <div className="rounded-lg border border-border p-2">
                <p className="text-muted-foreground">Status</p>
                <StatusBadge status={request.status} size="sm" />
              </div>
            </div>

            {request.specialNeeds && request.specialNeeds.length > 0 && (
              <div className="rounded-lg border border-border p-2.5">
                <p className="font-semibold text-muted-foreground">Special Needs & Vulnerabilities</p>
                <div className="mt-1 flex flex-wrap gap-1">
                  {request.specialNeeds.map((need, idx) => (
                    <span key={idx} className="rounded bg-rose-500/10 px-2 py-0.5 text-[10px] font-medium text-rose-600 dark:text-rose-400">
                      {need}
                    </span>
                  ))}
                </div>
              </div>
            )}

            <div>
              <p className="font-semibold text-muted-foreground">Location Coordinates</p>
              <div className="mt-1 rounded-lg border border-border p-2.5 space-y-1">
                <p className="font-medium text-foreground">{request.location.address || 'Street Location'}</p>
                <p className="text-[11px] text-muted-foreground font-mono">
                  District: {request.location.district || 'Western'} | {request.location.lat.toFixed(4)}, {request.location.lng.toFixed(4)}
                </p>
              </div>
            </div>
          </div>
        )}

        {activeTab === 'audit' && (
          <div className="space-y-3 text-xs">
            <p className="font-semibold text-muted-foreground">Chain of Custody & Audit Trail</p>
            <div className="relative pl-4 space-y-3 border-l-2 border-border ml-2">
              {request.statusHistory && request.statusHistory.length > 0 ? (
                request.statusHistory.map((entry, index) => (
                  <div key={index} className="relative">
                    <div className="absolute -left-[21px] top-1 size-2 rounded-full bg-primary" />
                    <p className="font-semibold text-foreground capitalize">{entry.status.replace('_', ' ')}</p>
                    <p className="text-[11px] text-muted-foreground">
                      By {entry.userName} {entry.note ? `— "${entry.note}"` : ''}
                    </p>
                    <span className="text-[10px] text-slate-400">
                      {new Date(entry.timestamp).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' })}
                    </span>
                  </div>
                ))
              ) : (
                <div className="relative">
                  <div className="absolute -left-[21px] top-1 size-2 rounded-full bg-violet-500" />
                  <p className="font-semibold text-foreground">AI Triage Evaluated</p>
                  <p className="text-[11px] text-muted-foreground">ReliefNet v4.1 confidence score: {request.aiRecommendation?.confidence || 92}%</p>
                </div>
              )}
            </div>
          </div>
        )}
      </div>
    </div>
  );
}
