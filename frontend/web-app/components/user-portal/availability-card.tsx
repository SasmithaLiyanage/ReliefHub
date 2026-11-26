'use client';

import Link from 'next/link';
import { AnimatePresence, motion } from 'motion/react';
import { useState } from 'react';
import { useMutation, useQueryClient } from '@tanstack/react-query';
import { toast } from 'sonner';
import { AlertTriangle, ArrowRight, BriefcaseBusiness, HandHeart, Loader2, Power } from 'lucide-react';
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
import { setMyVolunteerStatus, type VolunteerOnlineStatus } from '@/lib/api/user-portal';
import { qk, useVolunteerStatus } from './queries';
import { RESTRICTION } from './status';
import { btn, ButtonLink, ErrorState, fadeUp } from './ui';

const COPY = {
  online: {
    title: 'Available to Volunteer',
    body: "You're currently available for volunteer opportunities.",
  },
  offline: {
    title: 'Currently Unavailable',
    body: "You're not currently accepting new volunteer opportunities.",
  },
} as const;

const plural = (n: number, one: string, many = `${one}s`) => `${n} ${n === 1 ? one : many}`;

/** The Go Online / Go Offline switch. */
function OnlineSwitch({
  online,
  disabled,
  pending,
  onToggle,
  describedBy,
}: {
  online: boolean;
  disabled?: boolean;
  pending?: boolean;
  onToggle: () => void;
  describedBy?: string;
}) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={online}
      aria-label={online ? 'Go offline' : 'Go online'}
      aria-describedby={describedBy}
      disabled={disabled || pending}
      onClick={onToggle}
      className={cn(
        'group/sw inline-flex h-12 shrink-0 items-center self-start lg:self-auto gap-3 rounded-full border pl-1.5 pr-5 text-sm font-semibold transition-[background-color,border-color,box-shadow,opacity] duration-300',
        'focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/30',
        'disabled:cursor-not-allowed disabled:opacity-55',
        online
          ? 'border-[var(--priority-low)]/30 bg-[var(--priority-low)]/10 text-[#1F7360] hover:bg-[var(--priority-low)]/15'
          : 'border-[var(--border-brand)] bg-white text-[var(--navy)] hover:border-[var(--navy)]/25',
      )}
    >
      <span
        className={cn(
          'relative flex h-9 w-16 items-center rounded-full p-1 transition-colors duration-300',
          online ? 'bg-[var(--priority-low)]' : 'bg-[var(--navy)]/15',
        )}
      >
        <motion.span
          layout
          transition={{ type: 'spring', stiffness: 520, damping: 34 }}
          className={cn(
            'grid size-7 place-items-center rounded-full bg-white shadow-[0_2px_6px_rgba(20,21,46,0.25)]',
            online ? 'ml-auto' : 'ml-0',
          )}
        >
          {pending ? (
            <Loader2 className="size-3.5 animate-spin text-[var(--navy)]/60" aria-hidden />
          ) : (
            <Power className={cn('size-3.5', online ? 'text-[var(--priority-low)]' : 'text-[var(--navy)]/45')} aria-hidden />
          )}
        </motion.span>
      </span>
      {pending ? 'Updating…' : online ? 'Go Offline' : 'Go Online'}
    </button>
  );
}

/**
 * "Volunteer Availability" — lets a registered volunteer go online (eligible for new opportunities
 * and invitations, which they review before accepting) or offline. Going offline never cancels
 * accepted assignments; if there are any, the volunteer is warned first.
 */
