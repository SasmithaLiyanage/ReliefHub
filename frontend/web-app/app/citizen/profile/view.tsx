'use client';

import { motion } from 'motion/react';
import {
  Activity,
  BadgeCheck,
  CheckCircle2,
  ClipboardList,
  HandHeart,
  Info,
  Mail,
  Phone,
  ShieldCheck,
  UserRound,
} from 'lucide-react';
import { useAuth } from '@/lib/auth';
import { useMyRequests, useMyTasks, useProfile, useRealSession, useVolunteerProfile } from '@/components/user-portal/queries';
import { ActivityFeed, buildActivity } from '@/components/user-portal/requests';
import { initials, isActiveRequest, isResolvedRequest, VERIFICATION } from '@/components/user-portal/status';
import {
  ButtonLink,
  EmptyState,
  ErrorState,
  fadeUp,
  Page,
  PageHeader,
  Panel,
  SkeletonRows,
  StatCard,
  StatusBadge,
} from '@/components/user-portal/ui';

const ROLE_LABEL: Record<string, string> = { Citizen: 'Community member' };

function Row({ icon: Icon, label, children }: { icon: typeof Mail; label: string; children: React.ReactNode }) {
  return (
    <div className="flex items-start gap-3 py-3.5">
      <span className="grid size-9 shrink-0 place-items-center rounded-lg bg-[var(--surface)] text-[var(--navy)]/70">
        <Icon className="size-4" />
      </span>
      <div className="min-w-0">
        <dt className="text-xs text-[var(--muted-text)]">{label}</dt>
        <dd className="mt-0.5 break-words text-sm font-medium text-[var(--navy)]">{children}</dd>
      </div>
    </div>
  );
}

