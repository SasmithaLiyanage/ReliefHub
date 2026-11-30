'use client';

// Donors — campaigns, donations, fund allocation, expenditures and transparency.
// GET/POST /api/donations, PUT /{id}/review, GET/POST /{id}/allocations, GET /donations/expenditures,
// GET /donations/transparency/{campaignId}, GET/POST /api/donors, GET/POST/PUT /api/campaigns (+/expenditures).

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Banknote, Flag, Gift, HandCoins, HeartHandshake, Package, Plus, ReceiptText, ShieldAlert, Target, Users } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { donations as api, logistics, partners } from '@/lib/ops/api';
import type { Campaign, CampaignStatus, Donation, DonationType } from '@/lib/ops/types';
import { CrisisPicker, useCrisisScope } from '@/components/ops/crisis-scope';
import { SimpleBars } from '@/components/ops/charts';
import {
  ConfirmDialog,
  DataState,
  DataTable,
  DetailSheet,
  Field,
  FilterBar,
  FormDialog,
  KV,
  Meter,
  NativeSelect,
  NoAccess,
  OpsPage,
  PageHeader,
  Panel,
  Pill,
  PrimaryButton,
  SearchInput,
  SectionTitle,
  StatGrid,
  StatTile,
  TextArea,
  TextInput,
  fmtDate,
  fmtMoney,
  fmtNum,
  fmtPct,
  humanize,
  localToIso,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';

const CAMPAIGN_STATUSES: CampaignStatus[] = ['draft', 'active', 'completed', 'cancelled'];

export default function DonorsPage() {
  const { user } = useAuth();
  const canView = allows(user?.role, 'viewDonations');
  const canManage = allows(user?.role, 'manageDonations');
  const { crisisId } = useCrisisScope();

  const [type, setType] = React.useState('all');
  const [campaignId, setCampaignId] = React.useState('all');
  const [suspicious, setSuspicious] = React.useState(false);
  const [search, setSearch] = React.useState('');
  const [recording, setRecording] = React.useState(false);
  const [editingCampaign, setEditingCampaign] = React.useState<Campaign | 'new' | null>(null);
  const [transparencyId, setTransparencyId] = React.useState<string | null>(null);
  const [open, setOpen] = React.useState<Donation | null>(null);

  const campQ = useQuery({ queryKey: ['ops', 'donations', 'campaigns', crisisId], queryFn: () => api.campaigns({ crisisEventId: crisisId || undefined }), enabled: canView });
  const donorsQ = useQuery({ queryKey: ['ops', 'donations', 'donors'], queryFn: () => api.donors(), enabled: canView });
  const params = {
    crisisEventId: crisisId || undefined,
    type: type === 'all' ? undefined : (type as DonationType),
    campaignId: campaignId === 'all' ? undefined : campaignId,
    suspicious: suspicious || undefined,
    search: search.trim() || undefined,
  };
  const donQ = useQuery({ queryKey: ['ops', 'donations', 'list', params], queryFn: () => api.list(params), enabled: canView });

  const camps = campQ.data ?? [];
  const dons = donQ.data ?? [];
  const monetary = dons.filter((d) => d.type === 'monetary');
  const raised = monetary.reduce((s, d) => s + (d.amount ?? 0), 0);
  const allocated = monetary.reduce((s, d) => s + (d.allocatedAmount ?? 0), 0);
  const currency = monetary[0]?.currency ?? camps[0]?.currency ?? 'LKR';

  const cols: Column<Donation>[] = [
    { key: 'd', header: 'Received', cell: (d) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(d.createdAt)}</span> },
    { key: 'donor', header: 'Donor', cell: (d) => <span className="font-medium">{d.donorName}</span> },
    {
      key: 'what',
      header: 'Contribution',
      cell: (d) =>
        d.type === 'monetary' ? (
          <span className="tabular-nums">{fmtMoney(d.amount, d.currency)}</span>
        ) : (
          <span className="inline-flex items-center gap-1">
            <Package className="size-3" />
            {d.items?.length ? d.items.map((i) => `${fmtNum(i.quantity)} ${i.unit} ${i.name}`).join(', ') : 'Material'}
          </span>
        ),
    },
    { key: 'camp', header: 'Campaign', hideSm: true, cell: (d) => d.campaignName ?? '—' },
    { key: 'alloc', header: 'Allocated', hideSm: true, cell: (d) => (d.type === 'monetary' ? <span className="tabular-nums">{fmtMoney(d.allocatedAmount, d.currency)}</span> : '—') },
    { key: 's', header: 'Status', cell: (d) => <Pill value={d.status} /> },
    {
      key: 'f',
      header: 'Review',
      cell: (d) => (d.isFlagged ? <Pill tone="red" label="Flagged" /> : d.isSuspicious ? <Pill tone="amber" label="Suspicious" /> : <span className="text-muted-foreground">—</span>),
    },
  ];

  if (!canView)
    return (
      <AppShell>
        <OpsPage>
          <PageHeader icon={HeartHandshake} title="Donors" />
          <NoAccess what="Donation records are available to Donor Officers and System Admins." />
        </OpsPage>
      </AppShell>
    );

  return (
    <AppShell>
      <OpsPage>
        <PageHeader
          icon={HeartHandshake}
          title="Donors"
          subtitle="Campaigns, contributions and how every rupee is allocated"
          actions={
            canManage && (
              <>
                <Button size="sm" variant="outline" className="gap-1.5" onClick={() => setEditingCampaign('new')}>
                  <Target className="size-3.5" /> New campaign
                </Button>
                <PrimaryButton onClick={() => setRecording(true)}>
                  <Plus className="size-3.5" /> Record donation
                </PrimaryButton>
              </>
            )
          }
        />

        <StatGrid>
          <StatTile label="Monetary received" icon={Banknote} tone="green" value={fmtMoney(raised, currency)} loading={donQ.isLoading} hint={`${monetary.length} gifts in view`} />
          <StatTile label="Allocated" icon={HandCoins} tone="blue" value={fmtMoney(allocated, currency)} loading={donQ.isLoading} hint={raised ? `${fmtPct((allocated / raised) * 100, 0)} of received` : undefined} />
          <StatTile label="Material gifts" icon={Gift} tone="purple" value={fmtNum(dons.length - monetary.length)} loading={donQ.isLoading} />
          <StatTile label="Donors" icon={Users} value={fmtNum(donorsQ.data?.length)} loading={donorsQ.isLoading} />
          <StatTile label="Active campaigns" icon={Target} tone="orange" value={fmtNum(camps.filter((c) => c.status === 'active').length)} loading={campQ.isLoading} />
          <StatTile label="Needs review" icon={ShieldAlert} tone="red" value={fmtNum(dons.filter((d) => d.isSuspicious || d.isFlagged).length)} loading={donQ.isLoading} />
        </StatGrid>

        <Panel title="Campaigns" bodyClassName="p-3">
          <DataState query={campQ} empty={!camps.length} emptyTitle="No campaigns" emptyText={canManage ? 'Create a campaign to start collecting donations.' : undefined} rows={2}>
            <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
              {camps.map((c) => {
                const pct = c.goalAmount ? (c.raisedAmount / c.goalAmount) * 100 : 0;
                return (
                  <div key={c.id} className="rounded-xl border border-border bg-card p-4">
                    <div className="flex items-start justify-between gap-2">
                      <p className="font-heading text-sm font-semibold">{c.name}</p>
                      <Pill value={c.status} />
                    </div>
                    <p className="mt-1 line-clamp-2 text-[11px] text-muted-foreground">{c.description}</p>
                    <div className="mt-3 flex items-baseline justify-between text-xs">
                      <span className="font-semibold tabular-nums">{fmtMoney(c.raisedAmount, c.currency)}</span>
                      <span className="text-muted-foreground">of {fmtMoney(c.goalAmount, c.currency)}</span>
                    </div>
                    <div className="mt-1.5">
                      <Meter value={pct} tone="green" />
                    </div>
                    <div className="mt-3 flex items-center justify-between text-[11px] text-muted-foreground">
                      <span>
                        {fmtNum(c.donorCount)} donors · {fmtPct(pct, 0)}
                      </span>
                      <span className="flex gap-1">
                        <Button size="xs" variant="ghost" onClick={() => setTransparencyId(c.id)}>
                          Transparency
                        </Button>
                        {canManage && (
                          <Button size="xs" variant="ghost" onClick={() => setEditingCampaign(c)}>
                            Edit
                          </Button>
                        )}
                      </span>
                    </div>
                  </div>
                );
              })}
            </div>
          </DataState>
        </Panel>

        <Panel
          title="Donations"
          actions={
            <FilterBar>
              <SearchInput value={search} onChange={setSearch} placeholder="Search donor or reference…" className="sm:w-52" />
              <NativeSelect ariaLabel="Type" value={type} onChange={setType} options={opts(['monetary', 'material'], 'All types')} />
              <NativeSelect ariaLabel="Campaign" value={campaignId} onChange={setCampaignId} options={[{ value: 'all', label: 'All campaigns' }, ...camps.map((c) => ({ value: c.id, label: c.name }))]} />
              <label className="flex items-center gap-1.5 text-xs">
                <input type="checkbox" checked={suspicious} onChange={(e) => setSuspicious(e.target.checked)} className="accent-[var(--brand-orange)]" /> Suspicious only
              </label>
            </FilterBar>
          }
          bodyClassName="p-3"
        >
          <DataState query={donQ} empty={!dons.length} emptyTitle="No donations" emptyText="Recorded donations appear here.">
            <DataTable rows={dons} columns={cols} rowKey={(d) => d.id} onRowClick={setOpen} />
          </DataState>
        </Panel>

        <ExpendituresPanel campaigns={camps} canManage={canManage} />
      </OpsPage>

      {recording && <RecordDonationDialog campaigns={camps.filter((c) => c.status === 'active')} onClose={() => setRecording(false)} />}
      {editingCampaign && <CampaignDialog campaign={editingCampaign === 'new' ? null : editingCampaign} crisisId={crisisId} onClose={() => setEditingCampaign(null)} />}
      {transparencyId && <TransparencySheet campaignId={transparencyId} onClose={() => setTransparencyId(null)} />}
      {open && <DonationSheet donation={open} canManage={canManage} onClose={() => setOpen(null)} />}
    </AppShell>
  );
}

