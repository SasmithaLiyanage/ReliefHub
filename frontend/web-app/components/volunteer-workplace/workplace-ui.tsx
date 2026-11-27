'use client';

// Building blocks for the Volunteer Workplace (/volunteer/workplace/*).
// Everything here reads and writes the real API (lib/api/user-portal.ts).

import Link from 'next/link';
import { motion } from 'motion/react';
import { useState, type ReactNode } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import {
  AlertTriangle,
  BadgeCheck,
  CalendarClock,
  Check,
  CheckCircle2,
  Eye,
  HandHeart,
  Loader2,
  MapPin,
  Navigation,
  Play,
  ShieldAlert,
  Users,
  X,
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
import {
  acceptInvitation,
  acceptOpportunity,
  completeAssignment,
  declineInvitation,
  declineOpportunity,
  setMyVolunteerStatus,
  updateTaskStatus,
  type MyAssignment,
  type VolunteerOpportunity,
  type VolunteerProfile,
  type VolunteerRestriction,
} from '@/lib/api/user-portal';
import { qk, useVolunteerProfile } from '@/components/user-portal/queries';
import { ASSIGNMENT_STATUS, formatDate, formatDateTime, RESTRICTION, TASK_STATUS, timeAgo } from '@/components/user-portal/status';
import { btn, ButtonLink, EmptyState, ErrorState, Panel, SkeletonRows, StatusBadge } from '@/components/user-portal/ui';
import { fieldCls } from '@/components/user-portal/volunteer-ui';

/* ─── Helpers ───────────────────────────────────────────────────────────── */

export const placeOf = (l?: { address?: string | null; district?: string | null }) =>
  [l?.address, l?.district].filter(Boolean).join(', ');

export function whenRange(startIso: string, endIso: string) {
  const s = new Date(startIso);
  const e = new Date(endIso);
  const sameDay = s.toDateString() === e.toDateString();
  return sameDay
    ? `${formatDateTime(startIso)} – ${e.toLocaleTimeString('en-GB', { hour: '2-digit', minute: '2-digit' })}`
    : `${formatDateTime(startIso)} – ${formatDateTime(endIso)}`;
}

const msg = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback);

/** Refresh everything that depends on the volunteer's assignments. */
function useRefreshWorkplace() {
  const qc = useQueryClient();
  return () => {
    qc.invalidateQueries({ queryKey: qk.volunteer });
    qc.invalidateQueries({ queryKey: qk.tasks });
  };
}

/* ─── Gate: must be a registered volunteer ──────────────────────────────── */

export function WorkplaceGate({ children }: { children: (profile: VolunteerProfile) => ReactNode }) {
  const volunteer = useVolunteerProfile();
  if (volunteer.isLoading)
    return (
      <Panel>
        <SkeletonRows rows={3} />
      </Panel>
    );
  if (volunteer.isError)
    return (
      <Panel>
        <ErrorState error={volunteer.error} onRetry={() => volunteer.refetch()} />
      </Panel>
    );
  if (!volunteer.data)
    return (
      <Panel>
        <EmptyState
          icon={HandHeart}
          title="Register as a volunteer to open your workplace"
          description="Tell us your skills, area and when you can help. Your same ReliefHub account works for requesting help and volunteering."
          action={
            <ButtonLink href="/citizen/volunteer" icon={HandHeart}>
              Become a volunteer
            </ButtonLink>
          }
        />
      </Panel>
    );
  return <>{children(volunteer.data)}</>;
}

/* ─── Restriction banner (offline / pending / rejected) ─────────────────── */

