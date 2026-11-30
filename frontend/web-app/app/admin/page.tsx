'use client';

// Admin — user accounts & roles, crisis event lifecycle, system health and the platform audit log.
// GET/POST /api/users, PUT /{id}/role, PUT /{id}/active; GET/POST/PUT /api/crisis-events (+/declare, /close);
// GET /api/admin/system-health; GET /api/admin/audit.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { Activity, AlertOctagon, FileSearch, Flame, KeyRound, MapPin, Plus, RefreshCw, Server, Settings, ShieldCheck, UserPlus, Users } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { ROLE_CONFIGS } from '@/lib/auth/roles';
import { allows } from '@/lib/ops/permissions';
import { admin, ai, crisis, partners } from '@/lib/ops/api';
import { findDistrict, SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';
import dynamic from 'next/dynamic';
const LocationPickerMap = dynamic(
  () => import('@/components/map/location-picker-map').then((m) => ({ default: m.LocationPickerMap })),
  {
    ssr: false,
    loading: () => (
      <div className="h-[420px] rounded-xl border border-border bg-muted/40 animate-pulse flex items-center justify-center">
        <span className="text-xs text-muted-foreground">Loading map…</span>
      </div>
    ),
  }
);
import type { AdminAuditEvent, CrisisEvent, CrisisStatus, CrisisType, Severity, UserAccount } from '@/lib/ops/types';
import type { UserRole } from '@/types';
import {
  ConfirmDialog,
  DataState,
  DataTable,
  DetailSheet,
  Field,
  FilterBar,
  FormDialog,
  KV,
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
  fmtAgo,
  fmtDate,
  fmtNum,
  humanize,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';
import { cn } from '@/lib/utils';

const ROLES: UserRole[] = ['citizen', 'emergency_coordinator', 'case_manager', 'resource_manager', 'shelter_admin', 'volunteer_coordinator', 'donor_officer', 'partner_officer', 'system_admin'];
/** "EmergencyCoordinator" → "emergency_coordinator" */
const roleKey = (r: string) => r.replace(/([a-z])([A-Z])/g, '$1_$2').toLowerCase() as UserRole;
const roleLabel = (r: string) => ROLE_CONFIGS[roleKey(r)]?.label ?? humanize(r);
const CRISIS_TYPES: CrisisType[] = ['flood', 'landslide', 'earthquake', 'cyclone', 'drought', 'other'];
const SEVERITIES: Severity[] = ['low', 'medium', 'high', 'critical'];
const CRISIS_STATUSES: CrisisStatus[] = ['planned', 'active', 'contained', 'closed'];

type Tab = 'users' | 'crises' | 'health' | 'audit';

export default function AdminPage() {
  const { user } = useAuth();
  const role = user?.role;
  const canUsers = allows(role, 'manageUsers');
  const canCrises = allows(role, 'manageCrises');
  const canAdmin = allows(role, 'adminAccess');
  // Role is known only after the session hydrates, so the default tab is derived rather than stored.
  const [tabSel, setTab] = React.useState<Tab | null>(null);
  const tab: Tab = tabSel ?? (canUsers ? 'users' : 'crises');

  const usersQ = useQuery({ queryKey: ['ops', 'admin', 'users'], queryFn: () => admin.users(), enabled: canUsers });
  const crisisQ = useQuery({ queryKey: ['ops', 'crisis-events'], queryFn: () => crisis.list() });
  const healthQ = useQuery({ queryKey: ['ops', 'admin', 'health'], queryFn: () => admin.systemHealth(), enabled: canAdmin, refetchInterval: 30_000 });

  const users = usersQ.data ?? [];
  const services = healthQ.data ?? [];
  const degraded = services.filter((s) => !['healthy', 'operational', 'ok', 'up'].includes(s.status.toLowerCase()));

  const tabs: { id: Tab; label: string; icon: typeof Users; show: boolean }[] = [
    { id: 'users', label: 'Users & roles', icon: Users, show: canUsers },
    { id: 'crises', label: 'Crisis events', icon: Flame, show: true },
    { id: 'health', label: 'System health', icon: Server, show: canAdmin },
    { id: 'audit', label: 'Audit log', icon: FileSearch, show: canAdmin },
  ];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader icon={Settings} title="Admin" subtitle="Accounts, crisis lifecycle, platform health and audit" />

        <StatGrid>
          <StatTile label="Accounts" icon={Users} value={canUsers ? fmtNum(users.length) : '—'} loading={canUsers && usersQ.isLoading} />
          <StatTile label="Active accounts" icon={ShieldCheck} tone="green" value={canUsers ? fmtNum(users.filter((u) => u.isActive).length) : '—'} loading={canUsers && usersQ.isLoading} />
          <StatTile label="Staff accounts" icon={KeyRound} tone="blue" value={canUsers ? fmtNum(users.filter((u) => u.role !== 'Citizen').length) : '—'} loading={canUsers && usersQ.isLoading} />
          <StatTile label="Active crises" icon={Flame} tone="red" value={fmtNum(crisisQ.data?.filter((c) => c.isActive).length)} loading={crisisQ.isLoading} />
          <StatTile label="Services" icon={Server} tone="navy" value={canAdmin ? fmtNum(services.length) : '—'} loading={canAdmin && healthQ.isLoading} />
          <StatTile label="Degraded" icon={AlertOctagon} tone={degraded.length ? 'red' : 'green'} value={canAdmin ? fmtNum(degraded.length) : '—'} loading={canAdmin && healthQ.isLoading} />
        </StatGrid>

        <div className="flex gap-1 overflow-x-auto border-b border-border" role="tablist">
          {tabs
            .filter((t) => t.show)
            .map((t) => (
              <button
                key={t.id}
                role="tab"
                aria-selected={tab === t.id}
                onClick={() => setTab(t.id)}
                className={cn(
                  '-mb-px flex shrink-0 items-center gap-1.5 border-b-2 px-3 py-2 text-xs font-medium',
                  tab === t.id ? 'border-[var(--brand-orange)] text-foreground' : 'border-transparent text-muted-foreground hover:text-foreground',
                )}
              >
                <t.icon className="size-3.5" /> {t.label}
              </button>
            ))}
        </div>

        {tab === 'users' && canUsers && <UsersTab q={usersQ} selfId={user?.id} />}
        {tab === 'crises' && <CrisesTab q={crisisQ} canManage={canCrises} canDeclare={allows(role, 'approveCritical')} />}
        {tab === 'health' && canAdmin && <HealthTab q={healthQ} />}
        {tab === 'audit' && canAdmin && <AuditTab />}
        {!canUsers && !canCrises && !canAdmin && <NoAccess what="Administration requires the System Admin role." />}
      </OpsPage>
    </AppShell>
  );
}

/* ─── Users ─────────────────────────────────────────────────────────────── */

function UsersTab({ q, selfId }: { q: ReturnType<typeof useQuery<UserAccount[]>>; selfId?: string }) {
  const [search, setSearch] = React.useState('');
  const [roleF, setRoleF] = React.useState('all');
  const [creating, setCreating] = React.useState(false);
  const [roleFor, setRoleFor] = React.useState<UserAccount | null>(null);
  const [toggling, setToggling] = React.useState<UserAccount | null>(null);
  const setActive = useOpsMutation((u: UserAccount) => admin.setActive(u.id, !u.isActive), {
    success: (r) => (r.isActive ? 'Account reactivated' : 'Account deactivated'),
    onSuccess: () => setToggling(null),
  });
  const rows = (q.data ?? []).filter(
    (u) => (roleF === 'all' || roleKey(u.role) === roleF) && (!search.trim() || `${u.fullName} ${u.email}`.toLowerCase().includes(search.trim().toLowerCase())),
  );
  const cols: Column<UserAccount>[] = [
    {
      key: 'n',
      header: 'User',
      cell: (u) => (
        <div>
          <p className="font-medium">
            {u.fullName} {u.id === selfId && <span className="text-[11px] text-muted-foreground">(you)</span>}
          </p>
          <p className="text-[11px] text-muted-foreground">{u.email}</p>
        </div>
      ),
    },
    { key: 'r', header: 'Role', cell: (u) => <Pill tone={u.role === 'Citizen' ? 'gray' : 'indigo'} label={roleLabel(u.role)} /> },
    { key: 's', header: 'Status', cell: (u) => <Pill value={u.isActive ? 'active' : 'closed'} label={u.isActive ? 'Active' : 'Deactivated'} /> },
    {
      key: 'a',
      header: '',
      cell: (u) =>
        u.id !== selfId && (
          <div className="flex justify-end gap-1">
            <Button size="xs" variant="outline" onClick={() => setRoleFor(u)}>
              Change role
            </Button>
            <Button size="xs" variant={u.isActive ? 'destructive' : 'outline'} onClick={() => setToggling(u)}>
              {u.isActive ? 'Deactivate' : 'Reactivate'}
            </Button>
          </div>
        ),
    },
  ];
  return (
    <Panel
      title="User accounts"
      actions={
        <>
          <FilterBar>
            <SearchInput value={search} onChange={setSearch} placeholder="Search name or email…" className="sm:w-52" />
            <NativeSelect ariaLabel="Role" value={roleF} onChange={setRoleF} options={[{ value: 'all', label: 'All roles' }, ...ROLES.map((r) => ({ value: r, label: ROLE_CONFIGS[r]?.label ?? humanize(r) }))]} />
          </FilterBar>
          <PrimaryButton onClick={() => setCreating(true)}>
            <UserPlus className="size-3.5" /> New account
          </PrimaryButton>
        </>
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No accounts match">
        <DataTable rows={rows} columns={cols} rowKey={(u) => u.id} />
      </DataState>
      {creating && <CreateUserDialog onClose={() => setCreating(false)} />}
      {roleFor && <RoleDialog u={roleFor} onClose={() => setRoleFor(null)} />}
      <ConfirmDialog
        open={!!toggling}
        onOpenChange={(o) => !o && setToggling(null)}
        title={toggling ? `${toggling.isActive ? 'Deactivate' : 'Reactivate'} ${toggling.fullName}?` : ''}
        description={toggling?.isActive ? 'They will be signed out and unable to sign in until reactivated.' : 'They will be able to sign in again.'}
        confirmLabel={toggling?.isActive ? 'Deactivate' : 'Reactivate'}
        destructive={toggling?.isActive}
        pending={setActive.isPending}
        onConfirm={() => toggling && setActive.mutate(toggling)}
      />
    </Panel>
  );
}

function CreateUserDialog({ onClose }: { onClose: () => void }) {
  const orgsQ = useQuery({ queryKey: ['ops', 'partners', 'organisations', 'active'], queryFn: () => partners.organisations({ isActive: true }) });
  const [f, setF] = React.useState({ fullName: '', email: '', password: '', role: 'case_manager' as UserRole, organisationId: '' });
  const pwOk = f.password.length >= 8 && /[A-Z]/.test(f.password) && /[a-z]/.test(f.password) && /\d/.test(f.password);
  const m = useOpsMutation(() => admin.createUser({ fullName: f.fullName.trim(), email: f.email.trim(), password: f.password, role: f.role, organisationId: f.organisationId || undefined }), {
    success: 'Account created',
    onSuccess: onClose,
  });
  return (
    <FormDialog open wide onOpenChange={(o) => !o && onClose()} title="Create account" description="Share the temporary password securely; the user can change it with “Forgot password”." submitLabel="Create account" pending={m.isPending} onSubmit={() => pwOk && m.mutate(undefined)}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Full name *" htmlFor="cu-name">
          <TextInput id="cu-name" required maxLength={200} value={f.fullName} onChange={(e) => setF({ ...f, fullName: e.target.value })} />
        </Field>
        <Field label="Email *" htmlFor="cu-email">
          <TextInput id="cu-email" type="email" required autoComplete="off" value={f.email} onChange={(e) => setF({ ...f, email: e.target.value })} />
        </Field>
        <Field label="Temporary password *" htmlFor="cu-pw" hint={f.password && !pwOk ? <span className="text-[var(--priority-critical)]">At least 8 characters with upper, lower case and a digit.</span> : 'At least 8 characters with upper, lower case and a digit.'}>
          <TextInput id="cu-pw" type="password" required autoComplete="new-password" value={f.password} onChange={(e) => setF({ ...f, password: e.target.value })} />
        </Field>
        <Field label="Role *" htmlFor="cu-role">
          <NativeSelect id="cu-role" className="w-full" value={f.role} onChange={(v) => setF({ ...f, role: v as UserRole })} options={ROLES.map((r) => ({ value: r, label: ROLE_CONFIGS[r]?.label ?? humanize(r) }))} />
        </Field>
        <Field label="Organisation" htmlFor="cu-org" className="sm:col-span-2" hint="Required for Partner Officers to send or answer partner requests.">
          <NativeSelect id="cu-org" className="w-full" value={f.organisationId} onChange={(v) => setF({ ...f, organisationId: v })} placeholder="None" options={(orgsQ.data ?? []).map((o) => ({ value: o.id, label: o.name }))} />
        </Field>
      </div>
    </FormDialog>
  );
}

function RoleDialog({ u, onClose }: { u: UserAccount; onClose: () => void }) {
  const [r, setR] = React.useState<UserRole>(roleKey(u.role));
  const m = useOpsMutation(() => admin.changeRole(u.id, r), { success: `Role updated for ${u.fullName}`, onSuccess: onClose });
  return (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title={`Change role — ${u.fullName}`} description="Role changes take effect on the user's next token refresh and are audited." submitLabel="Update role" pending={m.isPending} onSubmit={() => r !== roleKey(u.role) && m.mutate(undefined)}>
      <Field label="Role" htmlFor="rl-role">
        <NativeSelect id="rl-role" className="w-full" value={r} onChange={(v) => setR(v as UserRole)} options={ROLES.map((x) => ({ value: x, label: ROLE_CONFIGS[x]?.label ?? humanize(x) }))} />
      </Field>
    </FormDialog>
  );
}

/* ─── Crisis events ─────────────────────────────────────────────────────── */

function CrisesTab({ q, canManage, canDeclare }: { q: ReturnType<typeof useQuery<CrisisEvent[]>>; canManage: boolean; canDeclare: boolean }) {
  const [editing, setEditing] = React.useState<CrisisEvent | 'new' | null>(null);
  const [action, setAction] = React.useState<{ c: CrisisEvent; kind: 'declare' | 'close' } | null>(null);
  const declare = useOpsMutation((id: string) => crisis.declare(id), { success: 'Crisis declared active', onSuccess: () => setAction(null) });
  const close = useOpsMutation((id: string) => crisis.close(id), { success: 'Crisis closed', onSuccess: () => setAction(null) });
  const rows = q.data ?? [];
  const cols: Column<CrisisEvent>[] = [
    {
      key: 'n',
      header: 'Crisis event',
      cell: (c) => (
        <div>
          <p className="font-medium">{c.name}</p>
          <p className="text-[11px] text-muted-foreground">
            {humanize(c.type)} · {c.location?.district || c.location?.address || '—'}
          </p>
        </div>
      ),
    },
    { key: 'sev', header: 'Severity', cell: (c) => <Pill value={c.severity} /> },
    { key: 'st', header: 'Status', cell: (c) => <Pill value={c.status} /> },
    { key: 'pop', header: 'Affected', hideSm: true, cell: (c) => <span className="tabular-nums">{fmtNum(c.affectedPopulation)}</span> },
    { key: 'req', header: 'Requests', hideSm: true, cell: (c) => <span className="tabular-nums">{fmtNum(c.resolvedRequests)} / {fmtNum(c.totalRequests)} resolved</span> },
    { key: 'start', header: 'Started', hideSm: true, cell: (c) => <span className="text-muted-foreground">{fmtDate(c.startDate, false)}</span> },
    {
      key: 'a',
      header: '',
      cell: (c) =>
        canManage && (
          <div className="flex justify-end gap-1">
            <Button size="xs" variant="ghost" onClick={() => setEditing(c)}>
              Edit
            </Button>
            {canDeclare && c.status === 'planned' && (
              <Button size="xs" variant="outline" onClick={() => setAction({ c, kind: 'declare' })}>
                Declare
              </Button>
            )}
            {c.status !== 'closed' && (
              <Button size="xs" variant="destructive" onClick={() => setAction({ c, kind: 'close' })}>
                Close
              </Button>
            )}
          </div>
        ),
    },
  ];
  return (
    <Panel
      title="Crisis events"
      description={!canManage ? 'Read-only for your role' : canDeclare ? undefined : 'Declaring a crisis requires the Emergency Coordinator'}
      actions={
        canManage && (
          <PrimaryButton onClick={() => setEditing('new')}>
            <Plus className="size-3.5" /> New crisis event
          </PrimaryButton>
        )
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No crisis events">
        <DataTable rows={rows} columns={cols} rowKey={(c) => c.id} />
      </DataState>
      {editing && <CrisisDialog c={editing === 'new' ? null : editing} onClose={() => setEditing(null)} />}
      <ConfirmDialog
        open={!!action}
        onOpenChange={(o) => !o && setAction(null)}
        title={action ? `${action.kind === 'declare' ? 'Declare' : 'Close'} “${action.c.name}”?` : ''}
        description={action?.kind === 'declare' ? 'Declaring activates the crisis for intake, broadcasts and resource operations.' : 'Closing ends the crisis; it will no longer accept new requests.'}
        confirmLabel={action?.kind === 'declare' ? 'Declare crisis' : 'Close crisis'}
        destructive={action?.kind === 'close'}
        pending={declare.isPending || close.isPending}
        onConfirm={() => action && (action.kind === 'declare' ? declare.mutate(action.c.id) : close.mutate(action.c.id))}
      />
    </Panel>
  );
}

function CrisisDialog({ c, onClose }: { c: CrisisEvent | null; onClose: () => void }) {
  const [f, setF] = React.useState({
    name: c?.name ?? '',
    type: (c?.type ?? 'flood') as CrisisType,
    severity: (c?.severity ?? 'high') as Severity,
    status: (c?.status ?? 'planned') as CrisisStatus,
    description: c?.description ?? '',
    address: c?.location?.address ?? '',
    district: c?.location?.district ?? '',
    province: c?.location?.province ?? '',
    lat: c?.location?.lat != null ? String(c.location.lat) : '',
    lng: c?.location?.lng != null ? String(c.location.lng) : '',
    radiusKm: c?.operationalArea?.radiusKm != null ? String(c.operationalArea.radiusKm) : '25',
    affected: String(c?.affectedPopulation ?? 0),
    startDate: c?.startDate ? c.startDate.slice(0, 10) : '',
  });

  const onDistrictSelect = (val: string) => {
    const d = findDistrict(val);
    if (d) {
      setF((prev) => ({
        ...prev,
        district: d.name,
        province: d.province,
        lat: String(d.lat),
        lng: String(d.lng),
      }));
    } else {
      setF((prev) => ({ ...prev, district: val }));
    }
  };

  const hasGeo = f.lat !== '' && f.lng !== '';
  const location = hasGeo ? { lat: Number(f.lat), lng: Number(f.lng), address: f.address.trim() || undefined, district: f.district.trim() || undefined, province: f.province.trim() || undefined } : undefined;
  const m = useOpsMutation(
    () =>
      c
        ? crisis.update(c.id, { name: f.name.trim(), type: f.type, severity: f.severity, status: f.status, description: f.description.trim() || undefined, location, affectedPopulation: Number(f.affected) || 0 })
        : crisis.create({
            name: f.name.trim(),
            type: f.type,
            severity: f.severity,
            description: f.description.trim() || undefined,
            location,
            operationalArea: hasGeo ? { name: `${f.name.trim()} operational area`, centerLatitude: Number(f.lat), centerLongitude: Number(f.lng), radiusKm: Number(f.radiusKm) || 25 } : undefined,
            affectedPopulation: Number(f.affected) || 0,
            startDate: f.startDate ? new Date(f.startDate).toISOString() : undefined,
          }),
    { success: c ? 'Crisis event updated' : 'Crisis event created', onSuccess: onClose },
  );
  return (
    <FormDialog open wide extraWide onOpenChange={(o) => !o && onClose()} title={c ? `Edit ${c.name}` : 'New crisis event'} pending={m.isPending} onSubmit={() => m.mutate(undefined)}>
      <div className="grid gap-3.5 sm:grid-cols-3">
        <Field label="Name *" htmlFor="ce-name" className="sm:col-span-3">
          <TextInput id="ce-name" required maxLength={200} placeholder="e.g. Kelani River Basin Floods" value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        <Field label="Type" htmlFor="ce-type">
          <NativeSelect id="ce-type" className="w-full" value={f.type} onChange={(v) => setF({ ...f, type: v as CrisisType })} options={opts(CRISIS_TYPES)} />
        </Field>
        <Field label="Severity" htmlFor="ce-sev">
          <NativeSelect id="ce-sev" className="w-full" value={f.severity} onChange={(v) => setF({ ...f, severity: v as Severity })} options={opts(SEVERITIES)} />
        </Field>
        {c ? (
          <Field label="Status" htmlFor="ce-status">
            <NativeSelect id="ce-status" className="w-full" value={f.status} onChange={(v) => setF({ ...f, status: v as CrisisStatus })} options={opts(CRISIS_STATUSES)} />
          </Field>
        ) : (
          <Field label="Start date" htmlFor="ce-start">
            <TextInput id="ce-start" type="date" value={f.startDate} onChange={(e) => setF({ ...f, startDate: e.target.value })} />
          </Field>
        )}
        <Field label="Description" htmlFor="ce-desc" className="sm:col-span-3">
          <TextArea id="ce-desc" maxLength={4000} placeholder="Describe the disaster scope and emergency conditions…" value={f.description} onChange={(e) => setF({ ...f, description: e.target.value })} />
        </Field>

        {/* Interactive Sri Lanka Map Location Picker */}
        <div className="sm:col-span-3">
          <div className="mb-1.5 flex items-center justify-between">
            <span className="text-xs font-semibold text-foreground flex items-center gap-1.5">
              <MapPin className="size-3.5 text-amber-500" />
              Pin Disaster Location on Sri Lanka Map
            </span>
            {f.lat && f.lng ? (
              <span className="text-[11px] font-medium text-emerald-600 bg-emerald-500/10 px-2 py-0.5 rounded-full border border-emerald-500/20">
                ✓ Auto-pinned: {f.district || 'Selected'} ({Number(f.lat).toFixed(4)}, {Number(f.lng).toFixed(4)})
              </span>
            ) : (
              <span className="text-[11px] text-muted-foreground">
                Click map to auto-fill coordinates
              </span>
            )}
          </div>
          <LocationPickerMap
            lat={f.lat ? Number(f.lat) : null}
            lng={f.lng ? Number(f.lng) : null}
            radiusKm={Number(f.radiusKm) || 25}
            onSelect={({ lat, lng, district, province }) => {
              setF((prev) => ({
                ...prev,
                lat: String(lat),
                lng: String(lng),
                district: district,
                province: province,
              }));
            }}
          />
        </div>

        <Field label="District" htmlFor="ce-dist">
          <select
            id="ce-dist"
            value={f.district}
            onChange={(e) => onDistrictSelect(e.target.value)}
            className="w-full rounded-md border border-input bg-background px-3 py-2 text-sm ring-offset-background focus:outline-none focus:ring-2 focus:ring-ring focus:ring-offset-2"
          >
            <option value="">Select district (auto-fills coords)…</option>
            {SRI_LANKA_DISTRICTS.map((d) => (
              <option key={d.name} value={d.name}>
                {d.name} ({d.province} Province)
              </option>
            ))}
          </select>
        </Field>
        <Field label="Province" htmlFor="ce-prov">
          <TextInput id="ce-prov" value={f.province} onChange={(e) => setF({ ...f, province: e.target.value })} />
        </Field>
        <Field label="Location / address" htmlFor="ce-addr">
          <TextInput id="ce-addr" placeholder="House, street, village or landmark" value={f.address} onChange={(e) => setF({ ...f, address: e.target.value })} />
        </Field>
        <Field label="Centre latitude" htmlFor="ce-lat">
          <TextInput id="ce-lat" type="number" step="any" min={-90} max={90} value={f.lat} onChange={(e) => setF({ ...f, lat: e.target.value })} />
        </Field>
        <Field label="Centre longitude" htmlFor="ce-lng">
          <TextInput id="ce-lng" type="number" step="any" min={-180} max={180} value={f.lng} onChange={(e) => setF({ ...f, lng: e.target.value })} />
        </Field>
        <Field label="Affected population" htmlFor="ce-pop">
          <TextInput id="ce-pop" type="number" min={0} value={f.affected} onChange={(e) => setF({ ...f, affected: e.target.value })} />
        </Field>
        <Field label="Operational coverage radius (km)" htmlFor="ce-radius" className="sm:col-span-3">
          <div className="flex flex-wrap items-center gap-2">
            <TextInput id="ce-radius" type="number" min={1} max={500} value={f.radiusKm} onChange={(e) => setF({ ...f, radiusKm: e.target.value })} className="w-28" />
            <div className="flex gap-1.5 text-xs">
              {[10, 25, 50, 100].map((r) => (
                <button
                  key={r}
                  type="button"
                  onClick={() => setF({ ...f, radiusKm: String(r) })}
                  className={cn(
                    'rounded-md border px-2.5 py-1 text-xs transition-colors',
                    f.radiusKm === String(r)
                      ? 'border-primary bg-primary text-primary-foreground font-semibold'
                      : 'border-border bg-background hover:bg-muted text-muted-foreground',
                  )}
                >
                  {r} km
                </button>
              ))}
            </div>
            <span className="text-xs text-muted-foreground">
              (Live coverage circle dynamically updates on map above)
            </span>
          </div>
        </Field>
      </div>
    </FormDialog>
  );
}

/* ─── System health ─────────────────────────────────────────────────────── */

function HealthTab({ q }: { q: ReturnType<typeof useQuery<import('@/lib/ops/types').SystemService[]>> }) {
  const aiHealthQ = useQuery({
    queryKey: ['ops', 'ai', 'health'],
    queryFn: () => ai.health(),
    refetchInterval: 30_000,
  });
  const aiH = aiHealthQ.data;
  const rows = q.data ?? [];
  return (
    <Panel
      title="System health"
      description="Refreshes every 30 seconds"
      actions={
        <Button size="sm" variant="outline" className="gap-1.5" onClick={() => { q.refetch(); aiHealthQ.refetch(); }} disabled={q.isFetching}>
          <RefreshCw className={cn('size-3.5', q.isFetching && 'animate-spin')} /> Refresh
        </Button>
      }
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No services reported">
        <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-3">
          {rows.map((s) => (
            <div key={s.id} className="rounded-xl border border-border p-3">
              <div className="flex items-center justify-between gap-2">
                <p className="flex items-center gap-1.5 text-sm font-semibold">
                  <Activity className="size-3.5 text-muted-foreground" /> {s.name}
                </p>
                <Pill value={s.status.toLowerCase()} />
              </div>
              <p className="mt-1 text-[11px] text-muted-foreground">
                Checked {fmtAgo(s.lastChecked)}
                {s.responseTimeMs != null ? ` · ${fmtNum(s.responseTimeMs)} ms` : ''}
                {s.outboxBacklogCount != null ? ` · ${fmtNum(s.outboxBacklogCount)} queued` : ''}
              </p>
              {s.id === 'svc-ai' && aiH && (
                <p className="mt-1.5 text-[11px] text-muted-foreground">
                  Model {aiH.model} · Key {aiH.apiKeyPresent ? 'SET' : 'NOT SET'} · Calls (1h) {aiH.callsLastHour} · Fallbacks {aiH.fallbackCountLastHour}
                </p>
              )}
              {s.fallbackMessage && <p className="mt-2 rounded-md bg-amber-50 p-2 text-[11px] text-amber-800 dark:bg-amber-950/30 dark:text-amber-300">{s.fallbackMessage}</p>}
              {!!s.recentFailures?.length && (
                <ul className="mt-2 space-y-1 text-[11px]">
                  {s.recentFailures.slice(0, 3).map((f) => (
                    <li key={f.messageId} className="text-muted-foreground">
                      <span className="font-medium text-foreground">{f.type}</span> · {f.attemptCount} attempts · {fmtAgo(f.occurredAtUtc)}
                      {f.lastError && <span className="block truncate">{f.lastError}</span>}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          ))}
        </div>
      </DataState>
    </Panel>
  );
}

/* ─── Audit log ─────────────────────────────────────────────────────────── */

function AuditTab() {
  const [search, setSearch] = React.useState('');
  const [entity, setEntity] = React.useState('');
  const [aiOnly, setAiOnly] = React.useState(false);
  const [from, setFrom] = React.useState('');
  const [to, setTo] = React.useState('');
  const [open, setOpen] = React.useState<AdminAuditEvent | null>(null);
  const params = {
    search: search.trim() || undefined,
    entityType: entity.trim() || undefined,
    aiRelated: aiOnly || undefined,
    from: from ? new Date(from).toISOString() : undefined,
    to: to ? new Date(to + 'T23:59:59').toISOString() : undefined,
    pageSize: 200,
  };
  const q = useQuery({ queryKey: ['ops', 'admin', 'audit', params], queryFn: () => admin.audit(params) });
  const rows = q.data ?? [];
  const cols: Column<AdminAuditEvent>[] = [
    { key: 't', header: 'Time', cell: (a) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(a.timestamp)}</span> },
    { key: 'u', header: 'Actor', cell: (a) => `${a.userName || 'System'}${a.userRole ? ` · ${roleLabel(a.userRole)}` : ''}` },
    { key: 'a', header: 'Action', cell: (a) => <span className="font-medium">{humanize(a.action)}</span> },
    { key: 'e', header: 'Entity', cell: (a) => humanize(a.entityType) },
    { key: 'd', header: 'Details', hideSm: true, cell: (a) => <span className="line-clamp-1 max-w-sm text-muted-foreground">{a.details ?? '—'}</span> },
    { key: 'ai', header: '', hideSm: true, cell: (a) => (a.aiRelated ? <Pill tone="purple" label="AI" /> : null) },
  ];
  return (
    <Panel
      title="Audit log"
      description="Immutable record of security-relevant and operational actions"
      actions={
        <FilterBar>
          <SearchInput value={search} onChange={setSearch} placeholder="Search…" className="sm:w-44" />
          <TextInput aria-label="Entity type" placeholder="Entity type" value={entity} onChange={(e) => setEntity(e.target.value)} className="w-28" />
          <TextInput aria-label="From date" type="date" value={from} onChange={(e) => setFrom(e.target.value)} className="w-36" />
          <TextInput aria-label="To date" type="date" value={to} onChange={(e) => setTo(e.target.value)} className="w-36" />
          <label className="flex items-center gap-1.5 text-xs">
            <input type="checkbox" checked={aiOnly} onChange={(e) => setAiOnly(e.target.checked)} className="accent-[var(--brand-orange)]" /> AI only
          </label>
        </FilterBar>
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No audit events" emptyText="No events match these filters.">
        <DataTable rows={rows} columns={cols} rowKey={(a) => a.id} onRowClick={setOpen} dense />
      </DataState>
      <DetailSheet open={!!open} onOpenChange={(o) => !o && setOpen(null)} title={open ? humanize(open.action) : ''} description={open ? fmtDate(open.timestamp) : undefined}>
        {open && (
          <>
            <KV
              items={[
                ['Actor', open.userName || 'System'],
                ['Role', open.userRole ? roleLabel(open.userRole) : '—'],
                ['Entity', humanize(open.entityType)],
                ['Entity id', <span key="e" className="font-mono text-[11px]">{open.entityId ?? '—'}</span>],
                ['IP address', open.ipAddress ?? '—'],
                ['AI related', open.aiRelated ? 'Yes' : 'No'],
                ['Original value', open.originalValue ?? '—'],
                ['New value', open.newValue ?? '—'],
              ]}
            />
            {open.details && <p className="whitespace-pre-wrap rounded-lg bg-[var(--surface)] p-3 text-xs dark:bg-background">{open.details}</p>}
          </>
        )}
      </DetailSheet>
    </Panel>
  );
}