function DonationSheet({ donation: d, canManage, onClose }: { donation: Donation; canManage: boolean; onClose: () => void }) {
  const allocQ = useQuery({ queryKey: ['ops', 'donations', 'allocations', d.id], queryFn: () => api.allocations(d.id) });
  const [flagDlg, setFlagDlg] = React.useState<boolean | null>(null);
  const [allocating, setAllocating] = React.useState(false);
  const review = useOpsMutation((v: { flag: boolean; reason: string }) => api.review(d.id, v.flag, v.reason || undefined), {
    success: (_, v) => (v.flag ? 'Donation flagged for review' : 'Flag cleared'),
    onSuccess: () => {
      setFlagDlg(null);
      onClose();
    },
  });
  const remaining = (d.amount ?? 0) - (d.allocatedAmount ?? 0);
  return (
    <DetailSheet open onOpenChange={(o) => !o && onClose()} title={d.type === 'monetary' ? fmtMoney(d.amount, d.currency) : 'Material donation'} description={`${d.donorName} · ${fmtDate(d.createdAt)}`}>
      <div className="flex flex-wrap items-center gap-1.5">
        <Pill value={d.status} />
        <Pill tone="gray" value={d.type} />
        {d.isSuspicious && <Pill tone="amber" label="Suspicious" />}
        {d.isFlagged && <Pill tone="red" label="Flagged" />}
        {canManage && (
          <div className="ml-auto flex gap-1.5">
            <Button size="sm" variant="outline" className="gap-1" onClick={() => setFlagDlg(!d.isFlagged)}>
              <Flag className="size-3.5" /> {d.isFlagged ? 'Clear flag' : 'Flag'}
            </Button>
            {d.type === 'monetary' && remaining > 0 && !d.isFlagged && (
              <PrimaryButton onClick={() => setAllocating(true)}>
                <HandCoins className="size-3.5" /> Allocate funds
              </PrimaryButton>
            )}
          </div>
        )}
      </div>
      {(d.suspiciousReason || d.flagReason) && <p className="rounded-lg bg-amber-50 p-2.5 text-xs text-amber-800 dark:bg-amber-950/30 dark:text-amber-300">{d.flagReason || d.suspiciousReason}</p>}
      <KV
        items={[
          ['Campaign', d.campaignName ?? '—'],
          ['Payment reference', d.paymentReference ?? '—'],
          ['Allocated', d.type === 'monetary' ? fmtMoney(d.allocatedAmount, d.currency) : '—'],
          ['Unallocated', d.type === 'monetary' ? fmtMoney(remaining, d.currency) : '—'],
        ]}
      />
      {d.items?.length ? (
        <div className="space-y-1">
          <SectionTitle>Items</SectionTitle>
          <ul className="text-xs">
            {d.items.map((i, k) => (
              <li key={k}>
                {fmtNum(i.quantity)} {i.unit} — {i.name}
              </li>
            ))}
          </ul>
        </div>
      ) : null}
      <div className="space-y-2">
        <SectionTitle>Fund allocations</SectionTitle>
        <DataState query={allocQ} empty={!allocQ.data?.length} emptyTitle="Not allocated yet" rows={2}>
          <ul className="divide-y divide-border rounded-lg border border-border">
            {(allocQ.data ?? []).map((a) => (
              <li key={a.id} className="flex items-center justify-between gap-2 px-3 py-2 text-xs">
                <div>
                  <p className="font-medium">{a.purpose}</p>
                  <p className="text-[11px] text-muted-foreground">{fmtDate(a.allocatedAtUtc)}</p>
                </div>
                <span className="tabular-nums">{fmtMoney(a.amount, d.currency)}</span>
              </li>
            ))}
          </ul>
        </DataState>
      </div>
      <ConfirmDialog
        open={flagDlg !== null}
        onOpenChange={(o) => !o && setFlagDlg(null)}
        title={flagDlg ? 'Flag donation for review' : 'Clear review flag'}
        noteLabel="Reason"
        noteRequired={!!flagDlg}
        confirmLabel={flagDlg ? 'Flag' : 'Clear flag'}
        pending={review.isPending}
        onConfirm={(reason) => review.mutate({ flag: !!flagDlg, reason })}
      />
      {allocating && <AllocateDialog donation={d} max={remaining} onClose={() => setAllocating(false)} />}
    </DetailSheet>
  );
}

