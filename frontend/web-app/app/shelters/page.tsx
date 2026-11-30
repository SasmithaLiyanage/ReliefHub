'use client';

// Shelters — capacity board, facilities and household placement.
// GET/POST/PUT /api/shelters, /{id}/facilities, /{id}/allocations, /{id}/check-in, /{id}/check-out.

import * as React from 'react';
import dynamic from 'next/dynamic';
import { useQuery } from '@tanstack/react-query';
import { Accessibility, BedDouble, DoorOpen, Home, LogIn, LogOut, MapPin, Phone, Plus, Trash2, Users } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { partners, requests, shelters as api, type ShelterInput } from '@/lib/ops/api';
import type { FacilityType, Shelter, ShelterAllocation, ShelterStatus } from '@/lib/ops/types';
import { useCrisisScope } from '@/components/ops/crisis-scope';
import { OPEN_STATUSES } from '@/components/ops/request-detail';
import { findDistrict, SRI_LANKA_DISTRICTS } from '@/lib/geo/sri-lanka';

const LocationPickerMap = dynamic(
  () => import('@/components/map/location-picker-map').then((m) => ({ default: m.LocationPickerMap })),
  {
    ssr: false,
    loading: () => (
      <div className="flex h-[380px] w-full items-center justify-center rounded-xl border border-border bg-muted/40 animate-pulse">
        <span className="text-xs text-muted-foreground">Loading location picker map…</span>
      </div>
    ),
  }
);
import {
  DataState,
  DetailSheet,
  Field,
  FilterBar,
  FormDialog,
  KV,
  Meter,
  NativeSelect,
  OpsPage,
  PageHeader,
  Pill,
  PrimaryButton,
  SearchInput,
  SectionTitle,
  StatGrid,
  StatTile,
  TextInput,
  fmtDate,
  fmtNum,
  fmtPct,
  humanize,
  opts,
  useOpsMutation,
} from '@/components/ops/kit';

const STATUSES: ShelterStatus[] = ['open', 'full', 'planned', 'closed'];
const FACILITIES: FacilityType[] = ['medical', 'water', 'food', 'sanitation', 'power', 'wheelchair', 'childcare', 'isolation', 'other'];

