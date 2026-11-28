'use client';

// Case detail + every staff action the backend exposes for an assistance request.
// Transitions follow the server state machine (AssistanceRequestService); the server
// re-validates each one, so a stale view can only produce a 409 toast, never bad data.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import {
  ArrowUpRight,
  Check,
  CircleSlash,
  GitMerge,
  History,
  Loader2,
  MapPin,
  Paperclip,
  Sparkles,
  UserPlus,
  X,
  XCircle,
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { ai, requests } from '@/lib/ops/api';
import type { AssistanceRequest, DecisionAction, Priority, RequestStatus } from '@/lib/ops/types';
import {
  ConfirmDialog,
  DataState,
  DetailSheet,
  Field,
  FormDialog,
  KV,
  Meter,
  NativeSelect,
  Pill,
  SectionTitle,
  TextArea,
  TextInput,
  fmtAgo,
  fmtDate,
  humanize,
  opts,
  useOpsMutation,
} from './kit';

/** Staff transitions available through PUT /requests/{id}/status (dedicated endpoints handle the rest). */
export const NEXT_STATUS: Partial<Record<RequestStatus, RequestStatus[]>> = {
  submitted: ['underreview'],
  underreview: ['verified'],
  verified: ['approved'],
  approved: ['allocated'],
  allocated: ['dispatched'],
  dispatched: ['delivered'],
  escalated: ['approved', 'allocated', 'dispatched'],
};
const CAN_ESCALATE: RequestStatus[] = ['approved', 'allocated', 'dispatched'];
const CAN_REJECT: RequestStatus[] = ['submitted', 'underreview', 'verified', 'approved', 'allocated'];
const CAN_MERGE: RequestStatus[] = ['underreview', 'verified', 'approved', 'allocated', 'escalated'];
const CAN_CLOSE: RequestStatus[] = ['submitted', 'underreview', 'verified', 'approved', 'allocated', 'dispatched', 'escalated', 'delivered'];
export const OPEN_STATUSES: RequestStatus[] = ['submitted', 'underreview', 'verified', 'approved', 'allocated', 'dispatched', 'escalated'];

const statusLabel = (s: string) => (s === 'underreview' ? 'Under Review' : humanize(s));

