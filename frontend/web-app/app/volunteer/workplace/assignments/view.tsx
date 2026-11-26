'use client';

import { AnimatePresence } from 'motion/react';
import { Compass, ListChecks } from 'lucide-react';
import { useMyAssignments } from '@/components/user-portal/queries';
import { ButtonLink, Page, PageHeader, Panel } from '@/components/user-portal/ui';
import { AssignmentCard, ListState, WorkplaceGate } from '@/components/volunteer-workplace/workplace-ui';

function Assignments() {
  const query = useMyAssignments();
  const active = (query.data ?? []).filter((a) => a.status === 'accepted');
  return (
    <Panel
      title="Active assignments"
      description="Start a task when you begin and mark it complete with the hours you worked. Going offline never cancels these."
    >
      <ListState
        query={query}
        items={active}
        empty={{
          icon: ListChecks,
          title: 'No active assignments',
          description: 'Accept an opportunity or a coordinator invitation and it will appear here.',
          action: (
            <ButtonLink href="/volunteer/workplace/opportunities" icon={Compass}>
              Browse opportunities
            </ButtonLink>
          ),
        }}
      >
        {(rows) => (
          <ul className="space-y-3">
            <AnimatePresence initial={false}>
              {rows.map((a, i) => (
                <AssignmentCard key={a.id} a={a} index={i} />
              ))}
            </AnimatePresence>
          </ul>
        )}
      </ListState>
    </Panel>
  );
}

export default function AssignmentsView() {
  return (
    <Page>
      <PageHeader
        eyebrow="Volunteer Workplace"
        title="My Assignments"
        description="Track the volunteer work you've committed to."
      />
      <WorkplaceGate>{() => <Assignments />}</WorkplaceGate>
    </Page>
  );
}
