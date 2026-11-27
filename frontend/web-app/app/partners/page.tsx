'use client';

// Partners — partner organisations and inter-agency requests.
// GET/POST/PUT /api/organisations, GET/POST /api/partner-requests, PUT /api/partner-requests/{id}/respond.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Building2, Check, Clock, Handshake, Inbox, Plus, Send, X } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { logistics, partners, type OrganisationInput } from '@/lib/ops/api';
import type { Organisation, OrganisationType, PartnerRequest, PartnerRequestType } from '@/lib/ops/types';
import { CrisisPicker, useCrisisScope } from '@/components/ops/crisis-scope';
import {
  ConfirmDialog,
  DataState,
  DataTable,
  Field,
  FilterBar,
  FormDialog,
  NativeSelect,
  NoAccess,
  OpsPage,
  PageHeader,
  Panel,
  Pill,
  PrimaryButton,
  SearchInput,
  StatGrid,
  StatTile,
  TextArea,
  TextInput,
  fmtDate,
  fmtNum,
  humanize,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';

const ORG_TYPES: OrganisationType[] = ['government', 'ngo', 'international', 'private'];
const REQ_TYPES: PartnerRequestType[] = ['resource_request', 'personnel_request', 'coordination'];

export default function PartnersPage() {
  const { user } = useAuth();
  const canManageOrgs = allows(user?.role, 'managePartners');
  const canRequests = allows(user?.role, 'partnerRequests');
  const { crisisId } = useCrisisScope();

  const [orgSearch, setOrgSearch] = React.useState('');
  const [orgType, setOrgType] = React.useState('all');
  const [editing, setEditing] = React.useState<Organisation | 'new' | null>(null);
  const [reqStatus, setReqStatus] = React.useState('all');
  const [creating, setCreating] = React.useState(false);
  const [responding, setResponding] = React.useState<{ r: PartnerRequest; status: 'accepted' | 'declined' } | null>(null);

  const orgQ = useQuery({ queryKey: ['ops', 'partners', 'organisations', 'all'], queryFn: () => partners.organisations() });
  const reqQ = useQuery({
    queryKey: ['ops', 'partners', 'requests', { crisisId, reqStatus }],
    queryFn: () => partners.requests({ crisisEventId: crisisId || undefined, status: reqStatus === 'all' ? undefined : (reqStatus as PartnerRequest['status']) }),
    enabled: canRequests,
  });
  const respond = useOpsMutation((v: { id: string; status: 'accepted' | 'declined'; notes: string }) => partners.respond(v.id, v.status, v.notes || undefined), {
    success: (_, v) => `Request ${v.status}`,
    onSuccess: () => setResponding(null),
  });

  const orgs = orgQ.data ?? [];
  const shownOrgs = orgs.filter((o) => (orgType === 'all' || o.type === orgType) && (!orgSearch.trim() || o.name.toLowerCase().includes(orgSearch.trim().toLowerCase())));
  const reqs = reqQ.data ?? [];

  const orgCols: Column<Organisation>[] = [
    {
      key: 'n',
      header: 'Organisation',
      cell: (o) => (
        <div>
          <p className="font-medium">{o.name}</p>
          <p className="text-[11px] text-muted-foreground">{o.country || '—'}</p>
        </div>
      ),
    },
    { key: 't', header: 'Type', cell: (o) => <Pill tone="indigo" value={o.type} label={o.type === 'ngo' ? 'NGO' : undefined} /> },
    {
      key: 'c',
      header: 'Contact',
      hideSm: true,
      cell: (o) => (
        <div className="text-[11px]">
          <p>{o.contactPerson || '—'}</p>
          <p className="text-muted-foreground">{[o.contactEmail, o.contactPhone].filter(Boolean).join(' · ')}</p>
        </div>
      ),
    },
    { key: 'm', header: 'Members', hideSm: true, cell: (o) => <span className="tabular-nums">{fmtNum(o.memberCount)}</span> },
    { key: 's', header: 'Status', cell: (o) => <Pill value={o.isActive ? 'active' : 'closed'} label={o.isActive ? 'Active' : 'Inactive'} /> },
    {
      key: 'a',
      header: '',
      cell: (o) =>
        canManageOrgs && (
          <Button size="xs" variant="ghost" onClick={() => setEditing(o)}>
            Edit
          </Button>
        ),
    },
  ];

  const reqCols: Column<PartnerRequest>[] = [
    { key: 'd', header: 'Sent', cell: (r) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(r.createdAt)}</span> },
    {
      key: 'route',
      header: 'From → To',
      cell: (r) => (
        <span className="text-[11px]">
          <span className="font-medium">{r.fromOrganisationName}</span> → <span className="font-medium">{r.toOrganisationName}</span>
        </span>
      ),
    },
    { key: 't', header: 'Type', cell: (r) => humanize(r.type) },
    {
      key: 'desc',
      header: 'Request',
      cell: (r) => (
        <div className="max-w-sm">
          <p className="line-clamp-2">{r.description}</p>
          {r.resourceTypeName && (
            <p className="text-[11px] text-muted-foreground">
              {r.resourceTypeName}
              {r.quantity != null ? ` × ${fmtNum(r.quantity)}` : ''}
            </p>
          )}
        </div>
      ),
    },
    { key: 'cr', header: 'Crisis', hideSm: true, cell: (r) => r.crisisEventName ?? '—' },
    { key: 's', header: 'Status', cell: (r) => <Pill value={r.status} /> },
    {
      key: 'a',
      header: '',
      cell: (r) =>
        r.status === 'pending' && (
          <div className="flex justify-end gap-1">
            <Button size="xs" variant="outline" onClick={() => setResponding({ r, status: 'accepted' })}>
              <Check className="size-3" /> Accept
            </Button>
            <Button size="xs" variant="destructive" onClick={() => setResponding({ r, status: 'declined' })}>
              <X className="size-3" /> Decline
            </Button>
          </div>
        ),
    },
  ];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader icon={Handshake} title="Partners" subtitle="Partner organisations and inter-agency coordination requests" />

        <StatGrid className="xl:grid-cols-5">
          <StatTile label="Organisations" icon={Building2} value={fmtNum(orgs.length)} loading={orgQ.isLoading} />
          <StatTile label="Active partners" icon={Building2} tone="green" value={fmtNum(orgs.filter((o) => o.isActive).length)} loading={orgQ.isLoading} />
          <StatTile label="Requests" icon={Send} tone="blue" value={canRequests ? fmtNum(reqs.length) : '—'} loading={canRequests && reqQ.isLoading} hint={canRequests ? 'in current scope' : 'partner officers & coordinators'} />
          <StatTile label="Pending" icon={Clock} tone="amber" value={canRequests ? fmtNum(reqs.filter((r) => r.status === 'pending').length) : '—'} loading={canRequests && reqQ.isLoading} />
          <StatTile label="Accepted" icon={Check} tone="green" value={canRequests ? fmtNum(reqs.filter((r) => r.status === 'accepted').length) : '—'} loading={canRequests && reqQ.isLoading} />
        </StatGrid>

        <Panel
          title={
            <span className="inline-flex items-center gap-1.5">
              <Inbox className="size-4" /> Partner requests
            </span>
          }
          description="Accept or decline requests addressed to your organisation"
          actions={
            canRequests && (
              <>
                <NativeSelect ariaLabel="Request status" value={reqStatus} onChange={setReqStatus} options={opts(['pending', 'accepted', 'declined'], 'All statuses')} />
                <PrimaryButton onClick={() => setCreating(true)}>
                  <Send className="size-3.5" /> New request
                </PrimaryButton>
              </>
            )
          }
          bodyClassName="p-3"
        >
          {canRequests ? (
            <DataState query={reqQ} empty={!reqs.length} emptyTitle="No partner requests" emptyText="Requests sent to or from your organisation appear here.">
              <DataTable rows={reqs} columns={reqCols} rowKey={(r) => r.id} />
            </DataState>
          ) : (
            <NoAccess what="Partner requests are handled by Partner Officers and the Emergency Coordinator." />
          )}
        </Panel>

        <Panel
          title="Organisations"
          actions={
            <>
              <FilterBar>
                <SearchInput value={orgSearch} onChange={setOrgSearch} placeholder="Search organisations…" className="sm:w-52" />
                <NativeSelect ariaLabel="Organisation type" value={orgType} onChange={setOrgType} options={opts(ORG_TYPES, 'All types')} />
              </FilterBar>
              {canManageOrgs && (
                <PrimaryButton onClick={() => setEditing('new')}>
                  <Plus className="size-3.5" /> New organisation
                </PrimaryButton>
              )}
            </>
          }
          bodyClassName="p-3"
        >
          <DataState query={orgQ} empty={!shownOrgs.length} emptyTitle="No organisations">
            <DataTable rows={shownOrgs} columns={orgCols} rowKey={(o) => o.id} />
          </DataState>
        </Panel>
      </OpsPage>

      {editing && <OrgDialog org={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      {creating && <RequestDialog orgs={orgs.filter((o) => o.isActive)} defaultCrisis={crisisId} onClose={() => setCreating(false)} />}
      <ConfirmDialog
        open={!!responding}
        onOpenChange={(o) => !o && setResponding(null)}
        title={responding ? `${responding.status === 'accepted' ? 'Accept' : 'Decline'} request from ${responding.r.fromOrganisationName}?` : ''}
        description={responding?.r.description}
        noteLabel="Response notes"
        confirmLabel={responding?.status === 'accepted' ? 'Accept' : 'Decline'}
        destructive={responding?.status === 'declined'}
        pending={respond.isPending}
        onConfirm={(notes) => responding && respond.mutate({ id: responding.r.id, status: responding.status, notes })}
      />
    </AppShell>
  );
}

function OrgDialog({ org, onClose }: { org: Organisation | null; onClose: () => void }) {
  const [f, setF] = React.useState({
    name: org?.name ?? '',
    type: (org?.type ?? 'ngo') as OrganisationType,
    contactPerson: org?.contactPerson ?? '',
    contactEmail: org?.contactEmail ?? '',
    contactPhone: org?.contactPhone ?? '',
    memberCount: String(org?.memberCount ?? 0),
    country: org?.country ?? 'Sri Lanka',
    isActive: org?.isActive ?? true,
  });
  const body: OrganisationInput = {
    name: f.name.trim(),
    type: f.type,
    contactPerson: f.contactPerson.trim() || undefined,
    contactEmail: f.contactEmail.trim() || undefined,
    contactPhone: f.contactPhone.trim() || undefined,
    memberCount: Number(f.memberCount) || 0,
    country: f.country.trim() || undefined,
    location: org?.location ?? undefined,
  };
  const m = useOpsMutation(() => (org ? partners.updateOrganisation(org.id, { ...body, isActive: f.isActive }) : partners.createOrganisation(body)), {
    success: org ? 'Organisation updated' : 'Organisation added',
    onSuccess: onClose,
  });
  return (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title={org ? `Edit ${org.name}` : 'New organisation'} pending={m.isPending} onSubmit={() => m.mutate(undefined)} wide>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Name *" htmlFor="org-name">
          <TextInput id="org-name" required maxLength={200} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        <Field label="Type *" htmlFor="org-type">
          <NativeSelect id="org-type" className="w-full" value={f.type} onChange={(v) => setF({ ...f, type: v as OrganisationType })} options={ORG_TYPES.map((t) => ({ value: t, label: t === 'ngo' ? 'NGO' : humanize(t) }))} />
        </Field>
        <Field label="Contact person" htmlFor="org-cp">
          <TextInput id="org-cp" value={f.contactPerson} onChange={(e) => setF({ ...f, contactPerson: e.target.value })} />
        </Field>
        <Field label="Contact email" htmlFor="org-email">
          <TextInput id="org-email" type="email" value={f.contactEmail} onChange={(e) => setF({ ...f, contactEmail: e.target.value })} />
        </Field>
        <Field label="Contact phone" htmlFor="org-phone">
          <TextInput id="org-phone" type="tel" value={f.contactPhone} onChange={(e) => setF({ ...f, contactPhone: e.target.value })} />
        </Field>
        <Field label="Members" htmlFor="org-members">
          <TextInput id="org-members" type="number" min={0} value={f.memberCount} onChange={(e) => setF({ ...f, memberCount: e.target.value })} />
        </Field>
        <Field label="Country" htmlFor="org-country">
          <TextInput id="org-country" value={f.country} onChange={(e) => setF({ ...f, country: e.target.value })} />
        </Field>
      </div>
      {org && (
        <label className="flex items-center gap-2 text-xs">
          <input type="checkbox" checked={f.isActive} onChange={(e) => setF({ ...f, isActive: e.target.checked })} className="accent-[var(--brand-orange)]" /> Active partner
        </label>
      )}
    </FormDialog>
  );
}

function RequestDialog({ orgs, defaultCrisis, onClose }: { orgs: Organisation[]; defaultCrisis: string; onClose: () => void }) {
  const typesQ = useQuery({ queryKey: ['ops', 'logistics', 'types'], queryFn: () => logistics.resourceTypes() });
  const [f, setF] = React.useState({ to: '', from: '', type: 'resource_request' as PartnerRequestType, description: '', resourceTypeId: '', quantity: '', crisisEventId: defaultCrisis });
  const type = typesQ.data?.find((t) => t.id === f.resourceTypeId);
  const m = useOpsMutation(
    () =>
      partners.createRequest({
        toOrganisationId: f.to,
        fromOrganisationId: f.from || undefined,
        type: f.type,
        description: f.description.trim(),
        resourceTypeId: f.type === 'resource_request' ? f.resourceTypeId || undefined : undefined,
        quantity: f.type === 'resource_request' && f.quantity ? Number(f.quantity) : undefined,
        unit: type?.unit,
        crisisEventId: f.crisisEventId,
      }),
    { success: 'Partner request sent', onSuccess: onClose },
  );
  return (
    <FormDialog open wide onOpenChange={(o) => !o && onClose()} title="New partner request" submitLabel="Send request" pending={m.isPending} onSubmit={() => f.to && f.crisisEventId && f.description.trim() && m.mutate(undefined)}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="To organisation *" htmlFor="pr-to">
          <NativeSelect id="pr-to" className="w-full" required value={f.to} onChange={(v) => setF({ ...f, to: v })} placeholder="Select…" options={orgs.map((o) => ({ value: o.id, label: o.name }))} />
        </Field>
        <Field label="On behalf of" htmlFor="pr-from" hint="Leave blank to send as your own organisation.">
          <NativeSelect id="pr-from" className="w-full" value={f.from} onChange={(v) => setF({ ...f, from: v })} placeholder="My organisation" options={orgs.filter((o) => o.id !== f.to).map((o) => ({ value: o.id, label: o.name }))} />
        </Field>
        <Field label="Crisis event *" htmlFor="pr-crisis">
          <CrisisPicker id="pr-crisis" value={f.crisisEventId} onChange={(v) => setF({ ...f, crisisEventId: v })} />
        </Field>
        <Field label="Type *" htmlFor="pr-type">
          <NativeSelect id="pr-type" className="w-full" value={f.type} onChange={(v) => setF({ ...f, type: v as PartnerRequestType })} options={opts(REQ_TYPES)} />
        </Field>
        {f.type === 'resource_request' && (
          <>
            <Field label="Resource type *" htmlFor="pr-res">
              <NativeSelect id="pr-res" className="w-full" required value={f.resourceTypeId} onChange={(v) => setF({ ...f, resourceTypeId: v })} placeholder="Select…" options={(typesQ.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (${t.unit})` }))} />
            </Field>
            <Field label={`Quantity${type ? ` (${type.unit})` : ''} *`} htmlFor="pr-qty">
              <TextInput id="pr-qty" type="number" min={0} step="any" required value={f.quantity} onChange={(e) => setF({ ...f, quantity: e.target.value })} />
            </Field>
          </>
        )}
      </div>
      <Field label="Description *" htmlFor="pr-desc">
        <TextArea id="pr-desc" required maxLength={2000} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
      </Field>
    </FormDialog>
  );
}