export function RequestDetailSheet({
  requestId,
  onOpenChange,
  mergeCandidates = [],
}: {
  requestId: string | null;
  onOpenChange: (open: boolean) => void;
  mergeCandidates?: AssistanceRequest[];
}) {
  const { user } = useAuth();
  const role = user?.role;
  const canManage = allows(role, 'manageRequests');
  const canMerge = allows(role, 'approveCritical');
  const canReviewAi = allows(role, 'reviewAi');

  const [timedOutForId, setTimedOutForId] = React.useState<string | null>(null);
  const pollStartedAtRef = React.useRef<{ id: string | null; at: number }>({ id: null, at: 0 });

  const q = useQuery({
    queryKey: ['ops', 'requests', 'detail', requestId],
    queryFn: () => requests.get(requestId!),
    enabled: !!requestId,
    refetchInterval: (query) => {
      const data = query.state.data;
      if (!data || data.aiStatus !== 'analysing') return false;
      if (pollStartedAtRef.current.id !== data.id) {
        pollStartedAtRef.current = { id: data.id, at: Date.now() };
      }
      if (Date.now() - pollStartedAtRef.current.at >= 30_000) {
        return false;
      }
      return 3_000;
    },
  });
  const r = q.data;
  const rId = r?.id;
  const rAiStatus = r?.aiStatus;
  const pollTimedOut = !!rId && rAiStatus === 'analysing' && timedOutForId === rId;

  React.useEffect(() => {
    if (!rId || rAiStatus !== 'analysing') return;
    if (pollStartedAtRef.current.id !== rId) {
      pollStartedAtRef.current = { id: rId, at: Date.now() };
    }
    const remaining = Math.max(0, 30_000 - (Date.now() - pollStartedAtRef.current.at));
    const timer = window.setTimeout(() => setTimedOutForId(rId), remaining);
    return () => window.clearTimeout(timer);
  }, [rId, rAiStatus]);

  type Dialog =
    | { kind: 'status'; to: RequestStatus }
    | { kind: 'escalate' | 'reject' | 'close' | 'assign' | 'merge' }
    | { kind: 'ai'; action: DecisionAction }
    | null;
  const [dlg, setDlg] = React.useState<Dialog>(null);
  const close = () => setDlg(null);

  const setStatus = useOpsMutation(
    (v: { to: RequestStatus; note: string }) => requests.setStatus(r!.id, v.to, v.note),
    { success: (_, v) => `Case moved to ${statusLabel(v.to)}`, onSuccess: close },
  );
  const analyzeAi = useOpsMutation(
    (id: string) => ai.reanalyse(id),
    { success: 'AI analysis updated' },
  );
  const escalate = useOpsMutation((note: string) => requests.escalate(r!.id, note), { success: 'Case escalated', onSuccess: close });
  const reject = useOpsMutation((note: string) => requests.reject(r!.id, note), { success: 'Case rejected', onSuccess: close });
  const closeCase = useOpsMutation((note: string) => requests.close(r!.id, note), { success: 'Case closed', onSuccess: close });
  const assign = useOpsMutation((v: { team: string; note: string }) => requests.assign(r!.id, { team: v.team, note: v.note || undefined }), {
    success: 'Case assigned',
    onSuccess: close,
  });
  const merge = useOpsMutation((v: { target: string; reason: string }) => requests.merge(r!.id, v.target, v.reason), {
    success: 'Case merged into primary request',
    onSuccess: close,
  });
  const dup = useOpsMutation((v: { flagId: string; status: 'merged' | 'kept_separate' }) => requests.reviewDuplicate(v.flagId, v.status), {
    success: 'Duplicate flag resolved',
  });
  const decide = useOpsMutation(
    (v: { recId: string; action: DecisionAction; priority?: Priority; score?: number; reason: string }) =>
      ai.decide(v.recId, { decision: v.action, finalPriority: v.priority, finalUrgencyScore: v.score, reason: v.reason || undefined }),
    { success: (_, v) => `AI recommendation ${v.action === 'approve' ? 'approved' : v.action === 'modify' ? 'modified' : v.action + 'ed'}`, onSuccess: close },
  );

  const rec = r?.aiRecommendation;
  const recPending = rec && rec.status === 'pending';

  return (
    <DetailSheet
      open={!!requestId}
      onOpenChange={onOpenChange}
      title={r ? r.title || r.referenceNumber : 'Case'}
      description={r ? `${r.referenceNumber} · submitted ${fmtAgo(r.createdAt)} by ${r.citizenName}` : undefined}
      headerExtra={r && (
        <>
          <Pill value={r.status} />
          <Pill value={r.priority} label={`${humanize(r.priority)} priority`} />
          <Pill value={r.category} tone="gray" />
          {r.isFlaggedSuspicious && <Pill tone="red" label="Flagged suspicious" />}
          {r.duplicateOfRequestId && <Pill tone="gray" label="Merged duplicate" />}
        </>
      )}
      footer={r && canManage && (
        <div className="flex flex-wrap items-center gap-2">
          {(NEXT_STATUS[r.status] ?? []).map((to) => (
            <Button key={to} size="sm" className="gap-1.5 bg-[var(--action)] text-[var(--action-foreground)] hover:opacity-90" onClick={() => setDlg({ kind: 'status', to })}>
              <Check className="size-3.5" /> Mark {statusLabel(to)}
            </Button>
          ))}
          {OPEN_STATUSES.includes(r.status) && (
            <Button size="sm" variant="outline" className="gap-1.5" onClick={() => setDlg({ kind: 'assign' })}>
              <UserPlus className="size-3.5" /> Assign
            </Button>
          )}
          {CAN_REJECT.includes(r.status) && (
            <Button size="sm" variant="destructive" className="gap-1.5" onClick={() => setDlg({ kind: 'reject' })}>
              <XCircle className="size-3.5" /> Reject
            </Button>
          )}
        </div>
      )}
    >
      <DataState query={q} rows={6}>
        {r && (
          <>
            <div className="flex flex-wrap items-center gap-1.5">
              <Pill value={r.status} />
              <Pill value={r.priority} label={`${humanize(r.priority)} priority`} />
              <Pill value={r.category} tone="gray" />
              {r.isFlaggedSuspicious && <Pill tone="red" label="Flagged suspicious" />}
              {r.duplicateOfRequestId && <Pill tone="gray" label="Merged duplicate" />}
            </div>

            {r.description && <p className="whitespace-pre-line text-sm text-foreground">{r.description}</p>}
            {r.isFlaggedSuspicious && r.suspiciousReason && (
              <p className="rounded-lg bg-red-50 p-2.5 text-xs text-red-700 dark:bg-red-950/30 dark:text-red-300">{r.suspiciousReason}</p>
            )}

            <KV
              items={[
                ['Urgency score', r.urgencyScore != null ? Math.round(r.urgencyScore) : '—'],
                ['Household size', r.householdSize ?? '—'],
                ['Assigned to', r.assignedTo || r.assignedTeam || 'Unassigned'],
                ['Updated', fmtDate(r.updatedAt)],
                [
                  'Location',
                  <span key="l" className="inline-flex items-start gap-1">
                    <MapPin className="mt-0.5 size-3 shrink-0" />
                    {[r.location?.address, r.location?.district, r.location?.province].filter(Boolean).join(', ') ||
                      `${r.location?.lat?.toFixed(4)}, ${r.location?.lng?.toFixed(4)}`}
                  </span>,
                ],
                ['Special needs', r.specialNeeds?.length ? r.specialNeeds.join(', ') : '—'],
              ]}
            />

            {/* ── Actions ── */}
            {canManage ? (
              <div className="space-y-2">
                <SectionTitle>Actions</SectionTitle>
                <div className="flex flex-wrap gap-2">
                  {(NEXT_STATUS[r.status] ?? []).map((to) => (
                    <Button key={to} size="sm" className="gap-1.5 bg-[var(--action)] text-[var(--action-foreground)] hover:bg-[var(--action)]/90" onClick={() => setDlg({ kind: 'status', to })}>
                      <Check className="size-3.5" /> Mark {statusLabel(to)}
                    </Button>
                  ))}
                  {OPEN_STATUSES.includes(r.status) && (
                    <Button size="sm" variant="outline" className="gap-1.5" onClick={() => setDlg({ kind: 'assign' })}>
                      <UserPlus className="size-3.5" /> Assign
                    </Button>
                  )}
                  {CAN_ESCALATE.includes(r.status) && (
                    <Button size="sm" variant="outline" className="gap-1.5" onClick={() => setDlg({ kind: 'escalate' })}>
                      <ArrowUpRight className="size-3.5" /> Escalate
                    </Button>
                  )}
                  {canMerge && CAN_MERGE.includes(r.status) && (
                    <Button size="sm" variant="outline" className="gap-1.5" onClick={() => setDlg({ kind: 'merge' })}>
                      <GitMerge className="size-3.5" /> Merge
                    </Button>
                  )}
                  {CAN_REJECT.includes(r.status) && (
                    <Button size="sm" variant="destructive" className="gap-1.5" onClick={() => setDlg({ kind: 'reject' })}>
                      <XCircle className="size-3.5" /> Reject
                    </Button>
                  )}
                  {CAN_CLOSE.includes(r.status) && (
                    <Button size="sm" variant="ghost" className="gap-1.5" onClick={() => setDlg({ kind: 'close' })}>
                      <CircleSlash className="size-3.5" /> Close
                    </Button>
                  )}
                </div>
              </div>
            ) : (
              <p className="text-[11px] text-muted-foreground">Read-only — case actions require the Case Manager or Emergency Coordinator role.</p>
            )}

            {/* ── AI recommendation ── */}
            {(rec || r.aiStatus === 'analysing' || r.aiStatus === 'failed' || canReviewAi) && (
              <div className="space-y-2 rounded-xl border border-violet-500/25 bg-violet-500/5 p-3.5">
                <SectionTitle
                  actions={
                    <div className="flex items-center gap-1.5">
                      {canReviewAi && (
                        <Button
                          size="xs"
                          variant="outline"
                          disabled={analyzeAi.isPending}
                          onClick={() => analyzeAi.mutate(r.id)}
                          className="h-6 gap-1 text-[11px]"
                        >
                          {analyzeAi.isPending ? (
                            <Loader2 className="size-3 animate-spin text-violet-500" />
                          ) : (
                            <Sparkles className="size-3 text-violet-500" />
                          )}
                          {analyzeAi.isPending ? 'Analysing…' : 'Re-run AI analysis'}
                        </Button>
                      )}
                      {rec?.isFallbackRule && <Pill tone="amber" label="AI fallback" />}
                      {rec && <Pill value={rec.status} />}
                    </div>
                  }
                >
                  <span className="inline-flex items-center gap-1">
                    <Sparkles className="size-3.5 text-[var(--brand-orange)]" /> AI triage recommendation
                  </span>
                </SectionTitle>

                {!rec && r.aiStatus === 'analysing' && !pollTimedOut && (
                  <div className="flex items-center gap-2 rounded-lg border border-border/60 bg-card/80 p-2.5 text-xs text-muted-foreground">
                    <Loader2 className="size-3.5 animate-spin text-[var(--brand-orange)]" />
                    <span>Analysing request with Google Gemini AI…</span>
                  </div>
                )}

                {!rec && (r.aiStatus === 'failed' || pollTimedOut) && (
                  <p className="rounded-lg border border-amber-300/60 bg-amber-50/70 px-3 py-2 text-xs text-amber-900 dark:border-amber-800/60 dark:bg-amber-950/30 dark:text-amber-200">
                    AI unavailable, using rules
                  </p>
                )}

                {rec && (
                  <>
                    {rec.isFallbackRule && (
                      <p className="rounded-lg border border-amber-300/60 bg-amber-50/70 px-3 py-2 text-xs text-amber-900 dark:border-amber-800/60 dark:bg-amber-950/30 dark:text-amber-200">
                        AI unavailable, using rules
                      </p>
                    )}
                    <KV
                      cols={3}
                      items={[
                        ['Suggested priority', <Pill key="p" value={rec.recommendedPriority} />],
                        ['Urgency score', `${Math.round(rec.urgencyScore)} / 100`],
                        ['Confidence', `${Math.round((rec.confidence > 1 ? rec.confidence / 100 : rec.confidence) * 100)}%`],
                      ]}
                    />
                    <Meter value={rec.confidence > 1 ? rec.confidence : rec.confidence * 100} tone="orange" />
                    {rec.rationale?.length > 0 && (
                      <ul className="list-disc space-y-0.5 pl-4 text-xs text-muted-foreground">
                        {rec.rationale.map((x, i) => (
                          <li key={i}>{x}</li>
                        ))}
                      </ul>
                    )}
                    <p className="text-[10px] text-muted-foreground">
                      Model {rec.modelVersion}
                      {rec.isFallbackRule ? ' · AI fallback' : ''} · {fmtDate(rec.createdAt)}
                    </p>
                  </>
                )}
                {recPending && canReviewAi && (
                  <div className="flex flex-wrap gap-2 pt-1">
                    <Button size="sm" className="gap-1.5 bg-[var(--priority-low)] text-white hover:bg-[var(--priority-low)]/90" onClick={() => setDlg({ kind: 'ai', action: 'approve' })}>
                      <Check className="size-3.5" /> Approve
                    </Button>
                    <Button size="sm" variant="outline" onClick={() => setDlg({ kind: 'ai', action: 'modify' })}>
                      Modify
                    </Button>
                    <Button size="sm" variant="outline" onClick={() => setDlg({ kind: 'ai', action: 'defer' })}>
                      Defer
                    </Button>
                    <Button size="sm" variant="destructive" className="gap-1.5" onClick={() => setDlg({ kind: 'ai', action: 'reject' })}>
                      <X className="size-3.5" /> Reject
                    </Button>
                  </div>
                )}
                {r.humanDecision && (
                  <div className="rounded-lg bg-[var(--surface)] p-2 text-[11px] text-muted-foreground dark:bg-background">
                    {humanize(r.humanDecision.action)} by {r.humanDecision.userName} ({humanize(r.humanDecision.userRole)}) ·{' '}
                    {humanize(r.humanDecision.originalPriority)} → {humanize(r.humanDecision.finalPriority)}
                    {r.humanDecision.reason ? ` · “${r.humanDecision.reason}”` : ''}
                  </div>
                )}
              </div>
            )}

            {/* ── Duplicate flags ── */}
            {!!r.duplicateFlags?.length && (
              <div className="space-y-2">
                <SectionTitle>Possible duplicates</SectionTitle>
                {r.duplicateFlags.map((f) => (
                  <div key={f.id} className="flex flex-wrap items-center justify-between gap-2 rounded-lg border border-border p-2.5 text-xs">
                    <div>
                      <span className="font-medium">{Math.round((f.similarity > 1 ? f.similarity / 100 : f.similarity) * 100)}% similar</span>
                      <span className="text-muted-foreground"> · {f.matchedFields?.join(', ') || 'fields not reported'}</span>
                    </div>
                    {f.status === 'pending' && canManage ? (
                      <div className="flex gap-1.5">
                        <Button size="xs" variant="outline" disabled={dup.isPending} onClick={() => dup.mutate({ flagId: f.id, status: 'kept_separate' })}>
                          Keep separate
                        </Button>
                        <Button size="xs" variant="outline" disabled={dup.isPending} onClick={() => dup.mutate({ flagId: f.id, status: 'merged' })}>
                          Mark merged
                        </Button>
                      </div>
                    ) : (
                      <Pill value={f.status} />
                    )}
                  </div>
                ))}
              </div>
            )}

            {/* ── Evidence ── */}
            {!!r.evidence?.length && (
              <div className="space-y-2">
                <SectionTitle>Evidence</SectionTitle>
                <ul className="space-y-1">
                  {r.evidence.map((e) => (
                    <li key={e.id}>
                      <a
                        href={`/api/proxy/requests/${r.id}/evidence/${e.id}`}
                        target="_blank"
                        rel="noreferrer"
                        className="inline-flex items-center gap-1.5 text-xs text-[var(--brand-orange)] hover:underline"
                      >
                        <Paperclip className="size-3" /> {e.description || humanize(e.type)} · {fmtDate(e.uploadedAt)}
                      </a>
                    </li>
                  ))}
                </ul>
              </div>
            )}

            {/* ── Timeline ── */}
            <div className="space-y-2">
              <SectionTitle>
                <span className="inline-flex items-center gap-1">
                  <History className="size-3.5" /> Status history
                </span>
              </SectionTitle>
              <ol className="space-y-2 border-l border-border pl-4">
                {[...(r.statusHistory ?? [])].reverse().map((h, i) => (
                  <li key={i} className="relative text-xs">
                    <span className="absolute -left-[21px] top-1 size-2.5 rounded-full border-2 border-card bg-[var(--brand-orange)]" />
                    <div className="flex flex-wrap items-center gap-1.5">
                      <Pill value={h.status} />
                      <span className="text-muted-foreground">
                        {h.userName} · {fmtDate(h.timestamp)}
                      </span>
                    </div>
                    {h.note && <p className="mt-0.5 text-muted-foreground">{h.note}</p>}
                  </li>
                ))}
              </ol>
            </div>

            {/* ── Dialogs ── */}
            <ConfirmDialog
              open={dlg?.kind === 'status'}
              onOpenChange={(o) => !o && close()}
              title={dlg?.kind === 'status' ? `Move to ${statusLabel(dlg.to)}?` : ''}
              description="The change is recorded in the case timeline and audit log."
              noteLabel="Note"
              confirmLabel="Update status"
              pending={setStatus.isPending}
              onConfirm={(note) => dlg?.kind === 'status' && setStatus.mutate({ to: dlg.to, note })}
            />
            <ConfirmDialog
              open={dlg?.kind === 'escalate'}
              onOpenChange={(o) => !o && close()}
              title="Escalate case"
              description="Escalated cases are surfaced to the Emergency Coordinator."
              noteLabel="Reason"
              noteRequired
              confirmLabel="Escalate"
              pending={escalate.isPending}
              onConfirm={(n) => escalate.mutate(n)}
            />
            <ConfirmDialog
              open={dlg?.kind === 'reject'}
              onOpenChange={(o) => !o && close()}
              title="Reject case"
              description="The citizen is notified that the request was rejected."
              noteLabel="Reason"
              noteRequired
              confirmLabel="Reject case"
              destructive
              pending={reject.isPending}
              onConfirm={(n) => reject.mutate(n)}
            />
            <ConfirmDialog
              open={dlg?.kind === 'close'}
              onOpenChange={(o) => !o && close()}
              title="Close case"
              noteLabel="Closing note"
              confirmLabel="Close case"
              pending={closeCase.isPending}
              onConfirm={(n) => closeCase.mutate(n)}
            />
            {dlg?.kind === 'assign' && <AssignDialog open onOpenChange={(o) => !o && close()} pending={assign.isPending} onSubmit={(v) => assign.mutate(v)} />}
            {dlg?.kind === 'merge' && (
            <MergeDialog
              open
              onOpenChange={(o) => !o && close()}
              pending={merge.isPending}
              source={r}
              candidates={mergeCandidates}
              onSubmit={(v) => merge.mutate(v)}
            />
            )}
            {rec && dlg?.kind === 'ai' && (
              <AiDecisionDialog
                open
                action={dlg.action}
                onOpenChange={(o) => !o && close()}
                pending={decide.isPending}
                defaultPriority={(rec.recommendedPriority as Priority) || r.priority}
                defaultScore={Math.round(rec.urgencyScore)}
                onSubmit={(v) => decide.mutate({ recId: rec.id, action: dlg.action, ...v })}
              />
            )}
          </>
        )}
      </DataState>
    </DetailSheet>
  );
}