function AllocateDialog({ donation, max, onClose }: { donation: Donation; max: number; onClose: () => void }) {
  const [f, setF] = React.useState({ crisisEventId: donation.crisisEventId ?? '', amount: String(max), purpose: '' });
  const m = useOpsMutation(() => api.allocate(donation.id, { crisisEventId: f.crisisEventId, amount: Number(f.amount), purpose: f.purpose.trim() }), {
    success: 'Funds allocated',
    onSuccess: onClose,
  });
  return (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title="Allocate donated funds" description={`Up to ${fmtMoney(max, donation.currency)} is unallocated.`} submitLabel="Allocate" pending={m.isPending} onSubmit={() => f.crisisEventId && m.mutate(undefined)}>
      <Field label="Crisis event *" htmlFor="da-crisis">
        <CrisisPicker id="da-crisis" value={f.crisisEventId} onChange={(v) => setF({ ...f, crisisEventId: v })} />
      </Field>
      <Field label={`Amount (${donation.currency}) *`} htmlFor="da-amount">
        <TextInput id="da-amount" type="number" min={0.01} max={max} step="0.01" required value={f.amount} onChange={(e) => setF({ ...f, amount: e.target.value })} />
      </Field>
      <Field label="Purpose *" htmlFor="da-purpose">
        <TextArea id="da-purpose" required maxLength={1000} value={f.purpose} onChange={(e) => setF({ ...f, purpose: e.target.value })} placeholder="Dry rations for Kelaniya shelters" />
      </Field>
    </FormDialog>
  );
}