export function RestrictionBanner({ restriction }: { restriction: VolunteerRestriction }) {
  const qc = useQueryClient();
  const goOnline = useMutation({
    mutationFn: () => setMyVolunteerStatus(true),
    onSuccess: (next) => {
      qc.setQueryData(qk.volunteerStatus, next);
      qc.invalidateQueries({ queryKey: qk.volunteer });
      toast.success("You're online. New opportunities can reach you.");
    },
    onError: (e) => toast.error(msg(e, 'Could not update your availability.')),
  });
  if (!restriction) return null;
  const r = RESTRICTION[restriction];
  return (
    <motion.div
      initial={{ opacity: 0, y: -6 }}
      animate={{ opacity: 1, y: 0 }}
      transition={{ duration: 0.35, ease: EASE_OUT }}
      role="status"
      className="mb-5 flex flex-col gap-3 rounded-2xl border border-[var(--priority-medium)]/30 bg-[var(--priority-medium)]/10 p-4 sm:flex-row sm:items-center sm:justify-between"
    >
      <div className="flex items-start gap-3">
        <ShieldAlert className="mt-0.5 size-5 shrink-0 text-[#8A5A00]" aria-hidden />
        <div>
          <p className="font-heading text-[15px] font-semibold text-[#6B4600]">{r.title}</p>
          <p className="text-sm text-[#6B4600]/85">{r.body}</p>
        </div>
      </div>
      {restriction === 'offline' && (
        <button type="button" onClick={() => goOnline.mutate()} disabled={goOnline.isPending} className={cn(btn.secondary, 'h-10 shrink-0')}>
          {goOnline.isPending ? <Loader2 className="size-4 animate-spin" /> : <span className="size-2 rounded-full bg-[var(--priority-low)]" />}
          Go online
        </button>
      )}
    </motion.div>
  );
}

/* ─── Small pieces ──────────────────────────────────────────────────────── */