export default function ProfileView() {
  const { user } = useAuth();
  const realSession = useRealSession() === true;
  const profile = useProfile(realSession);
  const requests = useMyRequests(realSession);
  const volunteer = useVolunteerProfile(realSession);
  const tasks = useMyTasks(realSession);
  const p = profile.data ?? (user
    ? {
        id: user.id,
        email: user.email,
        fullName: user.name,
        role: user.role === 'citizen' ? 'Citizen' : user.role,
        isActive: user.isActive,
      }
    : undefined);
  const rows = requests.data ?? [];
  const activity = buildActivity(rows, tasks.data).slice(0, 6);

  return (
    <Page>
      <PageHeader eyebrow="Account" title="My Profile" description="Your ReliefHub account and activity." />

      {!p && profile.isLoading ? (
        <Panel>
          <SkeletonRows rows={2} />
        </Panel>
      ) : !p ? (
        <Panel>
          <ErrorState error={profile.error} onRetry={() => profile.refetch()} />
        </Panel>
      ) : (
        <>
          {/* Identity banner */}
          <motion.section
            variants={fadeUp}
            className="relative isolate mb-6 overflow-hidden rounded-3xl bg-[#14152E] p-6 text-white sm:p-8"
          >
            <div aria-hidden className="landing-grid absolute inset-0 -z-10 opacity-[0.07]" />
            <div
              aria-hidden
              className="landing-aurora absolute -right-20 -top-24 -z-10 size-72 rounded-full bg-[var(--brand-orange)]/30 blur-3xl"
            />
            <div className="flex flex-col gap-5 sm:flex-row sm:items-center">
              <motion.span
                initial={{ scale: 0.7, opacity: 0 }}
                animate={{ scale: 1, opacity: 1 }}
                transition={{ type: 'spring', stiffness: 240, damping: 18, delay: 0.15 }}
                className="grid size-20 shrink-0 place-items-center rounded-3xl brand-gradient font-heading text-2xl font-semibold shadow-[0_16px_36px_-14px_rgba(229,32,32,0.85)]"
              >
                {initials(p.fullName)}
              </motion.span>
              <div className="min-w-0">
                <h2 className="font-heading text-2xl font-semibold tracking-tight sm:text-3xl">{p.fullName}</h2>
                <p className="mt-1 truncate text-sm text-white/65">{p.email}</p>
                <div className="mt-3 flex flex-wrap gap-2">
                  <span className="rounded-full bg-white/10 px-3 py-1 text-xs font-medium ring-1 ring-inset ring-white/15">
                    {ROLE_LABEL[p.role] ?? p.role.replace(/([a-z])([A-Z])/g, '$1 $2')}
                  </span>
                  {volunteer.data && (
                    <span className="inline-flex items-center gap-1 rounded-full bg-white/10 px-3 py-1 text-xs font-medium ring-1 ring-inset ring-white/15">
                      <HandHeart className="size-3" /> Volunteer
                    </span>
                  )}
                </div>
              </div>
            </div>
          </motion.section>

          <motion.div variants={fadeUp} className="mb-6 grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-4">
            <StatCard
              label="Requests submitted"
              value={requests.data ? rows.length : undefined}
              icon={ClipboardList}
              href="/citizen/requests"
            />
            <StatCard
              label="Active requests"
              value={requests.data ? rows.filter((r) => isActiveRequest(r.status)).length : undefined}
              icon={Activity}
              href="/citizen/requests?filter=active"
            />
            <StatCard
              label="Resolved requests"
              value={requests.data ? rows.filter((r) => isResolvedRequest(r.status)).length : undefined}
              icon={CheckCircle2}
              href="/citizen/requests?filter=resolved"
            />
            <StatCard
              label="Volunteer tasks completed"
              value={volunteer.data !== undefined ? (volunteer.data?.completedTasks ?? 0) : undefined}
              icon={BadgeCheck}
              href="/citizen/volunteer"
            />
          </motion.div>

          <div className="grid gap-6 lg:grid-cols-[minmax(0,1fr)_380px]">
            <Panel title="Recent activity" action={{ href: '/citizen/requests', label: 'All requests' }}>
              {requests.isLoading || tasks.isLoading ? (
                <SkeletonRows rows={3} />
              ) : activity.length ? (
                <ActivityFeed items={activity} />
              ) : (
                <EmptyState
                  compact
                  icon={Activity}
                  title="No activity yet"
                  description="Requests and volunteering updates will appear here."
                />
              )}
            </Panel>

            <div className="space-y-6">
              <Panel title="Account information">
                <dl className="divide-y divide-[var(--border-brand)]">
                  <Row icon={UserRound} label="Full name">
                    {p.fullName}
                  </Row>
                  <Row icon={Mail} label="Email address">
                    {p.email}
                  </Row>
                  {volunteer.data?.phone && (
                    <Row icon={Phone} label="Phone (volunteer profile)">
                      {volunteer.data.phone}
                    </Row>
                  )}
                  <Row icon={ShieldCheck} label="Account status">
                    <StatusBadge
                      tone={p.isActive ? 'success' : 'danger'}
                      label={p.isActive ? 'Active' : 'Deactivated'}
                    />
                  </Row>
                  {volunteer.data && (
                    <Row icon={HandHeart} label="Volunteer status">
                      <StatusBadge
                        tone={VERIFICATION[volunteer.data.verificationStatus].tone}
                        label={VERIFICATION[volunteer.data.verificationStatus].label}
                      />
                    </Row>
                  )}
                </dl>
                <p className="mt-4 flex items-start gap-2 rounded-xl bg-[var(--surface)] px-3.5 py-3 text-xs text-[var(--muted-text)]">
                  <Info className="mt-0.5 size-3.5 shrink-0" />
                  Editing your name, email or password isn&apos;t available in ReliefHub yet.
                </p>
              </Panel>
              {!volunteer.isLoading && !volunteer.data && !volunteer.isError && (
                <Panel>
                  <EmptyState
                    compact
                    icon={HandHeart}
                    title="Want to help others too?"
                    description="Register as a volunteer with this same account."
                    action={
                      <ButtonLink href="/citizen/volunteer" variant="secondary" icon={HandHeart}>
                        Become a volunteer
                      </ButtonLink>
                    }
                  />
                </Panel>
              )}
            </div>
          </div>
        </>
      )}
    </Page>
  );
}