function RecordDonationDialog({ campaigns, onClose }: { campaigns: Campaign[]; onClose: () => void }) {
  const donorsQ = useQuery({ queryKey: ['ops', 'donations', 'donors'], queryFn: () => api.donors() });
  const typesQ = useQuery({ queryKey: ['ops', 'logistics', 'types'], queryFn: () => logistics.resourceTypes() });
  const [registering, setRegistering] = React.useState(false);
  const [f, setF] = React.useState({
    type: 'monetary' as DonationType,
    donorId: '',
    anonymous: false,
    campaignId: campaigns[0]?.id ?? '',
    amount: '',
    currency: campaigns[0]?.currency ?? 'LKR',
    itemName: '',
    quantity: '',
    unit: '',
    resourceTypeId: '',
    description: '',
  });
  const rt = typesQ.data?.find((t) => t.id === f.resourceTypeId);
  const m = useOpsMutation(
    () =>
      api.record({
        type: f.type,
        campaignId: f.campaignId || undefined,
        donorId: f.anonymous ? undefined : f.donorId || undefined,
        isAnonymous: f.anonymous,
        ...(f.type === 'monetary'
          ? { amount: Number(f.amount), currency: f.currency }
          : {
              items: [{ name: f.itemName.trim() || rt?.name || 'Item', quantity: Number(f.quantity), unit: f.unit.trim() || rt?.unit || 'units' }],
              resourceTypeId: f.resourceTypeId || undefined,
              quantity: Number(f.quantity),
              materialDescription: f.description.trim() || undefined,
            }),
      }),
    { success: 'Donation recorded', onSuccess: onClose },
  );
  return (
    <FormDialog
      open
      wide
      onOpenChange={(o) => !o && onClose()}
      title="Record donation"
      description="Recorded donations are screened automatically for anomalies."
      submitLabel="Record"
      pending={m.isPending}
      onSubmit={() => (f.anonymous || f.donorId) && m.mutate(undefined)}
    >
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Type *" htmlFor="rd-type">
          <NativeSelect id="rd-type" className="w-full" value={f.type} onChange={(v) => setF({ ...f, type: v as DonationType })} options={opts(['monetary', 'material'])} />
        </Field>
        <Field label="Campaign" htmlFor="rd-camp" hint="Defaults to the first active campaign.">
          <NativeSelect id="rd-camp" className="w-full" value={f.campaignId} onChange={(v) => setF({ ...f, campaignId: v })} placeholder="Default" options={campaigns.map((c) => ({ value: c.id, label: c.name }))} />
        </Field>
        <Field
          label="Donor *"
          htmlFor="rd-donor"
          className="sm:col-span-2"
          hint={
            <button type="button" className="text-[var(--brand-orange)] hover:underline" onClick={() => setRegistering(true)}>
              Register an organisational donor
            </button>
          }
        >
          <div className="flex items-center gap-3">
            <NativeSelect
              id="rd-donor"
              className="flex-1"
              disabled={f.anonymous}
              value={f.donorId}
              onChange={(v) => setF({ ...f, donorId: v })}
              placeholder={donorsQ.isLoading ? 'Loading…' : 'Select donor…'}
              options={(donorsQ.data ?? []).filter((d) => !d.isAnonymous).map((d) => ({ value: d.id, label: `${d.displayName}${d.email ? ` · ${d.email}` : ''}` }))}
            />
            <label className="flex shrink-0 items-center gap-1.5 text-xs">
              <input type="checkbox" checked={f.anonymous} onChange={(e) => setF({ ...f, anonymous: e.target.checked })} className="accent-[var(--brand-orange)]" /> Anonymous
            </label>
          </div>
        </Field>
        {f.type === 'monetary' ? (
          <>
            <Field label="Amount *" htmlFor="rd-amount">
              <TextInput id="rd-amount" type="number" min={0.01} step="0.01" required value={f.amount} onChange={(e) => setF({ ...f, amount: e.target.value })} />
            </Field>
            <Field label="Currency" htmlFor="rd-cur">
              <TextInput id="rd-cur" maxLength={3} minLength={3} value={f.currency} onChange={(e) => setF({ ...f, currency: e.target.value.toUpperCase() })} />
            </Field>
          </>
        ) : (
          <>
            <Field label="Resource type" htmlFor="rd-rt">
              <NativeSelect id="rd-rt" className="w-full" value={f.resourceTypeId} onChange={(v) => setF({ ...f, resourceTypeId: v })} placeholder="Other / not catalogued" options={(typesQ.data ?? []).map((t) => ({ value: t.id, label: `${t.name} (${t.unit})` }))} />
            </Field>
            <Field label="Item name" htmlFor="rd-item">
              <TextInput id="rd-item" maxLength={150} value={f.itemName} onChange={(e) => setF({ ...f, itemName: e.target.value })} placeholder={rt?.name ?? 'Rice bags'} />
            </Field>
            <Field label="Quantity *" htmlFor="rd-qty">
              <TextInput id="rd-qty" type="number" min={0.01} step="any" required value={f.quantity} onChange={(e) => setF({ ...f, quantity: e.target.value })} />
            </Field>
            <Field label="Unit" htmlFor="rd-unit">
              <TextInput id="rd-unit" maxLength={30} value={f.unit} onChange={(e) => setF({ ...f, unit: e.target.value })} placeholder={rt?.unit ?? 'kg'} />
            </Field>
            <Field label="Description" htmlFor="rd-desc" className="sm:col-span-2">
              <TextArea id="rd-desc" maxLength={1000} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
            </Field>
          </>
        )}
      </div>
      {registering && <RegisterDonorDialog onClose={() => setRegistering(false)} onCreated={(id) => setF((x) => ({ ...x, donorId: id, anonymous: false }))} />}
    </FormDialog>
  );
}