function AssignDialog({ open, onOpenChange, pending, onSubmit }: { open: boolean; onOpenChange: (o: boolean) => void; pending: boolean; onSubmit: (v: { team: string; note: string }) => void }) {
  const [team, setTeam] = React.useState('');
  const [note, setNote] = React.useState('');
  return (
    <FormDialog open={open} onOpenChange={onOpenChange} title="Assign case" submitLabel="Assign" pending={pending} onSubmit={() => team.trim() && onSubmit({ team: team.trim(), note: note.trim() })}>
      <Field label="Team or field unit *" htmlFor="assign-team">
        <TextInput id="assign-team" value={team} onChange={(e) => setTeam(e.target.value)} maxLength={100} required placeholder="e.g. Gampaha Field Team 2" />
      </Field>
      <Field label="Note" htmlFor="assign-note">
        <TextArea id="assign-note" value={note} onChange={(e) => setNote(e.target.value)} maxLength={500} />
      </Field>
    </FormDialog>
  );
}

function MergeDialog({
  open,
  onOpenChange,
  pending,
  source,
  candidates,
  onSubmit,
}: {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  pending: boolean;
  source: AssistanceRequest;
  candidates: AssistanceRequest[];
  onSubmit: (v: { target: string; reason: string }) => void;
}) {
  const [target, setTarget] = React.useState('');
  const [reason, setReason] = React.useState('');
  const flagged = new Set((source.duplicateFlags ?? []).map((f) => (f.requestId === source.id ? f.duplicateRequestId : f.requestId)));
  const list = candidates
    .filter((c) => c.id !== source.id && !c.duplicateOfRequestId && c.status !== 'merged' && c.status !== 'closed' && c.status !== 'rejected')
    .sort((a, b) => Number(flagged.has(b.id)) - Number(flagged.has(a.id)));
  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title="Merge into another case"
      description={`${source.referenceNumber} will be marked as a duplicate of the selected primary case.`}
      submitLabel="Merge"
      pending={pending}
      onSubmit={() => target && reason.trim() && onSubmit({ target, reason: reason.trim() })}
    >
      <Field label="Primary case *" htmlFor="merge-target">
        <NativeSelect
          id="merge-target"
          value={target}
          onChange={setTarget}
          placeholder="Select a case…"
          required
          className="w-full"
          options={list.map((c) => ({ value: c.id, label: `${flagged.has(c.id) ? '★ ' : ''}${c.referenceNumber} — ${c.title || humanize(c.category)}` }))}
        />
      </Field>
      <Field label="Reason *" htmlFor="merge-reason">
        <TextArea id="merge-reason" value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} required />
      </Field>
    </FormDialog>
  );
}

