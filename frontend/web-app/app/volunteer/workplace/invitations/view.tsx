'use client';

import { AnimatePresence } from 'motion/react';
import { Inbox } from 'lucide-react';
import { useMyAssignments, useVolunteerStatus } from '@/components/user-portal/queries';
import { Page, PageHeader, Panel } from '@/components/user-portal/ui';
import { AssignmentCard, ListState, RestrictionBanner, WorkplaceGate } from '@/components/volunteer-workplace/workplace-ui';

function Invitations() {
  const query = useMyAssignments();
  const status = useVolunteerStatus();
  const invites = (query.data ?? []).filter((a) => a.status === 'offered');
  const online = status.data?.online ?? false;
  const restriction = status.data ? (online ? null : 'offline') : null;

  return (
    <>
      {invites.length > 0 && <RestrictionBanner restriction={restriction} />}
      <Panel title="Pending invitations" description="Coordinators matched you to these tasks. Review and respond to each one.">
        <ListState
          query={query}
          items={invites}
          empty={{
            icon: Inbox,
            title: 'No pending invitations',
            description: online
              ? 'When a coordinator invites you to a task, it will appear here.'
              : "You're offline, so coordinators can't send you new invitations. Go online to receive them.",
          }}
        >
          {(rows) => (
            <ul className="space-y-3">
              <AnimatePresence initial={false}>
                {rows.map((a, i) => (
                  <AssignmentCard key={a.id} a={a} index={i} canAccept={online} />
                ))}
              </AnimatePresence>
            </ul>
          )}
        </ListState>
      </Panel>
    </>
  );
}

export default function InvitationsView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Volunteer Workplace"
        title="Invitations"
        description="Tasks a volunteer coordinator has invited you to. Nothing is accepted on your behalf."
      />
      <WorkplaceGate>{() => <Invitations />}</WorkplaceGate>
    </Page>
  );
}