function RegisterDonorDialog({ onClose, onCreated }: { onClose: () => void; onCreated: (id: string) => void }) {
  const orgsQ = useQuery({ queryKey: ['ops', 'partners', 'organisations', 'active'], queryFn: () => partners.organisations({ isActive: true }) });
  const [f, setF] = React.useState({ displayName: '', email: '', organisationId: '' });
  const m = useOpsMutation(() => api.registerDonor({ displayName: f.displayName.trim(), email: f.email.trim() || undefined, organisationId: f.organisationId }), {
    success: 'Donor registered',
    onSuccess: (d) => {
      onCreated(d.id);
      onClose();
    },
  });
  return (
    <FormDialog
      open
      onOpenChange={(o) => !o && onClose()}
      title="Register organisational donor"
      description="Individual donors create their own donor profile when they sign in and give; officers register donating organisations here."
      submitLabel="Register"
      pending={m.isPending}
      onSubmit={() => f.organisationId && m.mutate(undefined)}
    >
      <Field label="Organisation *" htmlFor="dn-org">
        <NativeSelect
          id="dn-org"
          className="w-full"
          required
          value={f.organisationId}
          onChange={(v) => setF({ ...f, organisationId: v, displayName: f.displayName || orgsQ.data?.find((o) => o.id === v)?.name || '' })}
          placeholder="Select…"
          options={(orgsQ.data ?? []).map((o) => ({ value: o.id, label: o.name }))}
        />
      </Field>
      <Field label="Display name *" htmlFor="dn-name">
        <TextInput id="dn-name" required maxLength={200} value={f.displayName} onChange={(e) => setF({ ...f, displayName: e.target.value })} />
      </Field>
      <Field label="Email" htmlFor="dn-email">
        <TextInput id="dn-email" type="email" maxLength={200} value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} />
      </Field>
    </FormDialog>
  );
}