function Meta({ icon: Icon, label, children }: { icon: typeof MapPin; label: string; children: ReactNode }) {
  return (
    <div className="flex items-center gap-1.5">
      <Icon className="size-3.5 shrink-0 text-[var(--brand-orange)]" aria-hidden />
      <dt className="sr-only">{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}

const cardCls =
  'group rounded-2xl border border-[var(--border-brand)] bg-white p-5 transition-[transform,box-shadow,border-color] duration-300 hover:-translate-y-0.5 hover:border-[var(--brand-orange)]/25 hover:shadow-[0_18px_40px_-24px_rgba(34,35,74,0.45)]';

function Confirm({
  open,
  onOpenChange,
  title,
  description,
  confirmLabel,
  pending,
  onConfirm,
  tone = 'primary',
  children,
}: {
  open: boolean;
  onOpenChange: (o: boolean) => void;
  title: string;
  description: ReactNode;
  confirmLabel: string;
  pending: boolean;
  onConfirm: () => void;
  tone?: 'primary' | 'danger';
  children?: ReactNode;
}) {
  return (
    <Dialog open={open} onOpenChange={(o) => !pending && onOpenChange(o)}>
      <DialogContent className="rounded-2xl sm:max-w-md">
        <DialogHeader>
          <DialogTitle className="font-heading text-lg text-[var(--navy)]">{title}</DialogTitle>
          <DialogDescription>{description}</DialogDescription>
        </DialogHeader>
        {children}
        <DialogFooter className="gap-2">
          <DialogClose className={btn.secondary} disabled={pending}>
            Cancel
          </DialogClose>
          <button type="button" onClick={onConfirm} disabled={pending} className={tone === 'danger' ? btn.danger : btn.primary}>
            {pending && <Loader2 className="size-4 animate-spin" />}
            {confirmLabel}
          </button>
        </DialogFooter>
      </DialogContent>
    </Dialog>
  );
}

/* ─── Opportunity card (review → accept / decline) ──────────────────────── */

export function OpportunityCard({
  opp,
  canAccept,
  index = 0,
}: {
  opp: VolunteerOpportunity;
  canAccept: boolean;
  index?: number;
}) {
  const refresh = useRefreshWorkplace();
  const [details, setDetails] = useState(false);
  const [confirm, setConfirm] = useState<null | 'accept' | 'decline'>(null);

  const accept = useMutation({
    mutationFn: () => acceptOpportunity(opp.taskId),
    onSuccess: () => {
      setConfirm(null);
      setDetails(false);
      toast.success(`You've signed up for “${opp.title}”. Find it under My Assignments.`);
      refresh();
    },
    onError: (e) => {
      setConfirm(null);
      toast.error(msg(e, 'Could not accept this opportunity.'));
      refresh();
    },
  });
  const decline = useMutation({
    mutationFn: () => declineOpportunity(opp.taskId),
    onSuccess: () => {
      setConfirm(null);
      setDetails(false);
      toast.success('Opportunity declined. It won’t be shown to you again.');
      refresh();
    },
    onError: (e) => {
      setConfirm(null);
      toast.error(msg(e, 'Could not decline this opportunity.'));
    },
  });
  const busy = accept.isPending || decline.isPending;
  const place = placeOf(opp.location);

  const meta = (
    <dl className="mt-4 flex flex-wrap gap-x-5 gap-y-2 text-xs text-[var(--navy)]/75">
      <Meta icon={CalendarClock} label="When">
        {whenRange(opp.startsAtUtc, opp.endsAtUtc)}
      </Meta>
      {place && (
        <Meta icon={MapPin} label="Location">
          {place}
        </Meta>
      )}
      {opp.distanceKm != null && (
        <Meta icon={Navigation} label="Distance">
          {opp.distanceKm.toFixed(1)} km away{!opp.withinTravelRange && ' · beyond your travel range'}
        </Meta>
      )}
      <Meta icon={Users} label="Volunteers">
        {opp.spotsRemaining} of {opp.volunteersNeeded} {opp.volunteersNeeded === 1 ? 'spot' : 'spots'} open
      </Meta>
      {opp.requiredSkill && (
        <Meta icon={BadgeCheck} label="Skill">
          {opp.requiredSkill}
        </Meta>
      )}
    </dl>
  );

  const actions = (
    <div className="flex flex-wrap items-center gap-2">
      <button type="button" onClick={() => setConfirm('decline')} disabled={busy} className={cn(btn.ghost, 'h-10')}>
        <X className="size-4" /> Decline
      </button>
      <button
        type="button"
        onClick={() => setConfirm('accept')}
        disabled={busy || !canAccept}
        title={canAccept ? undefined : 'Go online (and be verified) to accept'}
        className={cn(btn.primary, 'h-10')}
      >
        {accept.isPending ? <Loader2 className="size-4 animate-spin" /> : <Check className="size-4" />}
        Accept
      </button>
    </div>
  );

  return (
    <motion.li
      layout
      initial={{ opacity: 0, y: 12 }}
      animate={{ opacity: 1, y: 0 }}
      exit={{ opacity: 0, scale: 0.97 }}
      transition={{ duration: 0.45, ease: EASE_OUT, delay: Math.min(index, 6) * 0.05 }}
      className={cardCls}
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          {opp.crisisName && (
            <p className="mb-1 text-[11px] font-semibold uppercase tracking-[0.14em] text-[var(--brand-orange)]">
              {opp.crisisName}
            </p>
          )}
          <h3 className="font-heading text-base font-semibold text-[var(--navy)]">{opp.title}</h3>
          <p className="mt-1 line-clamp-2 text-sm text-[var(--muted-text)]">{opp.description}</p>
        </div>
        {opp.requiredSkill && (
          <StatusBadge
            tone={opp.skillMatch ? 'success' : 'neutral'}
            label={opp.skillMatch ? 'Matches your skills' : 'Skill not listed'}
          />
        )}
      </div>
      {meta}
      <div className="mt-5 flex flex-wrap items-center justify-between gap-3 border-t border-[var(--border-brand)] pt-4">
        <button type="button" onClick={() => setDetails(true)} className={cn(btn.secondary, 'h-10')}>
          <Eye className="size-4" /> View details
        </button>
        {actions}
      </div>

      {/* Details */}
      <Dialog open={details} onOpenChange={(o) => !busy && setDetails(o)}>
        <DialogContent className="max-h-[88svh] overflow-y-auto rounded-2xl sm:max-w-lg">
          <DialogHeader>
            {opp.crisisName && (
              <p className="text-[11px] font-semibold uppercase tracking-[0.14em] text-[var(--brand-orange)]">
                {opp.crisisName}
              </p>
            )}
            <DialogTitle className="font-heading text-xl text-[var(--navy)]">{opp.title}</DialogTitle>
            <DialogDescription className="whitespace-pre-line text-[15px] leading-relaxed">
              {opp.description}
            </DialogDescription>
          </DialogHeader>
          <div className="rounded-xl bg-[var(--surface)] p-4">{meta}</div>
          <p className="text-xs text-[var(--muted-text)]">Posted {timeAgo(opp.postedAtUtc)}</p>
          {!canAccept && (
            <p className="flex items-start gap-2 rounded-xl bg-[var(--priority-medium)]/10 px-3.5 py-2.5 text-[13px] text-[#8A5A00]">
              <AlertTriangle className="mt-0.5 size-3.5 shrink-0" />
              You can review this opportunity, but you need to be online and verified to accept it.
            </p>
          )}
          <DialogFooter className="gap-2 sm:justify-between">{actions}</DialogFooter>
        </DialogContent>
      </Dialog>

      <Confirm
        open={confirm === 'accept'}
        onOpenChange={(o) => !o && setConfirm(null)}
        title="Accept this opportunity?"
        description={
          <>
            You&apos;re committing to help with “{opp.title}” on {whenRange(opp.startsAtUtc, opp.endsAtUtc)}. It will be
            added to your active assignments.
          </>
        }
        confirmLabel="Accept opportunity"
        pending={accept.isPending}
        onConfirm={() => accept.mutate()}
      />
      <Confirm
        open={confirm === 'decline'}
        onOpenChange={(o) => !o && setConfirm(null)}
        title="Decline this opportunity?"
        description="It will be removed from your list. Coordinators can still see that you declined."
        confirmLabel="Decline"
        tone="danger"
        pending={decline.isPending}
        onConfirm={() => decline.mutate()}
      />
    </motion.li>
  );
}

/* ─── Assignment card (invitation / active / completed) ─────────────────── */

export function AssignmentCard({
  a,
  canAccept = true,
  index = 0,
}: {
  a: MyAssignment;
  canAccept?: boolean;
  index?: number;
}) {
  const refresh = useRefreshWorkplace();
  const [confirm, setConfirm] = useState<null | 'accept' | 'decline' | 'complete'>(null);
  const [hours, setHours] = useState('2');
  const hoursNum = Number(hours);
  const hoursValid = Number.isFinite(hoursNum) && hoursNum >= 0.1 && hoursNum <= 240;

  const run = (fn: () => Promise<unknown>, ok: string, fail: string) => ({
    mutationFn: fn,
    onSuccess: () => {
      setConfirm(null);
      toast.success(ok);
      refresh();
    },
    onError: (e: unknown) => {
      setConfirm(null);
      toast.error(msg(e, fail));
      refresh();
    },
  });

  const accept = useMutation(run(() => acceptInvitation(a.id), 'Invitation accepted. It’s now in your active assignments.', 'Could not accept the invitation.'));
  const decline = useMutation(run(() => declineInvitation(a.id), 'Invitation declined.', 'Could not decline the invitation.'));
  const start = useMutation(run(() => updateTaskStatus(a.taskId, 'in_progress'), 'Marked as in progress.', 'Could not update the task.'));
  const complete = useMutation(run(() => completeAssignment(a.id, hoursNum), 'Great work! Your contribution has been recorded.', 'Could not complete the assignment.'));
  const busy = accept.isPending || decline.isPending || start.isPending || complete.isPending;

  const isInvite = a.status === 'offered';
  const isActive = a.status === 'accepted';
  const st = isActive && a.taskStatus === 'in_progress' ? TASK_STATUS.in_progress : ASSIGNMENT_STATUS[a.status];
  const place = placeOf(a.location);

  return (
    <motion.li
      layout
      initial={{ opacity: 0, y: 12 }}
      animate={{ opacity: 1, y: 0 }}
      exit={{ opacity: 0, scale: 0.97 }}
      transition={{ duration: 0.45, ease: EASE_OUT, delay: Math.min(index, 6) * 0.05 }}
      className={cardCls}
    >
      <div className="flex flex-wrap items-start justify-between gap-3">
        <div className="min-w-0">
          {a.crisisName && (
            <p className="mb-1 text-[11px] font-semibold uppercase tracking-[0.14em] text-[var(--brand-orange)]">
              {a.crisisName}
            </p>
          )}
          <h3 className="font-heading text-base font-semibold text-[var(--navy)]">{a.title}</h3>
          <p className="mt-1 line-clamp-2 text-sm text-[var(--muted-text)]">{a.description}</p>
        </div>
        <StatusBadge tone={st.tone} label={st.label} live={isInvite || a.taskStatus === 'in_progress'} />
      </div>
      <dl className="mt-4 flex flex-wrap gap-x-5 gap-y-2 text-xs text-[var(--navy)]/75">
        <Meta icon={CalendarClock} label="When">
          {whenRange(a.startsAtUtc, a.endsAtUtc)}
        </Meta>
        {place && (
          <Meta icon={MapPin} label="Location">
            {place}
          </Meta>
        )}
        {a.requiredSkill && (
          <Meta icon={BadgeCheck} label="Skill">
            {a.requiredSkill}
          </Meta>
        )}
        {a.status === 'completed' && (
          <Meta icon={CheckCircle2} label="Completed">
            {a.completedAtUtc ? formatDate(a.completedAtUtc) : 'Completed'}
            {a.hoursWorked != null && ` · ${a.hoursWorked} h`}
          </Meta>
        )}
        {isInvite && (
          <Meta icon={HandHeart} label="Invited">
            Invited {timeAgo(a.offeredAtUtc)}
          </Meta>
        )}
      </dl>

      {(isInvite || isActive) && (
        <div className="mt-5 flex flex-wrap justify-end gap-2 border-t border-[var(--border-brand)] pt-4">
          {isInvite && (
            <>
              <button type="button" onClick={() => setConfirm('decline')} disabled={busy} className={cn(btn.ghost, 'h-10')}>
                <X className="size-4" /> Decline
              </button>
              <button
                type="button"
                onClick={() => setConfirm('accept')}
                disabled={busy || !canAccept}
                title={canAccept ? undefined : 'Go online to accept'}
                className={cn(btn.primary, 'h-10')}
              >
                <Check className="size-4" /> Accept
              </button>
            </>
          )}
          {isActive && a.taskStatus !== 'in_progress' && (
            <button type="button" onClick={() => start.mutate()} disabled={busy} className={cn(btn.secondary, 'h-10')}>
              {start.isPending ? <Loader2 className="size-4 animate-spin" /> : <Play className="size-4" />}
              Start
            </button>
          )}
          {isActive && (
            <button type="button" onClick={() => setConfirm('complete')} disabled={busy} className={cn(btn.primary, 'h-10')}>
              <CheckCircle2 className="size-4" /> Mark complete
            </button>
          )}
        </div>
      )}

      <Confirm
        open={confirm === 'accept'}
        onOpenChange={(o) => !o && setConfirm(null)}
        title="Accept this invitation?"
        description={<>A coordinator invited you to “{a.title}”. Accepting adds it to your active assignments.</>}
        confirmLabel="Accept invitation"
        pending={accept.isPending}
        onConfirm={() => accept.mutate()}
      />
      <Confirm
        open={confirm === 'decline'}
        onOpenChange={(o) => !o && setConfirm(null)}
        title="Decline this invitation?"
        description="The coordinator will be able to offer the task to someone else."
        confirmLabel="Decline"
        tone="danger"
        pending={decline.isPending}
        onConfirm={() => decline.mutate()}
      />
      <Confirm
        open={confirm === 'complete'}
        onOpenChange={(o) => !o && setConfirm(null)}
        title={`Complete “${a.title}”`}
        description="Log the hours you worked so coordinators can recognise your contribution."
        confirmLabel="Complete assignment"
        pending={complete.isPending}
        onConfirm={() => hoursValid && complete.mutate()}
      >
        <div>
          <label htmlFor={`hours-${a.id}`} className="text-sm font-medium text-[var(--navy)]">
            Hours worked
          </label>
          <input
            id={`hours-${a.id}`}
            type="number"
            min={0.1}
            max={240}
            step={0.5}
            value={hours}
            onChange={(e) => setHours(e.target.value)}
            aria-invalid={!hoursValid}
            className={cn(fieldCls, 'mt-2 h-11')}
          />
          {!hoursValid && <p className="mt-1.5 text-[13px] text-destructive">Enter between 0.1 and 240 hours.</p>}
        </div>
      </Confirm>
    </motion.li>
  );
}

/* ─── Simple list wrapper with loading / error / empty states ───────────── */

export function ListState<T>({
  query,
  items,
  empty,
  children,
}: {
  query: { isLoading: boolean; isError: boolean; error: unknown; refetch: () => unknown };
  items: T[];
  empty: { icon: typeof MapPin; title: string; description?: string; action?: ReactNode };
  children: (items: T[]) => ReactNode;
}) {
  if (query.isLoading) return <SkeletonRows rows={3} />;
  if (query.isError) return <ErrorState error={query.error} onRetry={() => query.refetch()} compact />;
  if (!items.length) return <EmptyState compact {...empty} />;
  return <>{children(items)}</>;
}

export function SeeAll({ href, label }: { href: string; label: string }) {
  return (
    <Link href={href} className="text-[13px] font-semibold text-[var(--navy)] hover:text-[var(--brand-orange)]">
      {label}
    </Link>
  );
}
