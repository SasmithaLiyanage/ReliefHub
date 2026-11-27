'use client';

import { AnimatePresence } from 'motion/react';
import { CheckCircle2, Clock3, Compass, Inbox, ListChecks, Trophy } from 'lucide-react';
import { VolunteerAvailabilityCard } from '@/components/user-portal/availability-card';
import { useMyAssignments, useOpportunities, useVolunteerStatus } from '@/components/user-portal/queries';
import { Page, PageHeader, Panel, StatCard } from '@/components/user-portal/ui';
import {
  AssignmentCard,
  ListState,
  OpportunityCard,
  WorkplaceGate,
} from '@/components/volunteer-workplace/workplace-ui';

const W = '/volunteer/workplace';

function Overview() {
  const assignments = useMyAssignments();
  const opportunities = useOpportunities();
  const status = useVolunteerStatus();

  const rows = assignments.data ?? [];
  const invites = rows.filter((a) => a.status === 'offered');
  const active = rows.filter((a) => a.status === 'accepted');
  const completed = rows.filter((a) => a.status === 'completed');
  const hours = completed.reduce((sum, a) => sum + (a.hoursWorked ?? 0), 0);
  const opps = opportunities.data?.items ?? [];
  const canAccept = opportunities.data?.canAccept ?? false;
  const online = status.data?.online ?? false;

  const count = (n: number) => (assignments.isError ? null : assignments.data ? n : undefined);

  return (
    <>
      <VolunteerAvailabilityCard showWorkplaceLink={false} className="mb-8" />

      <div className="mb-8 grid grid-cols-2 gap-3 sm:gap-4 xl:grid-cols-5">
        <StatCard
          label="Available opportunities"
          value={opportunities.isError ? null : opportunities.data ? opps.length : undefined}
          icon={Compass}
          hint="Open tasks you can review"
          href={`${W}/opportunities`}
          accent
        />
        <StatCard label="Active assignments" value={count(active.length)} icon={ListChecks} hint="Accepted, not yet completed" href={`${W}/assignments`} />
        <StatCard label="Pending invitations" value={count(invites.length)} icon={Inbox} hint="From coordinators" href={`${W}/invitations`} />
        <StatCard label="Completed activities" value={count(completed.length)} icon={CheckCircle2} hint="Your contributions" href={`${W}/contributions`} />
        <StatCard label="Hours contributed" value={count(Math.round(hours))} icon={Clock3} hint="Logged on completion, rounded" href={`${W}/contributions`} />
      </div>

      <div className="grid gap-6 xl:grid-cols-2">
        <Panel
          title="Pending invitations"
          description="Coordinators invited you to these tasks"
          action={invites.length ? { href: `${W}/invitations`, label: 'All invitations' } : undefined}
        >
          <ListState
            query={assignments}
            items={invites.slice(0, 3)}
            empty={{ icon: Inbox, title: 'No pending invitations', description: online ? 'New invitations from coordinators will appear here.' : "You're offline, so coordinators can't send you new invitations." }}
          >
            {(items) => (
              <ul className="space-y-3">
                <AnimatePresence initial={false}>
                  {items.map((a, i) => (
                    <AssignmentCard key={a.id} a={a} index={i} canAccept={online} />
                  ))}
                </AnimatePresence>
              </ul>
            )}
          </ListState>
        </Panel>

        <Panel
          title="Active assignments"
          description="Work you've committed to"
          action={active.length ? { href: `${W}/assignments`, label: 'All assignments' } : undefined}
        >
          <ListState
            query={assignments}
            items={active.slice(0, 3)}
            empty={{ icon: ListChecks, title: 'No active assignments', description: 'Accept an opportunity or invitation to get started.' }}
          >
            {(items) => (
              <ul className="space-y-3">
                <AnimatePresence initial={false}>
                  {items.map((a, i) => (
                    <AssignmentCard key={a.id} a={a} index={i} />
                  ))}
                </AnimatePresence>
              </ul>
            )}
          </ListState>
        </Panel>

        <Panel
          title="Available opportunities"
          description="Review the details before you accept — nothing is assigned automatically"
          action={opps.length ? { href: `${W}/opportunities`, label: 'Browse all' } : undefined}
        >
          <ListState
            query={opportunities}
            items={opps.slice(0, 3)}
            empty={{ icon: Compass, title: 'No open opportunities right now', description: 'When coordinators post tasks that still need volunteers, they will appear here.' }}
          >
            {(items) => (
              <ul className="space-y-3">
                <AnimatePresence initial={false}>
                  {items.map((o, i) => (
                    <OpportunityCard key={o.taskId} opp={o} index={i} canAccept={canAccept} />
                  ))}
                </AnimatePresence>
              </ul>
            )}
          </ListState>
        </Panel>

        <Panel
          title="Recently completed"
          description="Thank you for helping your community"
          action={completed.length ? { href: `${W}/contributions`, label: 'My contributions' } : undefined}
        >
          <ListState
            query={assignments}
            items={completed.slice(0, 3)}
            empty={{ icon: Trophy, title: 'No completed activities yet', description: 'Assignments you complete will be recorded here.' }}
          >
            {(items) => (
              <ul className="space-y-3">
                {items.map((a, i) => (
                  <AssignmentCard key={a.id} a={a} index={i} />
                ))}
              </ul>
            )}
          </ListState>
        </Panel>
      </div>
    </>
  );
}

export default function WorkplaceOverviewView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Offer assistance"
        title="Volunteer Workplace"
        description="Discover opportunities, manage your activities, and make a difference in your community."
      />
      <WorkplaceGate>{() => <Overview />}</WorkplaceGate>
    </Page>
  );
}