const isoToDate = (iso?: string | null) => (iso ? iso.slice(0, 10) : '');

function CampaignDialog({ campaign: c, crisisId, onClose }: { campaign: Campaign | null; crisisId: string; onClose: () => void }) {
  const [f, setF] = React.useState({
    name: c?.name ?? '',
    description: c?.description ?? '',
    crisisEventId: c?.crisisEventId ?? crisisId,
    goalAmount: c ? String(c.goalAmount) : '',
    currency: c?.currency ?? 'LKR',
    startDate: isoToDate(c?.startDate),
    endDate: isoToDate(c?.endDate),
    status: (c?.status ?? 'active') as CampaignStatus,
  });
  const common = {
    name: f.name.trim(),
    description: f.description.trim(),
    goalAmount: Number(f.goalAmount),
    startDate: localToIso(f.startDate),
    endDate: localToIso(f.endDate),
    status: f.status,
  };
  const m = useOpsMutation(() => (c ? api.updateCampaign(c.id, common) : api.createCampaign({ ...common, crisisEventId: f.crisisEventId, currency: f.currency })), {
    success: c ? 'Campaign updated' : 'Campaign created',
    onSuccess: onClose,
  });
  return (
    <FormDialog open wide onOpenChange={(o) => !o && onClose()} title={c ? `Edit ${c.name}` : 'New campaign'} pending={m.isPending} onSubmit={() => (c || f.crisisEventId) && m.mutate(undefined)}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Name *" htmlFor="cp-name" className="sm:col-span-2">
          <TextInput id="cp-name" required maxLength={200} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        <Field label="Description *" htmlFor="cp-desc" className="sm:col-span-2">
          <TextArea id="cp-desc" required maxLength={2000} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
        </Field>
        {!c && (
          <Field label="Crisis event *" htmlFor="cp-crisis">
            <CrisisPicker id="cp-crisis" value={f.crisisEventId} onChange={(v) => setF({ ...f, crisisEventId: v })} />
          </Field>
        )}
        <Field label="Status" htmlFor="cp-status">
          <NativeSelect id="cp-status" className="w-full" value={f.status} onChange={(v) => setF({ ...f, status: v as CampaignStatus })} options={opts(CAMPAIGN_STATUSES)} />
        </Field>
        <Field label="Goal amount *" htmlFor="cp-goal">
          <TextInput id="cp-goal" type="number" min={0} step="1" required value={f.goalAmount} onChange={(e) => setF({ ...f, goalAmount: e.target.value })} />
        </Field>
        {!c && (
          <Field label="Currency" htmlFor="cp-cur">
            <TextInput id="cp-cur" maxLength={3} minLength={3} value={f.currency} onChange={(e) => setF({ ...f, currency: e.target.value.toUpperCase() })} />
          </Field>
        )}
        <Field label="Start date" htmlFor="cp-start">
          <TextInput id="cp-start" type="date" value={f.startDate} onChange={(e) => setF({ ...f, startDate: e.target.value })} />
        </Field>
        <Field label="End date" htmlFor="cp-end">
          <TextInput id="cp-end" type="date" value={f.endDate} onChange={(e) => setF({ ...f, endDate: e.target.value })} />
        </Field>
      </div>
    </FormDialog>
  );
}

