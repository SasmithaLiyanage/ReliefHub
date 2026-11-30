'use client';

import { CheckCircle2, Clock3, Star, Trophy } from 'lucide-react';
import { useMyAssignments } from '@/components/user-portal/queries';
import { Page, PageHeader, Panel, StatCard } from '@/components/user-portal/ui';
import { AssignmentCard, ListState, WorkplaceGate } from '@/components/volunteer-workplace/workplace-ui';
import type { VolunteerProfile } from '@/lib/api/user-portal';

function Contributions({ profile }: { profile: VolunteerProfile }) {
  const query = useMyAssignments();
  const completed = (query.data ?? []).filter((a) => a.status === 'completed');
  const hours = completed.reduce((s, a) => s + (a.hoursWorked ?? 0), 0);
  const ready = query.isError ? null : query.data ? true : undefined;

  return (
    <>
      <div className="mb-8 grid grid-cols-2 gap-3 sm:gap-4 lg:grid-cols-3">
        <StatCard
          label="Completed activities"
          value={ready === null ? null : ready ? completed.length : undefined}
          icon={CheckCircle2}
          accent
        />
        <StatCard
          label="Hours contributed"
          value={ready === null ? null : ready ? Math.round(hours) : undefined}
          icon={Clock3}
          hint={ready && hours % 1 !== 0 ? `${hours.toFixed(1)} h exactly` : 'Logged when completing'}
        />
        <div className="col-span-2 flex items-center gap-4 rounded-2xl border border-[var(--border-brand)] bg-white p-5 lg:col-span-1">
          <span className="grid size-10 shrink-0 place-items-center rounded-xl bg-[var(--surface)] text-[var(--navy)]">
            <Star className="size-5" />
          </span>
          <div>
            <p className="font-heading text-[2rem] font-semibold leading-none tracking-tight text-[var(--navy)]">
              {profile.rating > 0 ? profile.rating.toFixed(1) : '—'}
            </p>
            <p className="mt-2 text-sm font-medium text-[var(--navy)]">Volunteer rating</p>
            <p className="mt-0.5 text-xs text-[var(--muted-text)]">
              {profile.rating > 0 ? 'Out of 5' : 'Shown once you are verified'}
            </p>
          </div>
        </div>
      </div>

      <Panel title="Completed activities" description="A record of the help you've given">
        <ListState
          query={query}
          items={completed}
          empty={{
            icon: Trophy,
            title: 'No completed activities yet',
            description: 'When you complete an assignment and log your hours, it will be recorded here.',
          }}
        >
          {(rows) => (
            <ul className="space-y-3">
              {rows.map((a, i) => (
                <AssignmentCard key={a.id} a={a} index={i} />
              ))}
            </ul>
          )}
        </ListState>
      </Panel>
    </>
  );
}

export default function ContributionsView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Volunteer Workplace"
        title="My Contributions"
        description="Thank you for supporting your community."
      />
      <WorkplaceGate>{(profile) => <Contributions profile={profile} />}</WorkplaceGate>
    </Page>
  );
}
