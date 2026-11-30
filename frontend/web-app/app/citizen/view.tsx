'use client';

import Link from 'next/link';
import dynamic from 'next/dynamic';
import { useQuery } from '@tanstack/react-query';
import { motion } from 'motion/react';
import {
  Activity,
  ArrowRight,
  BadgeCheck,
  CheckCircle2,
  ClipboardList,
  HandHeart,
  LifeBuoy,
  ListChecks,
  MapPin,
  Radar,
  ShieldAlert,
  Sparkles,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { VolunteerAvailabilityCard } from '@/components/user-portal/availability-card';
import { useAuth } from '@/lib/auth';
import { HERO_MEDIA } from '@/components/landing/config';
import { getActiveCrises } from '@/lib/api/user-portal';
import { useMyRequests, useMyTasks, useProfile, useRealSession, useShelters, useVolunteerProfile } from '@/components/user-portal/queries';
import { ActivityFeed, buildActivity, RequestRow, RequestTracker } from '@/components/user-portal/requests';

const CitizenMap = dynamic(
  () => import('@/components/map/citizen-map').then((m) => ({ default: m.CitizenMap })),
  {
    ssr: false,
    loading: () => (
      <div className="flex h-[420px] w-full items-center justify-center rounded-2xl border border-[var(--border-brand)] bg-white">
        <div className="flex flex-col items-center gap-2 text-xs text-[var(--muted-text)]">
          <div className="size-8 rounded-full border-4 border-[var(--brand-orange)] border-t-transparent animate-spin" />
          <span>Loading relief & safety radar…</span>
        </div>
      </div>
    ),
  }
);
import {
  isActiveRequest,
  isResolvedRequest,
  statusMeta,
  VERIFICATION,
  VOLUNTEER_STATUS,
} from '@/components/user-portal/status';
import {
  ButtonLink,
  EmptyState,
  ErrorState,
  fadeUp,
  Page,
  Panel,
  SkeletonRows,
  StatCard,
  StatusBadge,
} from '@/components/user-portal/ui';

/* ─── Quick actions ─────────────────────────────────────────────────────── */

function QuickActions() {
  return (
    <motion.section variants={fadeUp} aria-label="Quick actions" className="grid gap-4 md:grid-cols-2">
      {/* Request assistance – documentary still with navy overlay */}
      <Link
        href="/citizen/requests/new"
        className="group relative isolate flex min-h-[220px] flex-col justify-end overflow-hidden rounded-3xl bg-[#14152E] p-6 text-white shadow-[0_24px_50px_-28px_rgba(20,21,46,0.8)] transition-transform duration-500 hover:-translate-y-1 focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/40 sm:p-7"
      >
        {/* eslint-disable-next-line @next/next/no-img-element */}
        <img
          src={HERO_MEDIA.posterMobile}
          alt=""
          aria-hidden
          className="absolute inset-0 -z-20 h-full w-full object-cover opacity-70 transition-transform duration-[1.4s] ease-out group-hover:scale-105"
        />
        <div
          aria-hidden
          className="absolute inset-0 -z-10 bg-gradient-to-t from-[#14152E] via-[#14152E]/75 to-[#14152E]/30"
        />
        <div
          aria-hidden
          className="absolute -bottom-20 -left-16 -z-10 size-64 rounded-full bg-[var(--brand-red)]/30 blur-3xl"
        />
        <span className="mb-auto grid size-11 place-items-center rounded-xl bg-white/12 ring-1 ring-inset ring-white/20 backdrop-blur-md">
          <LifeBuoy className="size-5" />
        </span>
        <h2 className="mt-6 font-heading text-xl font-semibold tracking-tight sm:text-2xl">Request Assistance</h2>
        <p className="mt-1.5 max-w-sm text-sm text-white/75">
          Need support? Submit an assistance request and connect with relief organizations.
        </p>
        <span className="mt-5 inline-flex h-11 w-fit items-center gap-2 rounded-xl brand-gradient px-5 text-sm font-semibold shadow-[0_12px_28px_-12px_rgba(229,32,32,0.8)]">
          Request Assistance
          <ArrowRight className="size-4 transition-transform group-hover:translate-x-1" />
        </span>
      </Link>

      {/* Offer assistance – brand gradient */}
      <Link
        href="/citizen/volunteer"
        className="group relative isolate flex min-h-[220px] flex-col justify-end overflow-hidden rounded-3xl p-6 text-white shadow-[0_24px_50px_-28px_rgba(229,32,32,0.7)] transition-transform duration-500 hover:-translate-y-1 focus-visible:outline-none focus-visible:ring-4 focus-visible:ring-[var(--brand-orange)]/40 sm:p-7"
      >
        <div aria-hidden className="landing-mesh absolute inset-0 -z-20" />
        <div aria-hidden className="landing-noise absolute inset-0 -z-10 opacity-[0.08] mix-blend-overlay" />
        <svg
          aria-hidden
          viewBox="0 0 200 200"
          className="absolute -right-10 -top-10 -z-10 size-56 text-white/10 transition-transform duration-[1.4s] group-hover:rotate-12"
        >
          <circle cx="100" cy="100" r="60" fill="none" stroke="currentColor" strokeWidth="1.5" />
          <circle cx="100" cy="100" r="85" fill="none" stroke="currentColor" strokeWidth="1.5" />
          <circle cx="100" cy="100" r="35" fill="none" stroke="currentColor" strokeWidth="1.5" />
        </svg>
        <span className="mb-auto grid size-11 place-items-center rounded-xl bg-white/15 ring-1 ring-inset ring-white/25 backdrop-blur-md">
          <HandHeart className="size-5" />
        </span>
        <h2 className="mt-6 font-heading text-xl font-semibold tracking-tight sm:text-2xl">Offer Assistance</h2>
        <p className="mt-1.5 max-w-sm text-sm text-white/85">
          Make a difference by volunteering or contributing resources to affected communities.
        </p>
        <span className="mt-5 inline-flex h-11 w-fit items-center gap-2 rounded-xl bg-white px-5 text-sm font-semibold text-[var(--navy)] shadow-[0_12px_28px_-14px_rgba(0,0,0,0.5)]">
          Explore Opportunities
          <ArrowRight className="size-4 transition-transform group-hover:translate-x-1" />
        </span>
      </Link>
    </motion.section>
  );
}

/* ─── Page ──────────────────────────────────────────────────────────────── */

export default function OverviewView() {
  const { user } = useAuth();
  const realSession = useRealSession() === true;
  const profile = useProfile(realSession);
  const requests = useMyRequests(realSession);
  const volunteer = useVolunteerProfile(realSession);
  const tasks = useMyTasks(realSession);
  const sheltersQuery = useShelters();
  const crisesQuery = useQuery({ queryKey: ['active-crises'], queryFn: getActiveCrises });

  const first = (profile.data?.fullName ?? user?.name)?.split(' ')[0];
  const rows = requests.data ?? [];
  const active = rows.filter((r) => isActiveRequest(r.status));
  const resolved = rows.filter((r) => isResolvedRequest(r.status));
  const openTasks = (tasks.data ?? []).filter((t) => ['assigned', 'accepted', 'in_progress'].includes(t.status));
  const isVolunteer = !!volunteer.data;
  const latest = active[0];
  const activity = buildActivity(rows, tasks.data).slice(0, 7);
  const activityLoading = requests.isLoading || tasks.isLoading;

  return (
    <Page>
      {/* Welcome */}
      <motion.header variants={fadeUp} className="mb-8">
        <p className="mb-2 inline-flex items-center gap-2 rounded-full border border-[var(--border-brand)] bg-white px-3 py-1 text-xs font-medium text-[var(--navy)]/70">
          <Sparkles className="size-3.5 text-[var(--brand-orange)]" />
          {new Date().toLocaleDateString('en-GB', { weekday: 'long', day: 'numeric', month: 'long' })}
        </p>
        <h1 className="font-heading text-[1.9rem] font-semibold leading-tight tracking-[-0.03em] text-[var(--navy)] sm:text-[2.5rem]">
          Welcome back
          {first ? (
            <>
              , <span className="landing-gradient-text">{first}</span>!
            </>
          ) : (
            '!'
          )}
        </h1>
        <p className="mt-2 max-w-2xl text-[15px] text-[var(--muted-text)]">
          Stay connected, track your activities, and make a difference with ReliefHub.
        </p>
      </motion.header>

      {/* Summary – real counts only */}
      <motion.div variants={fadeUp} className="mb-8 grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-4">
        <StatCard
          label="Active requests"
          value={requests.isError ? null : requests.data ? active.length : undefined}
          icon={Activity}
          hint="Submitted and in progress"
          href="/citizen/requests?filter=active"
          accent
        />
        <StatCard
          label="Resolved requests"
          value={requests.isError ? null : requests.data ? resolved.length : undefined}
          icon={CheckCircle2}
          hint="Delivered or closed"
          href="/citizen/requests?filter=resolved"
        />
        <StatCard
          label="Open volunteer tasks"
          value={tasks.isError ? null : tasks.data ? openTasks.length : undefined}
          icon={ListChecks}
          hint={volunteer.data === null ? 'Register to volunteer' : 'Offered or in progress'}
          href="/citizen/volunteer"
        />
        <StatCard
          label="Tasks completed"
          value={
            volunteer.isError ? null : volunteer.data !== undefined ? (volunteer.data?.completedTasks ?? 0) : undefined
          }
          icon={BadgeCheck}
          hint="As a volunteer"
          href="/citizen/volunteer"
        />
      </motion.div>

      <div className="mb-8">
        <QuickActions />
      </div>

      <VolunteerAvailabilityCard className="mb-8" />

      {/* Live Safety, Disasters & Shelters Radar */}
      <motion.section variants={fadeUp} className="mb-8" aria-label="Disaster & Shelter Map">
        <div className="mb-3 flex items-center justify-between">
          <div className="flex items-center gap-2.5">
            <span className="flex size-8 items-center justify-center rounded-xl bg-[var(--brand-orange)]/15 text-[var(--brand-orange)]">
              <Radar className="size-4.5" />
            </span>
            <div>
              <h2 className="font-heading text-lg font-bold text-[var(--navy)]">
                Live Relief & Safety Radar
              </h2>
              <p className="text-xs text-[var(--muted-text)]">
                Real-time disaster zones, nearby safe shelters, and live GPS safety distance.
              </p>
            </div>
          </div>
          <Link
            href="/citizen/shelters"
            className="text-xs font-semibold text-[var(--navy)] hover:text-[var(--brand-orange)] transition-colors"
          >
            Find all shelters →
          </Link>
        </div>
        <CitizenMap
          shelters={sheltersQuery.data ?? []}
          crises={crisesQuery.data ?? []}
          height="430px"
        />
      </motion.section>

      <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_340px]">
        <div className="min-w-0 space-y-6">
          {/* Latest active request */}
          {latest && (
            <Panel
              title="Tracking your latest request"
              description={`${latest.referenceNumber} · ${latest.title}`}
              action={{ href: `/citizen/requests/${latest.id}`, label: 'View details' }}
            >
              <RequestTracker status={latest.status} />
              <p className="mt-5 rounded-xl bg-[var(--surface)] px-4 py-3 text-sm text-[var(--navy)]/80">
                <StatusBadge
                  tone={statusMeta(latest.status).tone}
                  label={statusMeta(latest.status).label}
                  live
                  className="mr-2"
                />
                {statusMeta(latest.status).hint}
              </p>
            </Panel>
          )}

          <Panel
            title="My recent activity"
            description="Updates on your requests and volunteering"
            action={{ href: '/citizen/requests', label: 'All requests' }}
          >
            {activityLoading ? (
              <SkeletonRows rows={4} />
            ) : requests.isError ? (
              <ErrorState error={requests.error} onRetry={() => requests.refetch()} compact />
            ) : activity.length ? (
              <ActivityFeed items={activity} />
            ) : (
              <EmptyState
                icon={ClipboardList}
                title="You haven't submitted any assistance requests yet."
                description="When you request help or volunteer, your updates will appear here."
                action={
                  <ButtonLink href="/citizen/requests/new" icon={LifeBuoy}>
                    Request Assistance
                  </ButtonLink>
                }
              />
            )}
          </Panel>
        </div>

        <div className="space-y-6">
          {/* Volunteering status */}
          <Panel
            title="Volunteering"
            action={{ href: '/citizen/volunteer', label: isVolunteer ? 'Manage' : 'Get started' }}
          >
            {volunteer.isLoading ? (
              <SkeletonRows rows={1} />
            ) : volunteer.isError ? (
              <ErrorState error={volunteer.error} onRetry={() => volunteer.refetch()} compact />
            ) : volunteer.data ? (
              <div>
                <div className="flex flex-wrap gap-2">
                  <StatusBadge
                    tone={VERIFICATION[volunteer.data.verificationStatus].tone}
                    label={VERIFICATION[volunteer.data.verificationStatus].label}
                  />
                  <StatusBadge
                    tone={VOLUNTEER_STATUS[volunteer.data.status].tone}
                    label={VOLUNTEER_STATUS[volunteer.data.status].label}
                    live={volunteer.data.status === 'on_task'}
                  />
                </div>
                <p className="mt-3 text-sm text-[var(--muted-text)]">
                  {VERIFICATION[volunteer.data.verificationStatus].hint}
                </p>
                {!!volunteer.data.skills.length && (
                  <ul className="mt-4 flex flex-wrap gap-1.5">
                    {volunteer.data.skills.slice(0, 5).map((s) => (
                      <li
                        key={s}
                        className="rounded-full bg-[var(--surface)] px-2.5 py-1 text-xs font-medium text-[var(--navy)]/80"
                      >
                        {s}
                      </li>
                    ))}
                  </ul>
                )}
              </div>
            ) : (
              <EmptyState
                compact
                icon={HandHeart}
                title="Discover opportunities to make a difference."
                description="Register your skills and availability so coordinators can match you to field tasks."
                action={
                  <ButtonLink href="/citizen/volunteer" variant="secondary" icon={HandHeart}>
                    Become a volunteer
                  </ButtonLink>
                }
              />
            )}
          </Panel>

          {/* Active requests list */}
          <Panel
            title="Active requests"
            action={active.length ? { href: '/citizen/requests?filter=active', label: 'See all' } : undefined}
            bodyClassName="p-2 sm:p-3"
          >
            {requests.isLoading ? (
              <div className="p-3">
                <SkeletonRows rows={2} />
              </div>
            ) : requests.isError ? (
              <ErrorState error={requests.error} onRetry={() => requests.refetch()} compact />
            ) : active.length ? (
              <div className={cn('space-y-0.5')}>
                {active.slice(0, 3).map((r) => (
                  <RequestRow key={r.id} request={r} />
                ))}
              </div>
            ) : (
              <EmptyState compact icon={CheckCircle2} title="No active requests" description="You're all caught up." />
            )}
          </Panel>
        </div>
      </div>
    </Page>
  );
}