export default function SheltersPage() {
  const { user } = useAuth();
  const canManage = allows(user?.role, 'manageShelters');
  const { crisisId } = useCrisisScope();
  const [search, setSearch] = React.useState('');
  const [status, setStatus] = React.useState('all');
  const [district, setDistrict] = React.useState('all');
  const [openId, setOpenId] = React.useState<string | null>(null);
  const [editing, setEditing] = React.useState<Shelter | 'new' | null>(null);

  const q = useQuery({
    queryKey: ['ops', 'shelters', { crisisId, status }],
    queryFn: () => api.list({ crisisEventId: crisisId || undefined, status: status === 'all' ? undefined : (status as ShelterStatus) }),
  });
  const all = React.useMemo(() => q.data ?? [], [q.data]);
  const districts = [...new Set(all.map((s) => s.location?.district).filter(Boolean) as string[])].sort();
  const rows = all.filter(
    (s) => (district === 'all' || s.location?.district === district) && (!search.trim() || `${s.name} ${s.location?.address ?? ''}`.toLowerCase().includes(search.trim().toLowerCase())),
  );
  const cap = all.reduce((n, s) => n + s.totalCapacity, 0);
  const occ = all.reduce((n, s) => n + s.currentOccupancy, 0);
  const selected = all.find((s) => s.id === openId) ?? null;

  return (
    <AppShell>
      <OpsPage>
        <PageHeader
          icon={Home}
          title="Shelters"
          subtitle="Capacity, facilities and household placement"
          actions={
            canManage && (
              <PrimaryButton onClick={() => setEditing('new')}>
                <Plus className="size-3.5" /> New shelter
              </PrimaryButton>
            )
          }
        />

        <StatGrid>
          <StatTile label="Shelters" icon={Home} value={fmtNum(all.length)} loading={q.isLoading} />
          <StatTile label="Open" icon={DoorOpen} tone="green" value={fmtNum(all.filter((s) => s.status === 'open').length)} loading={q.isLoading} />
          <StatTile label="Full" icon={BedDouble} tone="orange" value={fmtNum(all.filter((s) => s.status === 'full').length)} loading={q.isLoading} />
          <StatTile label="Occupants" icon={Users} tone="blue" value={fmtNum(occ)} loading={q.isLoading} hint={`of ${fmtNum(cap)} capacity`} />
          <StatTile label="Beds free" icon={BedDouble} tone="green" value={fmtNum(all.reduce((n, s) => n + s.availableCapacity, 0))} loading={q.isLoading} />
          <StatTile label="Occupancy" icon={Users} tone="amber" value={cap ? fmtPct((occ / cap) * 100, 0) : '—'} loading={q.isLoading} />
        </StatGrid>

        <FilterBar>
          <SearchInput value={search} onChange={setSearch} placeholder="Search shelter or address…" />
          <NativeSelect ariaLabel="Status" value={status} onChange={setStatus} options={opts(STATUSES, 'All statuses')} />
          <NativeSelect ariaLabel="District" value={district} onChange={setDistrict} options={[{ value: 'all', label: 'All districts' }, ...districts.map((d) => ({ value: d, label: d }))]} />
        </FilterBar>

        <DataState query={q} empty={!rows.length} rows={6} emptyTitle="No shelters" emptyText={canManage ? 'Register the first shelter with “New shelter”.' : 'No shelters match these filters.'}>
          <div className="grid gap-3 sm:grid-cols-2 xl:grid-cols-3">
            {rows.map((s) => {
              const pct = s.totalCapacity ? (s.currentOccupancy / s.totalCapacity) * 100 : 0;
              return (
                <button
                  key={s.id}
                  type="button"
                  onClick={() => setOpenId(s.id)}
                  className="rounded-xl border border-border bg-card p-4 text-left shadow-sm transition hover:border-[var(--brand-orange)]"
                >
                  <div className="flex items-start justify-between gap-2">
                    <div className="min-w-0">
                      <p className="truncate font-heading text-sm font-semibold">{s.name}</p>
                      <p className="truncate text-[11px] text-muted-foreground">{[s.location?.address, s.location?.district].filter(Boolean).join(' · ') || '—'}</p>
                    </div>
                    <Pill value={s.status} />
                  </div>
                  <div className="mt-3 flex items-baseline justify-between text-xs">
                    <span className="tabular-nums">
                      <span className="text-lg font-bold text-[var(--navy)] dark:text-white">{fmtNum(s.currentOccupancy)}</span>
                      <span className="text-muted-foreground"> / {fmtNum(s.totalCapacity)}</span>
                    </span>
                    <span className="text-muted-foreground">{fmtNum(s.availableCapacity)} free</span>
                  </div>
                  <div className="mt-1.5">
                    <Meter value={pct} tone={pct >= 90 ? 'red' : pct >= 70 ? 'orange' : 'green'} />
                  </div>
                  <div className="mt-3 flex flex-wrap gap-1">
                    {s.isAccessible && <Pill tone="blue" label="Accessible" />}
                    {s.facilities.slice(0, 4).map((f) => (
                      <Pill key={f} tone="gray" value={f} />
                    ))}
                    {s.facilities.length > 4 && <Pill tone="gray" label={`+${s.facilities.length - 4}`} />}
                  </div>
                </button>
              );
            })}
          </div>
        </DataState>
      </OpsPage>

      {selected && <ShelterSheet shelter={selected} canManage={canManage} crisisId={crisisId} onClose={() => setOpenId(null)} onEdit={() => setEditing(selected)} />}
      {editing && <ShelterDialog shelter={editing === 'new' ? null : editing} crisisId={crisisId} onClose={() => setEditing(null)} />}
    </AppShell>
  );
}

