'use client';

import { useState } from 'react';
import type {
  AssistanceRequest,
  InventoryItem,
  Shelter,
} from '@/lib/ops/types';
import { cn } from '@/lib/utils';
import { ConfidenceRing, PriorityBadge } from '@/components/shared/badges';
import { Pill, fmtNum, fmtPct, humanize, useOpsMutation } from '@/components/ops/kit';
import { ai } from '@/lib/ops/api';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import {
  AlertTriangle, CheckCircle2, ExternalLink, Home, Loader2, MapPin, Package, RefreshCw, Sparkles, Users, X,
} from 'lucide-react';
import { Button } from '@/components/ui/button';

interface ContextPanelProps {
  request: AssistanceRequest | null;
  onClose: () => void;
  onOpenFullModal: (requestId: string) => void;
  onApproveRequest?: (requestId: string) => void;
  approvePending?: boolean;
  canManage?: boolean;
  shelters: Shelter[];
  lowStockItems: InventoryItem[];
  kpis?: { openCases: number; avgResponseTimeHrs: number };
  pendingAiCount?: number;
}

export function ContextPanel({
  request,
  onClose,
  onOpenFullModal,
  onApproveRequest,
  approvePending,
  canManage,
  shelters,
  lowStockItems,
  kpis,
  pendingAiCount,
}: ContextPanelProps) {
  const { user } = useAuth();
  const canReviewAi = allows(user?.role, 'reviewAi');
  const [activeTab, setActiveTab] = useState<'ai' | 'details' | 'audit'>('ai');
  const [liveRec, setLiveRec] = useState<AssistanceRequest['aiRecommendation']>(null);
  const runGemini = useOpsMutation(
    (id: string) => ai.reanalyse(id),
    {
      success: 'AI analysis updated',
      onSuccess: (rec) => setLiveRec(rec),
    }
  );

  if (!request) {
    const nearFullShelters = shelters.filter(
      (s) => s.totalCapacity > 0 && s.currentOccupancy / s.totalCapacity >= 0.75
    );
    const totalCap = shelters.reduce((sum, s) => sum + (s.totalCapacity || 0), 0);
    const totalOcc = shelters.reduce((sum, s) => sum + (s.currentOccupancy || 0), 0);

    return (
      <div className="custom-scrollbar flex h-full flex-col overflow-y-auto border-l border-border bg-card p-4">
        <div className="border-b border-border pb-3">
          <h3 className="font-heading text-base font-bold text-foreground">
            Operational Summary
          </h3>
          <p className="mt-0.5 text-xs text-muted-foreground">
            Live telemetry for the selected crisis scope
          </p>
        </div>

        {/* Live Telemetry Stats */}
        <div className="mt-4 space-y-2.5 rounded-xl border border-[var(--ai-border)] bg-[var(--ai-surface)] p-3.5">
          <div className="flex items-center justify-between">
            <span className="flex items-center gap-1.5 text-xs font-semibold text-[var(--ai-foreground)]">
              <Sparkles className="size-3.5 text-[var(--ai)]" />
              Live Operations Pulse
            </span>
            <span className="rounded-full bg-emerald-500/10 px-2 py-0.5 text-[10px] font-bold text-emerald-600 dark:text-emerald-400">
              LIVE
            </span>
          </div>
          <div className="grid grid-cols-2 gap-2 text-center">
            <div className="rounded-lg border border-border bg-card p-2">
              <p className="text-[10px] text-muted-foreground">Open Cases</p>
              <p className="font-heading text-base font-bold text-foreground">
                {kpis ? fmtNum(kpis.openCases) : '—'}
              </p>
            </div>
            <div className="rounded-lg border border-border bg-card p-2">
              <p className="text-[10px] text-muted-foreground">Avg Response</p>
              <p className="font-heading text-base font-bold text-foreground">
                {kpis ? `${kpis.avgResponseTimeHrs.toFixed(1)}h` : '—'}
              </p>
            </div>
            <div className="rounded-lg border border-border bg-card p-2">
              <p className="text-[10px] text-muted-foreground">Shelter Beds</p>
              <p className="font-heading text-base font-bold text-foreground">
                {totalCap > 0 ? fmtPct((totalOcc / totalCap) * 100, 0) : '—'}
              </p>
            </div>
            <div className="rounded-lg border border-border bg-card p-2">
              <p className="text-[10px] text-muted-foreground">AI Pending</p>
              <p className="font-heading text-base font-bold text-foreground">
                {pendingAiCount !== undefined ? fmtNum(pendingAiCount) : '—'}
              </p>
            </div>
          </div>
        </div>

        {/* Real Low-Stock & Shelter Alerts */}
        <div className="mt-4 space-y-2">
          <h4 className="text-xs font-semibold tracking-wider text-foreground uppercase">
            Live Alerts ({lowStockItems.length + nearFullShelters.length})
          </h4>

          {lowStockItems.length === 0 && nearFullShelters.length === 0 && (
            <p className="rounded-xl border border-dashed border-border p-3 text-xs text-muted-foreground">
              No low-stock inventory or high-occupancy shelter alerts in this crisis scope.
            </p>
          )}

          {lowStockItems.slice(0, 4).map((item) => (
            <div key={item.id} className="rounded-xl border border-amber-500/30 bg-amber-500/5 p-3">
              <div className="flex items-start gap-2">
                <AlertTriangle className="mt-0.5 size-4 shrink-0 text-amber-500" />
                <div>
                  <p className="text-xs font-bold text-foreground">
                    {item.resourceName} Low Stock
                  </p>
                  <p className="mt-0.5 text-[11px] text-muted-foreground">
                    {item.warehouseName} · {fmtNum(item.quantityAvailable)} {item.unit} available (min {fmtNum(item.reorderLevel)}).
                  </p>
                </div>
              </div>
            </div>
          ))}

          {nearFullShelters.slice(0, 3).map((s) => (
            <div key={s.id} className="rounded-xl border border-blue-500/30 bg-blue-500/5 p-3">
              <div className="flex items-start gap-2">
                <Home className="mt-0.5 size-4 shrink-0 text-blue-500" />
                <div>
                  <p className="text-xs font-bold text-foreground">
                    {s.name} Near Capacity ({Math.round((s.currentOccupancy / s.totalCapacity) * 100)}%)
                  </p>
                  <p className="mt-0.5 text-[11px] text-muted-foreground">
                    {fmtNum(s.currentOccupancy)} / {fmtNum(s.totalCapacity)} beds occupied · {s.location?.district || 'Sri Lanka'}.
                  </p>
                </div>
              </div>
            </div>
          ))}
        </div>

        <div className="mt-auto border-t border-border pt-4 text-center">
          <p className="text-xs text-muted-foreground">
            Select any incident on the Sri Lanka map or left queue to inspect details, AI triage, or dispatch aid.
          </p>
        </div>
      </div>
    );
  }

  return (
    <div className="flex h-full flex-col border-l border-border bg-card">
      <div className="border-b border-border p-3.5">
        <div className="flex items-center justify-between">
          <div className="flex items-center gap-2">
            <PriorityBadge priority={request.priority} />
            <span className="font-mono text-xs font-bold text-muted-foreground">
              {request.referenceNumber}
            </span>
          </div>
          <button
            type="button"
            onClick={onClose}
            className="rounded-lg p-1 text-muted-foreground hover:bg-[var(--surface)] hover:text-foreground"
          >
            <X className="size-4" />
          </button>
        </div>

        <h3 className="mt-2 font-heading text-base font-bold text-foreground">
          {request.citizenName || request.title}
        </h3>
        <div className="mt-1 flex flex-wrap items-center gap-3 text-xs text-muted-foreground">
          {request.householdSize ? (
            <span className="flex items-center gap-1">
              <Users className="size-3.5" /> {request.householdSize} members
            </span>
          ) : null}
          <span className="flex items-center gap-1">
            <MapPin className="size-3.5" /> {request.location?.district || request.location?.address || 'Sri Lanka'}
          </span>
          <Pill value={request.status} label={humanize(request.status)} />
        </div>

        <div className="mt-3 flex rounded-lg bg-[var(--surface)] p-1 text-xs font-medium">
          {(['ai', 'details', 'audit'] as const).map((t) => (
            <button
              key={t}
              type="button"
              onClick={() => setActiveTab(t)}
              className={cn(
                'flex-1 rounded-md py-1 transition-colors',
                activeTab === t ? 'bg-card font-semibold text-foreground shadow-xs' : 'text-muted-foreground hover:text-foreground'
              )}
            >
              {t === 'ai' ? 'AI Triage' : t === 'details' ? 'Details' : 'History'}
            </button>
          ))}
        </div>
      </div>

      <div className="custom-scrollbar flex-1 space-y-3.5 overflow-y-auto p-3.5">
        {activeTab === 'ai' && (() => {
          const rec = liveRec && liveRec.requestId === request.id ? liveRec : request.aiRecommendation;
          return (
            <div className="space-y-3 rounded-xl border border-[var(--ai-border)] bg-[var(--ai-surface)] p-3.5">
              <div className="flex items-center justify-between gap-2">
                <div>
                  <span className="flex items-center gap-1.5 text-xs font-bold text-[var(--ai-foreground)]">
                    <Sparkles className="size-4 text-[var(--ai)]" />
                    Gemini AI Triage
                  </span>
                  {rec && (
                    <span className="mt-0.5 block text-[10px] text-muted-foreground">
                      {rec.modelVersion}{rec.isFallbackRule ? ' (fallback)' : ' (live)'}
                    </span>
                  )}
                </div>
                {rec && (
                  <ConfidenceRing value={Math.round(rec.confidence > 1 ? rec.confidence : rec.confidence * 100)} size={42} />
                )}
              </div>

              {canReviewAi && (
                <Button
                  type="button"
                  size="sm"
                  variant="outline"
                  disabled={runGemini.isPending}
                  onClick={() => runGemini.mutate(request.id)}
                  className="h-7 w-full gap-1.5 border-[var(--ai-border)] bg-card text-xs text-[var(--ai-foreground)] hover:bg-[var(--ai-surface)]"
                >
                  {runGemini.isPending ? (
                    <Loader2 className="size-3 animate-spin" />
                  ) : (
                    <RefreshCw className="size-3" />
                  )}
                  Re-run AI analysis
                </Button>
              )}

              {rec ? (
                <>
                  <div className="flex flex-wrap items-center gap-2 text-[11px]">
                    <span className="text-muted-foreground">Recommended:</span>
                    <PriorityBadge priority={(rec.recommendedPriority as 'critical' | 'high' | 'medium' | 'low') || request.priority} size="sm" />
                    <span className="font-mono text-[11px] font-semibold text-foreground">
                      {Math.round(rec.urgencyScore)}/100
                    </span>
                    {rec.isFallbackRule && <Pill tone="amber" label="AI fallback" />}
                  </div>
                  {rec.isFallbackRule && (
                    <p className="rounded-md bg-amber-50/80 px-2.5 py-1.5 text-[11px] text-amber-900 dark:bg-amber-950/30 dark:text-amber-200">
                      AI unavailable, using rules
                    </p>
                  )}
                  <div className="space-y-1">
                    <p className="text-[11px] font-semibold tracking-wider text-muted-foreground uppercase">
                      Reasoning & Evidence
                    </p>
                    {rec.rationale.map((r, i) => (
                      <p key={i} className="flex items-start gap-1.5 text-xs leading-relaxed text-foreground">
                        <span className="font-bold text-[var(--ai)]">•</span>
                        <span>{r}</span>
                      </p>
                    ))}
                  </div>

                  {rec.suggestedResources.length > 0 && (
                    <div className="space-y-1.5 rounded-lg border border-border/80 bg-card/80 p-2.5 text-xs">
                      <p className="flex items-center gap-1.5 font-semibold text-foreground">
                        <Package className="size-3.5 text-primary" />
                        Suggested Resources
                      </p>
                      {rec.suggestedResources.map((res, i) => (
                        <div key={i} className="flex items-center justify-between text-[11px] text-muted-foreground">
                          <span>{res.resourceName} ({res.quantity})</span>
                          <span className="font-mono text-foreground">{res.depotName}</span>
                        </div>
                      ))}
                    </div>
                  )}
                </>
              ) : request.aiStatus === 'analysing' ? (
                <div className="flex items-center gap-2 rounded-lg border border-border/60 bg-card/80 p-2.5 text-xs text-muted-foreground">
                  <Loader2 className="size-3.5 animate-spin text-[var(--ai)]" />
                  <span>Analysing request with Google Gemini AI…</span>
                </div>
              ) : (
                <p className="text-xs text-muted-foreground">
                  {request.aiStatus === 'failed' ? 'AI unavailable, using rules. ' : ''}
                  No AI recommendation yet. Click above to run real-time AI analysis.
                </p>
              )}
            </div>
          );
        })()}

        {activeTab === 'details' && (
          <div className="space-y-3 text-xs">
            <div className="rounded-xl border border-border bg-[var(--surface)] p-3">
              <p className="text-[11px] text-muted-foreground">Category</p>
              <p className="mt-0.5 font-semibold text-foreground">{humanize(request.category)}</p>
              <p className="mt-2 text-[11px] text-muted-foreground">Description</p>
              <p className="mt-0.5 leading-relaxed text-foreground">{request.description}</p>
            </div>
            <div className="rounded-xl border border-border bg-[var(--surface)] p-3">
              <p className="text-[11px] text-muted-foreground">Address / Coordinates</p>
              <p className="mt-0.5 text-foreground">{request.location?.address || request.location?.district || '—'}</p>
              {request.location?.lat ? (
                <p className="mt-1 font-mono text-[11px] text-muted-foreground">
                  {request.location.lat.toFixed(4)}, {request.location.lng.toFixed(4)}
                </p>
              ) : null}
            </div>
          </div>
        )}

        {activeTab === 'audit' && (
          <div className="space-y-2 text-xs">
            {request.statusHistory?.length ? (
              request.statusHistory.map((h, i) => (
                <div key={i} className="rounded-lg border border-border bg-[var(--surface)] p-2.5">
                  <div className="flex items-center justify-between">
                    <span className="font-semibold text-foreground">{humanize(h.status)}</span>
                    <span className="text-[10px] text-muted-foreground">
                      {new Date(h.timestamp).toLocaleString()}
                    </span>
                  </div>
                  <p className="mt-0.5 text-[11px] text-muted-foreground">{h.userName}</p>
                  {h.note && <p className="mt-1 text-[11px] text-foreground">{h.note}</p>}
                </div>
              ))
            ) : (
              <p className="text-xs text-muted-foreground">No status history recorded.</p>
            )}
          </div>
        )}
      </div>

      {/* Footer Actions */}
      <div className="flex flex-col gap-2 border-t border-border p-3.5">
        <Button
          type="button"
          onClick={() => onOpenFullModal(request.id)}
          className="w-full bg-[var(--action)] text-[var(--action-foreground)] hover:bg-[var(--action)]/90"
          size="sm"
        >
          <ExternalLink className="mr-1.5 size-3.5" />
          View full case
        </Button>
        {canManage && onApproveRequest && request.status !== 'approved' && (
          <Button
            type="button"
            variant="outline"
            size="sm"
            disabled={approvePending}
            onClick={() => onApproveRequest(request.id)}
            className="w-full"
          >
            <CheckCircle2 className="mr-1.5 size-3.5 text-emerald-600" />
            Quick Approve Case
          </Button>
        )}
      </div>
    </div>
  );
}