export function VolunteerAvailabilityCard({
  showWorkplaceLink = true,
  className,
}: {
  showWorkplaceLink?: boolean;
  className?: string;
}) {
  const qc = useQueryClient();
  const status = useVolunteerStatus();
  const [confirmOffline, setConfirmOffline] = useState(false);

  const mutation = useMutation({
    mutationFn: (online: boolean) => setMyVolunteerStatus(online),
    onSuccess: (next: VolunteerOnlineStatus) => {
      qc.setQueryData(qk.volunteerStatus, next);
      // Profile status, opportunities (canAccept) and tasks all depend on availability.
      qc.invalidateQueries({ queryKey: qk.volunteer, refetchType: 'active' });
      setConfirmOffline(false);
      toast.success(next.online ? "You're online. New opportunities can reach you." : "You're offline. Your current assignments are unchanged.");
    },
    onError: (e) => {
      setConfirmOffline(false);
      toast.error(e instanceof Error ? e.message : 'Could not update your availability.');
    },
  });

  const data = status.data;
  const online = !!data?.online;
  const restriction = data && !data.canGoOnline ? RESTRICTION[data.restriction as 'pending_verification' | 'rejected'] : null;
  const copy = online ? COPY.online : COPY.offline;

  const toggle = () => {
    if (!data) return;
    if (online && data.activeAssignments > 0) setConfirmOffline(true);
    else mutation.mutate(!online);
  };

  return (
    <motion.section
      variants={fadeUp}
      aria-labelledby="availability-heading"
      className={cn(
        'relative isolate overflow-hidden rounded-3xl border border-[var(--border-brand)] bg-white p-5 shadow-[0_1px_2px_rgba(34,35,74,0.04),0_12px_32px_-18px_rgba(34,35,74,0.18)] sm:p-7',
        className,
      )}
    >
      <motion.div
        aria-hidden
        animate={{ opacity: online ? 1 : 0 }}
        transition={{ duration: 0.6 }}
        className="pointer-events-none absolute -right-16 -top-20 -z-10 size-64 rounded-full bg-[var(--priority-low)]/15 blur-3xl"
      />

      <div className="flex flex-col gap-5 lg:flex-row lg:items-center lg:justify-between">
        <div className="min-w-0">
          <h2 id="availability-heading" className="font-heading text-lg font-semibold tracking-tight text-[var(--navy)] sm:text-xl">
            Volunteer Availability
          </h2>
          <p className="mt-1 text-sm text-[var(--muted-text)]">
            Let ReliefHub know when you&apos;re ready to help your community.
          </p>
        </div>

        {data && (
          <OnlineSwitch
            online={online}
            pending={mutation.isPending}
            disabled={!online && !data.canGoOnline}
            onToggle={toggle}
            describedBy="availability-state"
          />
        )}
      </div>

      <div className="mt-5">
        {status.isLoading ? (
          <div className="flex items-center gap-4 rounded-2xl bg-[var(--surface)] p-4" aria-busy="true" aria-label="Loading availability">
            <span className="size-11 animate-pulse rounded-full bg-[var(--navy)]/[0.08]" />
            <div className="flex-1 space-y-2">
              <span className="block h-3.5 w-48 animate-pulse rounded bg-[var(--navy)]/[0.08]" />
              <span className="block h-3 w-64 max-w-full animate-pulse rounded bg-[var(--navy)]/[0.06]" />
            </div>
          </div>
        ) : status.isError ? (
          <ErrorState error={status.error} onRetry={() => status.refetch()} compact />
        ) : data === null ? (
          <div className="flex flex-col gap-4 rounded-2xl bg-[var(--surface)] p-4 sm:flex-row sm:items-center sm:justify-between">
            <div className="flex items-center gap-4">
              <span className="grid size-11 shrink-0 place-items-center rounded-full bg-white text-[var(--brand-orange)] ring-1 ring-inset ring-[var(--border-brand)]">
                <HandHeart className="size-5" aria-hidden />
              </span>
              <div>
                <p className="font-heading text-[15px] font-semibold text-[var(--navy)]">Not registered as a volunteer yet</p>
                <p className="text-sm text-[var(--muted-text)]">Register your skills and availability to start receiving opportunities.</p>
              </div>
            </div>
            <ButtonLink href="/citizen/volunteer" variant="secondary" icon={HandHeart} className="shrink-0">
              Become a volunteer
            </ButtonLink>
          </div>
        ) : data ? (
          <>
            <div
              id="availability-state"
              aria-live="polite"
              className={cn(
                'flex items-center gap-4 rounded-2xl p-4 transition-colors duration-500',
                online ? 'bg-[var(--priority-low)]/[0.08]' : 'bg-[var(--surface)]',
              )}
            >
              <span className="relative grid size-11 shrink-0 place-items-center">
                {online && (
                  <span className="absolute inset-1 animate-ping rounded-full bg-[var(--priority-low)]/35 motion-reduce:animate-none" />
                )}
                <span
                  className={cn(
                    'relative size-4 rounded-full ring-4 transition-colors duration-500',
                    online
                      ? 'bg-[var(--priority-low)] ring-[var(--priority-low)]/20'
                      : 'bg-[var(--navy)]/30 ring-[var(--navy)]/10',
                  )}
                />
              </span>
              <AnimatePresence mode="wait" initial={false}>
                <motion.div
                  key={online ? 'on' : 'off'}
                  initial={{ opacity: 0, y: 6 }}
                  animate={{ opacity: 1, y: 0 }}
                  exit={{ opacity: 0, y: -6 }}
                  transition={{ duration: 0.25, ease: EASE_OUT }}
                  className="min-w-0"
                >
                  <p
                    className={cn(
                      'font-heading text-[15px] font-semibold',
                      online ? 'text-[#1F7360]' : 'text-[var(--navy)]',
                    )}
                  >
                    {copy.title}
                  </p>
                  <p className="text-sm text-[var(--navy)]/70">{copy.body}</p>
                </motion.div>
              </AnimatePresence>
            </div>

            {restriction && (
              <p className="mt-3 flex items-start gap-2 rounded-xl border border-[var(--priority-medium)]/30 bg-[var(--priority-medium)]/10 px-3.5 py-2.5 text-[13px] text-[#8A5A00]">
                <AlertTriangle className="mt-0.5 size-3.5 shrink-0" aria-hidden />
                <span>
                  <strong className="font-semibold">{restriction.title}.</strong> {restriction.body}
                </span>
              </p>
            )}

            <div className="mt-4 flex flex-col gap-3 text-sm sm:flex-row sm:items-center sm:justify-between">
              <p className="text-[var(--muted-text)]">
                {plural(data.activeAssignments, 'active assignment')} · {plural(data.pendingInvitations, 'pending invitation')}
              </p>
              {showWorkplaceLink && (
                <Link
                  href="/volunteer/workplace"
                  className="group inline-flex items-center gap-1.5 font-semibold text-[var(--navy)] transition-colors hover:text-[var(--brand-orange)] focus-visible:rounded focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40"
                >
                  <BriefcaseBusiness className="size-4" aria-hidden />
                  Open Volunteer Workplace
                  <ArrowRight className="size-3.5 transition-transform group-hover:translate-x-0.5" aria-hidden />
                </Link>
              )}
            </div>
          </>
        ) : null}
      </div>

      <Dialog open={confirmOffline} onOpenChange={(o) => !mutation.isPending && setConfirmOffline(o)}>
        <DialogContent className="rounded-2xl sm:max-w-md">
          <DialogHeader>
            <DialogTitle className="font-heading text-lg text-[var(--navy)]">Go offline?</DialogTitle>
            <DialogDescription>
              You have {plural(data?.activeAssignments ?? 0, 'active assignment')}. Going offline won&apos;t cancel{' '}
              {(data?.activeAssignments ?? 0) === 1 ? 'it' : 'them'} — please still complete the work you&apos;ve
              accepted. You just won&apos;t receive new opportunities or invitations until you go online again.
            </DialogDescription>
          </DialogHeader>
          <DialogFooter className="gap-2">
            <DialogClose className={btn.secondary} disabled={mutation.isPending}>
              Stay online
            </DialogClose>
            <button
              type="button"
              onClick={() => mutation.mutate(false)}
              disabled={mutation.isPending}
              className={btn.primary}
            >
              {mutation.isPending ? <Loader2 className="size-4 animate-spin" /> : <Power className="size-4" />}
              Go offline
            </button>
          </DialogFooter>
        </DialogContent>
      </Dialog>
    </motion.section>
  );
}