function ShelterSheet({ shelter: s, canManage, crisisId, onClose, onEdit }: { shelter: Shelter; canManage: boolean; crisisId: string; onClose: () => void; onEdit: () => void }) {
  const facQ = useQuery({ queryKey: ['ops', 'shelters', 'facilities', s.id], queryFn: () => api.facilities(s.id) });
  const allocQ = useQuery({ queryKey: ['ops', 'shelters', 'allocations', s.id], queryFn: () => api.allocations(s.id), enabled: canManage });
  const [placing, setPlacing] = React.useState(false);
  const [newFac, setNewFac] = React.useState<FacilityType>('water');

  const upsert = useOpsMutation((v: { type: FacilityType; isAvailable: boolean; notes?: string }) => api.upsertFacility(s.id, v), { success: 'Facility saved' });
  const remove = useOpsMutation((id: string) => api.deleteFacility(s.id, id), { success: 'Facility removed' });
  const checkIn = useOpsMutation((a: ShelterAllocation) => api.checkIn(s.id, { allocationId: a.id, peopleCount: a.peopleCount }), { success: 'Household checked in' });
  const checkOut = useOpsMutation((a: ShelterAllocation) => api.checkOut(s.id, a.id), { success: 'Household checked out' });

  const facs = facQ.data ?? [];
  const allocs = (allocQ.data ?? []).filter((a) => a.status === 'reserved' || a.status === 'checked_in');
  const past = (allocQ.data ?? []).filter((a) => a.status !== 'reserved' && a.status !== 'checked_in');

  return (
    <DetailSheet open onOpenChange={(o) => !o && onClose()} title={s.name} description={[s.location?.address, s.location?.district, s.location?.province].filter(Boolean).join(', ')}>
      <div className="flex flex-wrap items-center gap-2">
        <Pill value={s.status} />
        {s.isAccessible && (
          <Pill
            tone="blue"
            label={
              <span className="inline-flex items-center gap-1">
                <Accessibility className="size-3" /> Accessible
              </span>
            }
          />
        )}
        {canManage && (
          <div className="ml-auto flex gap-2">
            <Button size="sm" variant="outline" onClick={onEdit}>
              Edit
            </Button>
            <PrimaryButton onClick={() => setPlacing(true)} disabled={s.status === 'closed'}>
              <LogIn className="size-3.5" /> Place household
            </PrimaryButton>
          </div>
        )}
      </div>
      <KV
        cols={3}
        items={[
          ['Occupancy', `${fmtNum(s.currentOccupancy)} / ${fmtNum(s.totalCapacity)}`],
          ['Available beds', fmtNum(s.availableCapacity)],
          ['Contact', s.contactPerson || '—'],
          [
            'Phone',
            s.contactPhone ? (
              <a key="p" href={`tel:${s.contactPhone}`} className="inline-flex items-center gap-1 text-[var(--brand-orange)]">
                <Phone className="size-3" /> {s.contactPhone}
              </a>
            ) : (
              '—'
            ),
          ],
          ['Services', s.services?.length ? s.services.join(', ') : '—'],
          ['Accessibility', s.accessibilityFeatures?.length ? s.accessibilityFeatures.join(', ') : '—'],
        ]}
      />

      <div className="space-y-2">
        <SectionTitle
          actions={
            canManage && (
              <div className="flex items-center gap-1.5">
                <NativeSelect ariaLabel="Facility type" value={newFac} onChange={(v) => setNewFac(v as FacilityType)} options={opts(FACILITIES)} />
                <Button size="xs" variant="outline" disabled={upsert.isPending} onClick={() => upsert.mutate({ type: newFac, isAvailable: true })}>
                  <Plus className="size-3" /> Add
                </Button>
              </div>
            )
          }
        >
          Facilities
        </SectionTitle>
        <DataState query={facQ} empty={!facs.length} emptyTitle="No facilities recorded" rows={2}>
          <ul className="divide-y divide-border rounded-lg border border-border">
            {facs.map((f) => (
              <li key={f.id} className="flex items-center justify-between gap-2 px-3 py-2 text-xs">
                <span className="font-medium">{humanize(f.type)}</span>
                <div className="flex items-center gap-2">
                  {canManage ? (
                    <label className="flex items-center gap-1.5">
                      <input
                        type="checkbox"
                        checked={f.isAvailable}
                        onChange={(e) => upsert.mutate({ type: f.type, isAvailable: e.target.checked, notes: f.notes ?? undefined })}
                        className="accent-[var(--brand-orange)]"
                      />
                      Available
                    </label>
                  ) : (
                    <Pill value={f.isAvailable ? 'available' : 'unavailable'} />
                  )}
                  {canManage && (
                    <Button size="icon-xs" variant="ghost" aria-label={`Remove ${f.type}`} disabled={remove.isPending} onClick={() => remove.mutate(f.id)}>
                      <Trash2 className="size-3" />
                    </Button>
                  )}
                </div>
              </li>
            ))}
          </ul>
        </DataState>
      </div>

      {canManage && (
        <div className="space-y-2">
          <SectionTitle>Households</SectionTitle>
          <DataState query={allocQ} empty={!allocs.length} emptyTitle="No current households" rows={2}>
            <ul className="divide-y divide-border rounded-lg border border-border">
              {allocs.map((a) => (
                <li key={a.id} className="flex flex-wrap items-center justify-between gap-2 px-3 py-2 text-xs">
                  <div>
                    <p className="font-medium">
                      {a.headOfHousehold} <span className="text-muted-foreground">· {a.peopleCount} people</span>
                    </p>
                    <p className="text-[11px] text-muted-foreground">
                      {a.status === 'checked_in' ? `Checked in ${fmtDate(a.checkedInAtUtc)}` : `Reserved ${fmtDate(a.allocatedAtUtc)}`}
                    </p>
                  </div>
                  <div className="flex items-center gap-1.5">
                    <Pill value={a.status} />
                    {a.status === 'reserved' && (
                      <Button size="xs" variant="outline" disabled={checkIn.isPending} onClick={() => checkIn.mutate(a)}>
                        <LogIn className="size-3" /> Check in
                      </Button>
                    )}
                    {a.status === 'checked_in' && (
                      <Button size="xs" variant="outline" disabled={checkOut.isPending} onClick={() => checkOut.mutate(a)}>
                        <LogOut className="size-3" /> Check out
                      </Button>
                    )}
                  </div>
                </li>
              ))}
            </ul>
          </DataState>
          {past.length > 0 && <p className="text-[11px] text-muted-foreground">{past.length} past placement(s) (checked out or cancelled).</p>}
        </div>
      )}

      {placing && <PlaceDialog shelter={s} crisisId={crisisId} onClose={() => setPlacing(false)} />}
    </DetailSheet>
  );
}