function TransparencySheet({ campaignId, onClose }: { campaignId: string; onClose: () => void }) {
  const q = useQuery({ queryKey: ['ops', 'donations', 'transparency', campaignId], queryFn: () => api.transparency(campaignId) });
  const t = q.data;
  return (
    <DetailSheet open onOpenChange={(o) => !o && onClose()} title={t?.campaignName ?? 'Campaign transparency'} description="Public transparency report for this campaign">
      <DataState query={q} rows={5}>
        {t && (
          <>
            <KV
              cols={3}
              items={[
                ['Goal', fmtMoney(t.goalAmount, t.currency)],
                ['Raised', fmtMoney(t.totalRaised, t.currency)],
                ['Allocated', fmtMoney(t.totalAllocated, t.currency)],
                ['Spent', fmtMoney(t.totalSpent, t.currency)],
                ['Remaining', fmtMoney(t.remainingBalance, t.currency)],
                ['Utilisation', fmtPct(t.utilizationRatePct, 0)],
                ['Donors', fmtNum(t.donorCount)],
                ['Monetary gifts', fmtNum(t.monetaryDonationCount)],
                ['Material gifts', fmtNum(t.materialDonationCount)],
              ]}
            />
            <div className="space-y-2">
              <SectionTitle>Spending by category</SectionTitle>
              {t.expendituresByCategory.length ? (
                <SimpleBars horizontal height={Math.max(120, t.expendituresByCategory.length * 32)} name="Spent" x="category" y="amount" data={t.expendituresByCategory} fmt={(v) => fmtMoney(v, t.currency)} />
              ) : (
                <p className="text-xs text-muted-foreground">No expenditures recorded yet.</p>
              )}
            </div>
            <div className="space-y-2">
              <SectionTitle>Recent contributions</SectionTitle>
              <ul className="divide-y divide-border text-xs">
                {t.recentContributions.map((c) => (
                  <li key={c.donationId} className="flex justify-between py-1.5">
                    <span>
                      {c.donorDisplayName} <span className="text-muted-foreground">· {fmtDate(c.receivedAtUtc, false)}</span>
                    </span>
                    <span className="tabular-nums">{c.type === 'monetary' ? fmtMoney(c.amount, c.currency) : 'Material'}</span>
                  </li>
                ))}
                {!t.recentContributions.length && <li className="py-1.5 text-muted-foreground">No contributions yet.</li>}
              </ul>
            </div>
          </>
        )}
      </DataState>
    </DetailSheet>
  );
}