export function AiDecisionDialog({
  open,
  action,
  onOpenChange,
  pending,
  defaultPriority,
  defaultScore,
  onSubmit,
}: {
  open: boolean;
  action: DecisionAction;
  onOpenChange: (o: boolean) => void;
  pending: boolean;
  defaultPriority: Priority;
  defaultScore: number;
  onSubmit: (v: { priority?: Priority; score?: number; reason: string }) => void;
}) {
  const [priority, setPriority] = React.useState<Priority>(defaultPriority);
  const [score, setScore] = React.useState(String(defaultScore));
  const [reason, setReason] = React.useState('');
  const needsReason = action !== 'approve';
  return (
    <FormDialog
      open={open}
      onOpenChange={onOpenChange}
      title={`${humanize(action)} AI recommendation`}
      description="Your decision is stored with the recommendation and written to the AI governance audit trail."
      submitLabel={humanize(action)}
      pending={pending}
      destructive={action === 'reject'}
      onSubmit={() => {
        if (needsReason && !reason.trim()) return;
        onSubmit(action === 'modify' ? { priority, score: Number(score), reason: reason.trim() } : { reason: reason.trim() });
      }}
    >
      {action === 'modify' && (
        <div className="grid grid-cols-2 gap-3">
          <Field label="Final priority" htmlFor="ai-prio">
            <NativeSelect id="ai-prio" value={priority} onChange={(v) => setPriority(v as Priority)} options={opts(['critical', 'high', 'medium', 'low'])} className="w-full" />
          </Field>
          <Field label="Final urgency (0–100)" htmlFor="ai-score">
            <TextInput id="ai-score" type="number" min={0} max={100} value={score} onChange={(e) => setScore(e.target.value)} />
          </Field>
        </div>
      )}
      <Field label={needsReason ? 'Reason *' : 'Comment'} htmlFor="ai-reason">
        <TextArea id="ai-reason" value={reason} onChange={(e) => setReason(e.target.value)} maxLength={1000} required={needsReason} />
      </Field>
      {pending && <Loader2 className="size-4 animate-spin" />}
    </FormDialog>
  );
}