function PlaceDialog({ shelter, crisisId, onClose }: { shelter: Shelter; crisisId: string; onClose: () => void }) {
  const reqQ = useQuery({
    queryKey: ['ops', 'requests', 'list', { crisisId, category: 'shelter' }],
    queryFn: () => requests.list({ crisisEventId: crisisId || undefined, category: 'shelter', pageSize: 200 }),
  });
  const [f, setF] = React.useState({ head: '', people: '1', requestId: '', needs: '', now: true });
  const m = useOpsMutation(
    () =>
      api.reserve(shelter.id, {
        headOfHousehold: f.head.trim(),
        peopleCount: Number(f.people),
        requestId: f.requestId || undefined,
        specialNeeds: f.needs.split(',').map((x) => x.trim()).filter(Boolean),
        checkInImmediately: f.now,
      }),
    { success: f.now ? 'Household checked in' : 'Beds reserved', onSuccess: onClose },
  );
  const open = (reqQ.data?.items ?? []).filter((r) => OPEN_STATUSES.includes(r.status));
  return (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title={`Place household at ${shelter.name}`} description={`${fmtNum(shelter.availableCapacity)} beds available`} submitLabel={f.now ? 'Check in' : 'Reserve'} pending={m.isPending} onSubmit={() => m.mutate(undefined)}>
      <div className="grid grid-cols-3 gap-3">
        <Field label="Head of household *" htmlFor="pl-head" className="col-span-2">
          <TextInput id="pl-head" required maxLength={120} value={f.head} onChange={(e) => setF({ ...f, head: e.target.value })} />
        </Field>
        <Field label="People *" htmlFor="pl-people">
          <TextInput id="pl-people" type="number" min={1} max={Math.min(100, shelter.availableCapacity || 100)} required value={f.people} onChange={(e) => setF({ ...f, people: e.target.value })} />
        </Field>
      </div>
      <Field label="Linked shelter request" htmlFor="pl-req" hint="Optional — links the placement to the citizen's case.">
        <NativeSelect id="pl-req" className="w-full" value={f.requestId} onChange={(v) => setF({ ...f, requestId: v })} placeholder="None" options={open.map((r) => ({ value: r.id, label: `${r.referenceNumber} · ${r.citizenName}` }))} />
      </Field>
      <Field label="Special needs" htmlFor="pl-needs" hint="Comma separated">
        <TextInput id="pl-needs" value={f.needs} onChange={(e) => setF({ ...f, needs: e.target.value })} placeholder="wheelchair, infant" />
      </Field>
      <label className="flex items-center gap-2 text-xs">
        <input type="checkbox" checked={f.now} onChange={(e) => setF({ ...f, now: e.target.checked })} className="accent-[var(--brand-orange)]" /> Check in immediately
      </label>
    </FormDialog>
  );
}