function ExpendituresPanel({ campaigns, canManage }: { campaigns: Campaign[]; canManage: boolean }) {
  const [campaignId, setCampaignId] = React.useState('all');
  const [adding, setAdding] = React.useState(false);
  const q = useQuery({ queryKey: ['ops', 'donations', 'expenditures', campaignId], queryFn: () => api.expenditures(campaignId === 'all' ? undefined : campaignId) });
  const byId = new Map(campaigns.map((c) => [c.id, c]));
  const rows = q.data ?? [];
  return (
    <Panel
      title={
        <span className="inline-flex items-center gap-1.5">
          <ReceiptText className="size-4" /> Expenditures
        </span>
      }
      actions={
        <>
          <NativeSelect ariaLabel="Campaign" value={campaignId} onChange={setCampaignId} options={[{ value: 'all', label: 'All campaigns' }, ...campaigns.map((c) => ({ value: c.id, label: c.name }))]} />
          {canManage && campaigns.length > 0 && (
            <PrimaryButton onClick={() => setAdding(true)}>
              <Plus className="size-3.5" /> Record expenditure
            </PrimaryButton>
          )}
        </>
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No expenditures" rows={2}>
        <DataTable
          rows={rows}
          rowKey={(e) => e.id}
          columns={[
            { key: 'd', header: 'Spent', cell: (e) => <span className="text-muted-foreground">{fmtDate(e.spentAtUtc, false)}</span> },
            { key: 'c', header: 'Campaign', cell: (e) => byId.get(e.campaignId)?.name ?? '—' },
            { key: 'cat', header: 'Category', cell: (e) => humanize(e.category) },
            { key: 'desc', header: 'Description', hideSm: true, cell: (e) => <span className="line-clamp-1 max-w-sm">{e.description}</span> },
            { key: 'a', header: 'Amount', cell: (e) => <span className="tabular-nums">{fmtMoney(e.amount, byId.get(e.campaignId)?.currency)}</span> },
          ]}
        />
      </DataState>
      {adding && <ExpenditureDialog campaigns={campaigns} initial={campaignId === 'all' ? campaigns[0]?.id ?? '' : campaignId} onClose={() => setAdding(false)} />}
    </Panel>
  );
}

function ExpenditureDialog({ campaigns, initial, onClose }: { campaigns: Campaign[]; initial: string; onClose: () => void }) {
  const [f, setF] = React.useState({ campaignId: initial, amount: '', category: '', description: '', spentAt: '' });
  const m = useOpsMutation(() => api.recordExpenditure(f.campaignId, { amount: Number(f.amount), category: f.category.trim(), description: f.description.trim(), spentAtUtc: localToIso(f.spentAt) }), {
    success: 'Expenditure recorded',
    onSuccess: onClose,
  });
  return (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title="Record expenditure" pending={m.isPending} onSubmit={() => f.campaignId && m.mutate(undefined)}>
      <Field label="Campaign *" htmlFor="ex-camp">
        <NativeSelect id="ex-camp" className="w-full" required value={f.campaignId} onChange={(v) => setF({ ...f, campaignId: v })} options={campaigns.map((c) => ({ value: c.id, label: c.name }))} />
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Amount *" htmlFor="ex-amt">
          <TextInput id="ex-amt" type="number" min={0.01} step="0.01" required value={f.amount} onChange={(e) => setF({ ...f, amount: e.target.value })} />
        </Field>
        <Field label="Category *" htmlFor="ex-cat">
          <TextInput id="ex-cat" required maxLength={100} value={f.category} onChange={(e) => setF({ ...f, category: e.target.value })} placeholder="Food, transport…" />
        </Field>
      </div>
      <Field label="Description *" htmlFor="ex-desc">
        <TextArea id="ex-desc" required maxLength={2000} value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
      </Field>
      <Field label="Spent on" htmlFor="ex-date">
        <TextInput id="ex-date" type="date" value={f.spentAt} onChange={(e) => setF({ ...f, spentAt: e.target.value })} />
      </Field>
    </FormDialog>
  );
}
