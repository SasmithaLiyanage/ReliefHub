'use client';

import Link from 'next/link';
import { useParams } from 'next/navigation';
import { motion } from 'motion/react';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import {
  ArrowLeft,
  Ban,
  Check,
  Copy,
  FileText,
  Loader2,
  MapPin,
  MessageSquareHeart,
  ShieldCheck,
  Star,
  Users,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from '@/components/landing/config';
import {
  Dialog,
  DialogClose,
  DialogContent,
  DialogDescription,
  DialogFooter,
  DialogHeader,
  DialogTitle,
} from '@/components/ui/dialog';
import { ApiError, cancelRequest, submitFeedback, type AssistanceRequest } from '@/lib/api/user-portal';
import { qk, useRequest } from '@/components/user-portal/queries';
import { CategoryBadgeIcon, RequestTracker } from '@/components/user-portal/requests';
import { CATEGORY, formatDate, formatDateTime, PRIORITY, statusMeta } from '@/components/user-portal/status';
import { btn, EmptyState, ErrorState, fadeUp, Page, Panel, StatusBadge } from '@/components/user-portal/ui';

/* ─── Small pieces ──────────────────────────────────────────────────────── */

function CopyRef({ value }: { value: string }) {
  const [copied, setCopied] = useState(false);
  return (
    <button
      type="button"
      onClick={async () => {
        try {
          await navigator.clipboard.writeText(value);
          setCopied(true);
          window.setTimeout(() => setCopied(false), 1600);
        } catch {
          toast.error("Couldn't copy – select the reference instead.");
        }
      }}
      className="inline-flex items-center gap-1.5 rounded-lg px-2 py-1 font-mono text-xs text-[var(--navy)]/70 ring-1 ring-inset ring-[var(--border-brand)] transition hover:bg-[var(--surface)] hover:text-[var(--navy)]"
      aria-label={`Copy reference ${value}`}
    >
      {value}
      {copied ? <Check className="size-3.5 text-[var(--priority-low)]" /> : <Copy className="size-3.5" />}
    </button>
  );
}

function Detail({ icon: Icon, label, children }: { icon: typeof MapPin; label: string; children: React.ReactNode }) {
  return (
    <div className="flex gap-3">
      <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-[var(--surface)] text-[var(--navy)]/70">
        <Icon className="size-4" />
      </span>
      <div className="min-w-0">
        <dt className="text-xs text-[var(--muted-text)]">{label}</dt>
        <dd className="mt-0.5 text-sm font-medium text-[var(--navy)]">{children}</dd>
      </div>
    </div>
  );
}

/* ─── Cancel (only while "submitted", per backend state machine) ────────── */

function CancelRequest({ request }: { request: AssistanceRequest }) {
  const qc = useQueryClient();
  const [open, setOpen] = useState(false);
  const mutation = useMutation({
    mutationFn: () => cancelRequest(request.id, 'Cancelled by requester.'),
    onSuccess: (updated) => {
      qc.setQueryData(qk.request(request.id), updated);
      qc.invalidateQueries({ queryKey: qk.requests });
      setOpen(false);
      toast.success('Your request has been cancelled.');
    },
  });
  const error = mutation.error instanceof Error ? mutation.error.message : null;

  return (
    <>
      <button type="button" onClick={() => setOpen(true)} className={cn(btn.danger, 'w-full')}>
        <Ban className="size-4" /> Cancel request
      </button>
      <p className="mt-2 text-xs text-[var(--muted-text)]">
        You can cancel while your request is still waiting for review.
      </p>
      <Dialog open={open} onOpenChange={(o) => !mutation.isPending && setOpen(o)}>
        <DialogContent className="rounded-2xl sm:max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading text-lg text-[var(--navy)]">Cancel this request?</DialogTitle>
            <DialogDescription>
              {request.referenceNumber} will be closed and relief teams will no longer act on it. You can submit a new
              request at any time.
            </DialogDescription>
          </DialogHeader>
          {error && (
            <p role="alert" className="rounded-lg bg-destructive/[0.06] px-3 py-2 text-sm text-destructive">
              {error}
            </p>
          )}
          <DialogFooter className="gap-2">
            <DialogClose className={btn.secondary} disabled={mutation.isPending}>
              Keep request
            </DialogClose>
            <button
              type="button"
              onClick={() => mutation.mutate()}
              disabled={mutation.isPending}
              className={cn(btn.primary, 'bg-none bg-[var(--brand-red)]')}
            >
              {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <Ban className="size-4" />}
              Cancel request
            </button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </>
  );
}

/* ─── Feedback (POST /requests/{id}/feedback, once per request) ─────────── */

function Feedback({ request }: { request: AssistanceRequest }) {
  const [rating, setRating] = useState(0);
  const [hover, setHover] = useState(0);
  const [comment, setComment] = useState('');
  const [done, setDone] = useState(false);
  const mutation = useMutation({
    mutationFn: () => submitFeedback(request.id, rating, comment.trim() || undefined),
    onSuccess: () => {
      setDone(true);
      toast.success('Thank you for your feedback.');
    },
    onError: (e) => {
      if (e instanceof ApiError && e.status === 409) setDone(true);
    },
  });

  if (done) {
    return (
      <motion.div initial={{ opacity: 0, scale: 0.97 }} animate={{ opacity: 1, scale: 1 }} className="text-center">
        <span className="mx-auto grid size-12 place-items-center rounded-2xl bg-[var(--priority-low)]/12 text-[var(--priority-low)]">
          <Check className="size-6" />
        </span>
        <p className="mt-3 font-heading text-sm font-semibold text-[var(--navy)]">Feedback received</p>
        <p className="mt-1 text-xs text-[var(--muted-text)]">Thank you for helping us improve relief delivery.</p>
      </motion.div>
    );
  }

  const shown = hover || rating;
  const labels = ['', 'Poor', 'Fair', 'Good', 'Very good', 'Excellent'];
  return (
    <form
      onSubmit={(e) => {
        e.preventDefault();
        if (rating) mutation.mutate();
      }}
    >
      <fieldset>
        <legend className="text-sm text-[var(--navy)]/80">How was the assistance you received?</legend>
        <div className="mt-3 flex items-center gap-1" onMouseLeave={() => setHover(0)}>
          {[1, 2, 3, 4, 5].map((n) => (
            <label key={n} className="cursor-pointer" onMouseEnter={() => setHover(n)}>
              <input
                type="radio"
                name="rating"
                value={n}
                checked={rating === n}
                onChange={() => setRating(n)}
                className="peer sr-only"
              />
              <span className="sr-only">{`${n} – ${labels[n]}`}</span>
              <Star
                aria-hidden
                className={cn(
                  'size-7 rounded transition-all duration-200 peer-focus-visible:ring-2 peer-focus-visible:ring-[var(--brand-orange)]/50',
                  n <= shown
                    ? 'scale-110 fill-[var(--priority-medium)] text-[var(--priority-medium)]'
                    : 'text-[var(--navy)]/20',
                )}
              />
            </label>
          ))}
          <span className="ml-2 text-xs font-medium text-[var(--muted-text)]" aria-live="polite">
            {labels[shown]}
          </span>
        </div>
      </fieldset>
      <label htmlFor="fb-comment" className="mt-4 block text-sm text-[var(--navy)]/80">
        Comments <span className="text-[var(--muted-text)]">(optional)</span>
      </label>
      <textarea
        id="fb-comment"
        value={comment}
        onChange={(e) => setComment(e.target.value)}
        maxLength={2000}
        rows={3}
        className="mt-1.5 w-full resize-none rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] px-3.5 py-2.5 text-sm text-[var(--navy)] outline-none transition focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12"
      />
      {mutation.error && !(mutation.error instanceof ApiError && mutation.error.status === 409) && (
        <p role="alert" className="mt-2 text-[13px] text-destructive">
          {(mutation.error as Error).message}
        </p>
      )}
      <button type="submit" disabled={!rating || mutation.isPending} className={cn(btn.primary, 'mt-4 w-full')}>
        {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <MessageSquareHeart className="size-4" />}
        Send feedback
      </button>
    </form>
  );
}

/* ─── Page ──────────────────────────────────────────────────────────────── */

export default function RequestDetailView() {
  const { id } = useParams<{ id: string }>();
  const query = useRequest(id);
  const r = query.data;

  const back = (
    <Link
      href="/citizen/requests"
      className="group mb-5 inline-flex items-center gap-2 rounded-lg text-sm font-medium text-[var(--navy)]/70 transition-colors hover:text-[var(--navy)]"
    >
      <ArrowLeft className="size-4 transition-transform group-hover:-translate-x-0.5" />
      My Requests
    </Link>
  );

  if (query.isLoading) {
    return (
      <Page>
        {back}
        <div className="space-y-4" aria-busy="true" aria-label="Loading request">
          <div className="h-24 animate-pulse rounded-2xl bg-white" />
          <div className="h-40 animate-pulse rounded-2xl bg-white" />
          <div className="grid gap-4 lg:grid-cols-3">
            <div className="h-64 animate-pulse rounded-2xl bg-white lg:col-span-2" />
            <div className="h-64 animate-pulse rounded-2xl bg-white" />
          </div>
        </div>
      </Page>
    );
  }

  if (query.isError || !r) {
    const notYours = query.error instanceof ApiError && (query.error.status === 403 || query.error.status === 404);
    return (
      <Page>
        {back}
        <Panel>
          {notYours ? (
            <EmptyState
              icon={ShieldCheck}
              title="This request isn't available"
              description="It may not exist, or it belongs to another account. You can only view your own requests."
            />
          ) : (
            <ErrorState error={query.error} onRetry={() => query.refetch()} />
          )}
        </Panel>
      </Page>
    );
  }

  const meta = statusMeta(r.status);
  const cat = CATEGORY[r.category] ?? CATEGORY.other;
  const prio = PRIORITY[r.priority] ?? PRIORITY.medium;
  const history = [...(r.statusHistory ?? [])].sort((a, b) => +new Date(b.timestamp) - +new Date(a.timestamp));
  const canCancel = r.status === 'submitted';
  const canFeedback = r.status === 'delivered' || r.status === 'closed';
  const place = [r.location?.address, r.location?.district, r.location?.province].filter(Boolean).join(', ');

  return (
    <Page>
      {back}

      {/* Header */}
      <motion.header
        variants={fadeUp}
        className="mb-6 flex flex-col gap-4 sm:flex-row sm:items-start sm:justify-between"
      >
        <div className="flex min-w-0 gap-4">
          <CategoryBadgeIcon category={r.category} className="size-14 rounded-2xl" />
          <div className="min-w-0">
            <h1 className="font-heading text-2xl font-semibold leading-tight tracking-tight text-[var(--navy)] sm:text-[1.75rem]">
              {r.title || `${cat.label} assistance`}
            </h1>
            <div className="mt-2 flex flex-wrap items-center gap-2 text-xs text-[var(--muted-text)]">
              <CopyRef value={r.referenceNumber} />
              <span>Submitted {formatDate(r.createdAt)}</span>
            </div>
          </div>
        </div>
        <StatusBadge
          tone={meta.tone}
          label={meta.label}
          live={meta.live}
          className="self-start px-3 py-1.5 text-[13px]"
        />
      </motion.header>

      {/* Tracker */}
      <Panel className="mb-6" title="Request progress" description={meta.hint}>
        <RequestTracker status={r.status} />
      </Panel>

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
        <div className="min-w-0 space-y-6">
          <Panel title="Request details">
            <p className="whitespace-pre-line text-[15px] leading-relaxed text-[var(--navy)]/85">{r.description}</p>
            <dl className="mt-6 grid gap-5 border-t border-[var(--border-brand)] pt-6 sm:grid-cols-2">
              <Detail icon={cat.icon} label="Type of help">
                {cat.label}
              </Detail>
              <Detail icon={ShieldCheck} label="Priority">
                <StatusBadge tone={prio.tone} label={prio.label} className="mt-0.5" />
              </Detail>
              <Detail icon={Users} label="People in household">
                {r.householdSize ?? '—'}
              </Detail>
              <Detail icon={MapPin} label="Location">
                {place || '—'}
              </Detail>
              {!!r.specialNeeds?.length && (
                <Detail icon={ShieldCheck} label="Special needs">
                  {r.specialNeeds.join(', ')}
                </Detail>
              )}
              {(r.assignedTeam || r.assignedTo) && (
                <Detail icon={Users} label="Assigned to">
                  {r.assignedTeam ?? r.assignedTo}
                </Detail>
              )}
              {!!r.evidence?.length && (
                <Detail icon={FileText} label="Supporting files">
                  {r.evidence.length} file{r.evidence.length > 1 ? 's' : ''} attached
                </Detail>
              )}
            </dl>
          </Panel>

          <Panel title="Status history" description="Every update to your request">
            {history.length ? (
              <ol className="relative">
                <span aria-hidden className="absolute bottom-3 left-[11px] top-3 w-px bg-[var(--border-brand)]" />
                {history.map((h, i) => {
                  const m = statusMeta(h.status);
                  return (
                    <motion.li
                      key={`${h.status}-${h.timestamp}`}
                      initial={{ opacity: 0, x: -8 }}
                      animate={{ opacity: 1, x: 0 }}
                      transition={{ duration: 0.4, ease: EASE_OUT, delay: 0.1 + i * 0.06 }}
                      className="relative flex gap-4 pb-5 last:pb-0"
                    >
                      <span
                        className={cn(
                          'relative z-10 mt-0.5 grid size-6 shrink-0 place-items-center rounded-full ring-4 ring-white',
                          i === 0 ? 'brand-gradient' : 'bg-[var(--navy)]/15',
                        )}
                      >
                        <span className={cn('size-2 rounded-full', i === 0 ? 'bg-white' : 'bg-[var(--navy)]/50')} />
                      </span>
                      <div className="min-w-0 flex-1">
                        <div className="flex flex-wrap items-center gap-2">
                          <StatusBadge tone={m.tone} label={m.label} className="py-0.5" />
                          <time dateTime={h.timestamp} className="text-xs text-[var(--muted-text)]">
                            {formatDateTime(h.timestamp)}
                          </time>
                        </div>
                        {h.note && <p className="mt-1.5 text-sm text-[var(--navy)]/80">{h.note}</p>}
                      </div>
                    </motion.li>
                  );
                })}
              </ol>
            ) : (
              <p className="text-sm text-[var(--muted-text)]">No updates yet.</p>
            )}
          </Panel>
        </div>

        <div className="space-y-6">
          {canCancel && (
            <Panel title="Need to change something?">
              <CancelRequest request={r} />
            </Panel>
          )}
          {canFeedback && (
            <Panel title="Share your feedback">
              <Feedback request={r} />
            </Panel>
          )}
          <Panel title="Last updated">
            <p className="text-sm text-[var(--navy)]">{formatDateTime(r.updatedAt)}</p>
            {r.resolvedAt && (
              <p className="mt-1 text-xs text-[var(--muted-text)]">Resolved {formatDateTime(r.resolvedAt)}</p>
            )}
          </Panel>
        </div>
      </div>
    </Page>
  );
}