function ShelterDialog({ shelter: s, crisisId, onClose }: { shelter: Shelter | null; crisisId: string; onClose: () => void }) {
  const orgsQ = useQuery({ queryKey: ['ops', 'partners', 'organisations', 'active'], queryFn: () => partners.organisations({ isActive: true }), enabled: !s });
  const [f, setF] = React.useState({
    name: s?.name ?? '',
    organisationId: s?.organisationId ?? '',
    addressText: s?.location?.address ?? '',
    district: s?.location?.district ?? '',
    province: s?.location?.province ?? '',
    latitude: s ? String(s.location?.lat ?? '') : '',
    longitude: s ? String(s.location?.lng ?? '') : '',
    capacity: s ? String(s.totalCapacity) : '',
    status: (s?.status ?? 'open') as ShelterStatus,
    isAccessible: s?.isAccessible ?? false,
    contactPerson: s?.contactPerson ?? '',
    contactPhone: s?.contactPhone ?? '',
  });

  const onDistrictSelect = (val: string) => {
    const d = findDistrict(val);
    if (d) {
      setF((prev) => ({
        ...prev,
        district: d.name,
        province: d.province,
        latitude: String(d.lat),
        longitude: String(d.lng),
      }));
    } else {
      setF((prev) => ({ ...prev, district: val }));
    }
  };

  const body: Omit<ShelterInput, 'organisationId'> = {
    name: f.name.trim(),
    crisisEventId: s?.crisisEventId ?? (crisisId || undefined),
    addressText: f.addressText.trim(),
    latitude: Number(f.latitude),
    longitude: Number(f.longitude),
    capacity: Number(f.capacity),
    isAccessible: f.isAccessible,
    status: f.status,
    contactPerson: f.contactPerson.trim() || undefined,
    contactPhone: f.contactPhone.trim() || undefined,
    district: f.district.trim() || undefined,
    province: f.province.trim() || undefined,
  };
  const m = useOpsMutation(() => (s ? api.update(s.id, body) : api.create({ ...body, organisationId: f.organisationId })), {
    success: s ? 'Shelter updated' : 'Shelter registered',
    onSuccess: onClose,
  });
  return (
    <FormDialog open wide extraWide onOpenChange={(o) => !o && onClose()} title={s ? `Edit ${s.name}` : 'Register shelter'} pending={m.isPending} onSubmit={() => m.mutate(undefined)}>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Name *" htmlFor="sh-name">
          <TextInput id="sh-name" required maxLength={200} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        {!s ? (
          <Field label="Operating organisation *" htmlFor="sh-org">
            <NativeSelect id="sh-org" className="w-full" required value={f.organisationId} onChange={(v) => setF({ ...f, organisationId: v })} placeholder="Select…" options={(orgsQ.data ?? []).map((o) => ({ value: o.id, label: o.name }))} />
          </Field>
        ) : (
          <Field label="Status" htmlFor="sh-status">
            <NativeSelect id="sh-status" className="w-full" value={f.status} onChange={(v) => setF({ ...f, status: v as ShelterStatus })} options={opts(STATUSES)} />
          </Field>
        )}

        {/* Interactive Sri Lanka Map Location Picker */}
        <div className="sm:col-span-2">
          <div className="mb-1.5 flex items-center justify-between">
            <span className="text-xs font-semibold text-foreground flex items-center gap-1.5">
              <MapPin className="size-3.5 text-amber-500" />
              Pin Exact Shelter Location on Map
            </span>
            {f.latitude && f.longitude ? (
              <span className="text-[11px] font-medium text-emerald-600 bg-emerald-500/10 px-2 py-0.5 rounded-full border border-emerald-500/20">
                ✓ Location pinned: {f.district || 'Selected'} ({Number(f.latitude).toFixed(4)}, {Number(f.longitude).toFixed(4)})
              </span>
            ) : (
              <span className="text-[11px] text-muted-foreground">
                Click map to auto-fill coordinates & district
              </span>
            )}
          </div>
          <LocationPickerMap
            lat={f.latitude ? Number(f.latitude) : null}
            lng={f.longitude ? Number(f.longitude) : null}
            onSelect={({ lat, lng, district, province }) => {
              setF((prev) => ({
                ...prev,
                latitude: String(lat),
                longitude: String(lng),
                district: district || prev.district,
                province: province || prev.province,
              }));
            }}
          />
        </div>

        <Field label="District" htmlFor="sh-dist">
          <select
            id="sh-dist"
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
        <Field label="Province" htmlFor="sh-prov">
          <TextInput id="sh-prov" value={f.province} onChange={(e) => setF({ ...f, province: e.target.value })} />
        </Field>
        <Field label="Address *" htmlFor="sh-addr" className="sm:col-span-2">
          <TextInput id="sh-addr" required value={f.addressText} onChange={(e) => setF({ ...f, addressText: e.target.value })} />
        </Field>
        <Field label="Latitude *" htmlFor="sh-lat">
          <TextInput id="sh-lat" type="number" step="any" required value={f.latitude} onChange={(e) => setF({ ...f, latitude: e.target.value })} />
        </Field>
        <Field label="Longitude *" htmlFor="sh-lng">
          <TextInput id="sh-lng" type="number" step="any" required value={f.longitude} onChange={(e) => setF({ ...f, longitude: e.target.value })} />
        </Field>
        <Field label="Capacity (beds) *" htmlFor="sh-cap">
          <TextInput id="sh-cap" type="number" min={0} max={100000} required value={f.capacity} onChange={(e) => setF({ ...f, capacity: e.target.value })} />
        </Field>
        {!s && (
          <Field label="Status" htmlFor="sh-status2">
            <NativeSelect id="sh-status2" className="w-full" value={f.status} onChange={(v) => setF({ ...f, status: v as ShelterStatus })} options={opts(STATUSES)} />
          </Field>
        )}
        <Field label="Contact person" htmlFor="sh-cp">
          <TextInput id="sh-cp" maxLength={120} value={f.contactPerson} onChange={(e) => setF({ ...f, contactPerson: e.target.value })} />
        </Field>
        <Field label="Contact phone" htmlFor="sh-phone">
          <TextInput id="sh-phone" type="tel" maxLength={40} value={f.contactPhone} onChange={(e) => setF({ ...f, contactPhone: e.target.value })} />
        </Field>
      </div>
      <label className="flex items-center gap-2 text-xs">
        <input type="checkbox" checked={f.isAccessible} onChange={(e) => setF({ ...f, isAccessible: e.target.checked })} className="accent-[var(--brand-orange)]" /> Wheelchair accessible
      </label>
    </FormDialog>
  );
}
