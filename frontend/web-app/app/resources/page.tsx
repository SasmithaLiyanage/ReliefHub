'use client';

// Resources — inventory, warehouses, resource catalogue, allocations and dispatch.
// GET/POST/PUT /api/inventory (+/adjust), /api/warehouses, /api/resource-types,
// /api/allocations (+/propose, /status), /api/dispatches (+/status), GET /api/logistics/summary.

import * as React from 'react';
import { useQuery } from '@tanstack/react-query';
import { AlertTriangle, Boxes, Package, PackagePlus, Plus, Route, Truck, Warehouse as WarehouseIcon } from 'lucide-react';
import { AppShell } from '@/components/layout/app-shell';
import { Button } from '@/components/ui/button';
import { useAuth } from '@/lib/auth';
import { allows } from '@/lib/ops/permissions';
import { logistics, partners, requests } from '@/lib/ops/api';
import type {
  AllocationProposal,
  DispatchRecord,
  DispatchStatus,
  InventoryItem,
  ResourceAllocation,
  ResourceCategory,
  Warehouse,
} from '@/lib/ops/types';
import { useCrisisScope } from '@/components/ops/crisis-scope';
import { OPEN_STATUSES } from '@/components/ops/request-detail';
import { SimpleBars } from '@/components/ops/charts';
import {
  DataState,
  DataTable,
  Field,
  FilterBar,
  FormDialog,
  Meter,
  NativeSelect,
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
  fmtPct,
  humanize,
  opts,
  useOpsMutation,
  type Column,
} from '@/components/ops/kit';
import { cn } from '@/lib/utils';

const CATS: ResourceCategory[] = ['food', 'water', 'medicine', 'blankets', 'tents', 'clothing', 'tools', 'fuel', 'other'];
type Tab = 'inventory' | 'warehouses' | 'types' | 'allocations' | 'dispatches';

export default function ResourcesPage() {
  const { user } = useAuth();
  const canManage = allows(user?.role, 'manageLogistics');
  const { crisisId } = useCrisisScope();
  const [tab, setTab] = React.useState<Tab>('inventory');

  const summaryQ = useQuery({ queryKey: ['ops', 'logistics', 'summary', crisisId], queryFn: () => logistics.summary(crisisId || undefined), enabled: canManage });
  const invQ = useQuery({ queryKey: ['ops', 'logistics', 'inventory', 'all', crisisId], queryFn: () => logistics.inventory({ crisisEventId: crisisId || undefined, pageSize: 200 }) });
  const whQ = useQuery({ queryKey: ['ops', 'logistics', 'warehouses', 'all'], queryFn: () => logistics.warehouses() });
  const typesQ = useQuery({ queryKey: ['ops', 'logistics', 'types'], queryFn: () => logistics.resourceTypes() });

  const sum = summaryQ.data;
  const inv = invQ.data?.items ?? [];
  const lowCount = sum?.lowStockCount ?? inv.filter((i) => i.isLowStock).length;
  const totalAvail = sum?.totalAvailableQuantity ?? inv.reduce((s, i) => s + i.quantityAvailable, 0);
  const util = sum?.overallUtilisationPercentage;

  const tabs: { id: Tab; label: string; icon: typeof Package }[] = [
    { id: 'inventory', label: 'Inventory', icon: Boxes },
    { id: 'warehouses', label: 'Warehouses', icon: WarehouseIcon },
    { id: 'types', label: 'Resource types', icon: Package },
    { id: 'allocations', label: 'Allocations', icon: Route },
    { id: 'dispatches', label: 'Dispatches', icon: Truck },
  ];

  return (
    <AppShell>
      <OpsPage>
        <PageHeader icon={Package} title="Resources" subtitle="Stock, warehouses, allocations and dispatch logistics" />

        <StatGrid>
          <StatTile label="Warehouses" icon={WarehouseIcon} value={fmtNum(sum?.totalWarehouses ?? whQ.data?.filter((w) => w.isActive).length)} loading={whQ.isLoading} />
          <StatTile label="Inventory lines" icon={Boxes} value={fmtNum(sum?.totalInventoryItems ?? invQ.data?.totalCount)} loading={invQ.isLoading} />
          <StatTile label="Units available" icon={Package} tone="green" value={fmtNum(totalAvail)} loading={invQ.isLoading} hint={sum?.hasMixedUnits ? 'mixed units' : undefined} />
          <StatTile label="Low stock" icon={AlertTriangle} tone="red" value={fmtNum(lowCount)} loading={invQ.isLoading} />
          <StatTile label="Utilisation" icon={Route} tone="orange" value={util != null ? fmtPct(util, 0) : '—'} loading={canManage && summaryQ.isLoading} hint={canManage ? 'reserved / total' : 'logistics roles only'} />
          <StatTile label="Pending dispatches" icon={Truck} tone="blue" value={sum ? fmtNum(sum.pendingDispatchesCount) : '—'} loading={canManage && summaryQ.isLoading} />
        </StatGrid>

        {sum && (sum.categories.length > 0 || sum.recentShortageAlerts.length > 0) && (
          <div className="grid grid-cols-1 gap-5 lg:grid-cols-2">
            <Panel title="Available stock by category">
              <SimpleBars horizontal height={Math.max(160, sum.categories.length * 30)} name="Available" x="category" y="availableQuantity" data={sum.categories.map((c) => ({ ...c, category: humanize(c.category) }))} />
            </Panel>
            <Panel title="Shortage alerts" description="Unmet demand detected by the allocation engine">
              {sum.recentShortageAlerts.length ? (
                <ul className="divide-y divide-border">
                  {sum.recentShortageAlerts.slice(0, 6).map((a) => (
                    <li key={a.resourceTypeId + a.detectedAtUtc} className="flex items-center justify-between gap-2 py-2 text-xs">
                      <div>
                        <p className="font-medium">{a.resourceName}</p>
                        <p className="text-[11px] text-muted-foreground">
                          {a.affectedRequestsCount} request(s) · {fmtDate(a.detectedAtUtc)}
                        </p>
                      </div>
                      <div className="flex items-center gap-2">
                        <span className="tabular-nums text-[var(--priority-critical)]">
                          −{fmtNum(a.deficitQuantity)} {a.unit}
                        </span>
                        <Pill value={a.severityLevel} />
                      </div>
                    </li>
                  ))}
                </ul>
              ) : (
                <p className="text-xs text-muted-foreground">No shortages detected.</p>
              )}
            </Panel>
          </div>
        )}

        <div className="flex gap-1 overflow-x-auto border-b border-border" role="tablist">
          {tabs.map((t) => (
            <button
              key={t.id}
              role="tab"
              aria-selected={tab === t.id}
              onClick={() => setTab(t.id)}
              className={cn(
                '-mb-px flex shrink-0 items-center gap-1.5 border-b-2 px-3 py-2 text-xs font-medium transition-colors',
                tab === t.id ? 'border-[var(--brand-orange)] text-foreground' : 'border-transparent text-muted-foreground hover:text-foreground',
              )}
            >
              <t.icon className="size-3.5" /> {t.label}
            </button>
          ))}
        </div>

        {tab === 'inventory' && <InventoryTab canManage={canManage} crisisId={crisisId} warehouses={whQ.data ?? []} types={typesQ.data ?? []} />}
        {tab === 'warehouses' && <WarehousesTab canManage={canManage} q={whQ} crisisId={crisisId} />}
        {tab === 'types' && <TypesTab canManage={canManage} q={typesQ} />}
        {tab === 'allocations' && <AllocationsTab canManage={canManage} crisisId={crisisId} types={typesQ.data ?? []} />}
        {tab === 'dispatches' && <DispatchesTab canManage={canManage} />}
      </OpsPage>
    </AppShell>
  );
}

/* ─── Inventory ─────────────────────────────────────────────────────────── */

function InventoryTab({ canManage, crisisId, warehouses, types }: { canManage: boolean; crisisId: string; warehouses: Warehouse[]; types: { id: string; name: string; unit: string }[] }) {
  const [search, setSearch] = React.useState('');
  const [wh, setWh] = React.useState('all');
  const [cat, setCat] = React.useState('all');
  const [low, setLow] = React.useState(false);
  const [edit, setEdit] = React.useState<{ item: InventoryItem; mode: 'edit' | 'adjust' } | null>(null);
  const [creating, setCreating] = React.useState(false);

  const params = { crisisEventId: crisisId || undefined, warehouseId: wh === 'all' ? undefined : wh, category: cat === 'all' ? undefined : cat, lowStock: low || undefined, search: search.trim() || undefined, pageSize: 200 };
  const q = useQuery({ queryKey: ['ops', 'logistics', 'inventory', params], queryFn: () => logistics.inventory(params) });
  const rows = q.data?.items ?? [];

  const cols: Column<InventoryItem>[] = [
    {
      key: 'name',
      header: 'Resource',
      cell: (i) => (
        <div>
          <p className="font-medium">{i.resourceName}</p>
          <p className="text-[11px] text-muted-foreground">
            {humanize(i.resourceCategory)}
            {i.isPerishable ? ' · perishable' : ''}
          </p>
        </div>
      ),
    },
    { key: 'wh', header: 'Warehouse', cell: (i) => i.warehouseName },
    { key: 'dist', header: 'District', hideSm: true, cell: (i) => i.district || '—' },
    {
      key: 'avail',
      header: 'Available',
      cell: (i) => (
        <div className="w-32 space-y-1">
          <span className={cn('tabular-nums', i.isLowStock && 'font-semibold text-[var(--priority-critical)]')}>
            {fmtNum(i.quantityAvailable)} / {fmtNum(i.quantityTotal)} {i.unit}
          </span>
          <Meter value={i.quantityAvailable} max={i.quantityTotal || 1} tone={i.isLowStock ? 'red' : 'green'} />
        </div>
      ),
    },
    { key: 'res', header: 'Reserved', hideSm: true, cell: (i) => <span className="tabular-nums">{fmtNum(i.quantityReserved)}</span> },
    { key: 'reorder', header: 'Reorder at', hideSm: true, cell: (i) => <span className="tabular-nums">{fmtNum(i.reorderLevel)}</span> },
    { key: 'restock', header: 'Restocked', hideSm: true, cell: (i) => <span className="text-muted-foreground">{fmtDate(i.lastRestockedUtc, false)}</span> },
    {
      key: 'act',
      header: '',
      cell: (i) =>
        canManage && (
          <div className="flex justify-end gap-1">
            <Button size="xs" variant="outline" onClick={() => setEdit({ item: i, mode: 'adjust' })}>
              Adjust
            </Button>
            <Button size="xs" variant="ghost" onClick={() => setEdit({ item: i, mode: 'edit' })}>
              Edit
            </Button>
          </div>
        ),
    },
  ];

  return (
    <Panel
      title="Inventory"
      description={`${fmtNum(q.data?.totalCount)} stock lines`}
      actions={
        canManage && (
          <PrimaryButton onClick={() => setCreating(true)}>
            <PackagePlus className="size-3.5" /> Add stock line
          </PrimaryButton>
        )
      }
      bodyClassName="space-y-3 p-3"
    >
      <FilterBar>
        <SearchInput value={search} onChange={setSearch} placeholder="Search resource…" />
        <NativeSelect ariaLabel="Warehouse" value={wh} onChange={setWh} options={[{ value: 'all', label: 'All warehouses' }, ...warehouses.map((w) => ({ value: w.id, label: w.name }))]} />
        <NativeSelect ariaLabel="Category" value={cat} onChange={setCat} options={opts(CATS, 'All categories')} />
        <label className="flex items-center gap-1.5 text-xs">
          <input type="checkbox" checked={low} onChange={(e) => setLow(e.target.checked)} className="accent-[var(--brand-orange)]" /> Low stock only
        </label>
      </FilterBar>
      <DataState query={q} empty={!rows.length} emptyTitle="No inventory" emptyText="No stock lines match these filters.">
        <DataTable rows={rows} columns={cols} rowKey={(i) => i.id} />
      </DataState>
      {edit && <InventoryEditDialog item={edit.item} mode={edit.mode} onClose={() => setEdit(null)} />}
      {creating && <CreateInventoryDialog open onClose={() => setCreating(false)} warehouses={warehouses.filter((w) => w.isActive)} types={types} crisisId={crisisId} />}
    </Panel>
  );
}

function InventoryEditDialog({ item, mode, onClose }: { item: InventoryItem; mode: 'edit' | 'adjust'; onClose: () => void }) {
  const [total, setTotal] = React.useState(String(item.quantityTotal));
  const [reorder, setReorder] = React.useState(String(item.reorderLevel));
  const [delta, setDelta] = React.useState('');
  const [reason, setReason] = React.useState('');
  const update = useOpsMutation(() => logistics.updateInventory(item.id, { quantityTotal: Number(total), reorderLevel: Number(reorder), rowVersion: item.rowVersion }), {
    success: 'Stock line updated',
    onSuccess: onClose,
  });
  const adjust = useOpsMutation(() => logistics.adjustStock(item.id, { quantityDelta: Number(delta), reason: reason.trim() || undefined, rowVersion: item.rowVersion }), {
    success: 'Stock adjusted',
    onSuccess: onClose,
  });
  return mode === 'edit' ? (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title={`Edit ${item.resourceName}`} description={item.warehouseName} pending={update.isPending} onSubmit={() => update.mutate(undefined)}>
      <div className="grid grid-cols-2 gap-3">
        <Field label={`Total quantity (${item.unit})`} htmlFor="inv-total" hint={`${fmtNum(item.quantityReserved)} reserved`}>
          <TextInput id="inv-total" type="number" min={item.quantityReserved} step="any" value={total} onChange={(e) => setTotal(e.target.value)} required />
        </Field>
        <Field label="Reorder level" htmlFor="inv-reorder">
          <TextInput id="inv-reorder" type="number" min={0} step="any" value={reorder} onChange={(e) => setReorder(e.target.value)} required />
        </Field>
      </div>
    </FormDialog>
  ) : (
    <FormDialog
      open
      onOpenChange={(o) => !o && onClose()}
      title={`Adjust ${item.resourceName}`}
      description={`Currently ${fmtNum(item.quantityTotal)} ${item.unit} at ${item.warehouseName}. Use a negative number to remove stock.`}
      submitLabel="Apply adjustment"
      pending={adjust.isPending}
      onSubmit={() => Number(delta) !== 0 && adjust.mutate(undefined)}
    >
      <Field label={`Quantity change (${item.unit}) *`} htmlFor="inv-delta">
        <TextInput id="inv-delta" type="number" step="any" value={delta} onChange={(e) => setDelta(e.target.value)} required placeholder="e.g. 250 or -40" />
      </Field>
      <Field label="Reason" htmlFor="inv-reason">
        <TextArea id="inv-reason" value={reason} onChange={(e) => setReason(e.target.value)} placeholder="Restock delivery, damaged goods…" maxLength={500} />
      </Field>
    </FormDialog>
  );
}

function CreateInventoryDialog({ open, onClose, warehouses, types, crisisId }: { open: boolean; onClose: () => void; warehouses: Warehouse[]; types: { id: string; name: string; unit: string }[]; crisisId: string }) {
  const [f, setF] = React.useState({ resourceTypeId: '', warehouseId: '', quantityTotal: '', reorderLevel: '0' });
  const wh = warehouses.find((w) => w.id === f.warehouseId);
  const m = useOpsMutation(
    () =>
      logistics.createInventory({
        resourceTypeId: f.resourceTypeId,
        warehouseId: f.warehouseId,
        crisisEventId: crisisId || wh?.crisisEventId || undefined,
        quantityTotal: Number(f.quantityTotal),
        reorderLevel: Number(f.reorderLevel),
        district: wh?.district ?? undefined,
        province: wh?.province ?? undefined,
      }),
    { success: 'Stock line created', onSuccess: onClose },
  );
  return (
    <FormDialog open={open} onOpenChange={(o) => !o && onClose()} title="Add stock line" pending={m.isPending} onSubmit={() => f.resourceTypeId && f.warehouseId && m.mutate(undefined)}>
      <Field label="Resource type *" htmlFor="ci-type">
        <NativeSelect id="ci-type" className="w-full" required value={f.resourceTypeId} onChange={(v) => setF({ ...f, resourceTypeId: v })} placeholder="Select…" options={types.map((t) => ({ value: t.id, label: `${t.name} (${t.unit})` }))} />
      </Field>
      <Field label="Warehouse *" htmlFor="ci-wh">
        <NativeSelect id="ci-wh" className="w-full" required value={f.warehouseId} onChange={(v) => setF({ ...f, warehouseId: v })} placeholder="Select…" options={warehouses.map((w) => ({ value: w.id, label: w.name }))} />
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Quantity *" htmlFor="ci-qty">
          <TextInput id="ci-qty" type="number" min={0} step="any" required value={f.quantityTotal} onChange={(e) => setF({ ...f, quantityTotal: e.target.value })} />
        </Field>
        <Field label="Reorder level" htmlFor="ci-reorder">
          <TextInput id="ci-reorder" type="number" min={0} step="any" value={f.reorderLevel} onChange={(e) => setF({ ...f, reorderLevel: e.target.value })} />
        </Field>
      </div>
    </FormDialog>
  );
}

/* ─── Warehouses ────────────────────────────────────────────────────────── */

function WarehousesTab({ canManage, q, crisisId }: { canManage: boolean; q: ReturnType<typeof useQuery<Warehouse[]>>; crisisId: string }) {
  const [editing, setEditing] = React.useState<Warehouse | 'new' | null>(null);
  const deactivate = useOpsMutation((id: string) => logistics.deactivateWarehouse(id), { success: 'Warehouse deactivated' });
  const rows = q.data ?? [];
  const cols: Column<Warehouse>[] = [
    {
      key: 'name',
      header: 'Warehouse',
      cell: (w) => (
        <div>
          <p className="font-medium">{w.name}</p>
          <p className="text-[11px] text-muted-foreground">{w.organisationName ?? '—'}</p>
        </div>
      ),
    },
    { key: 'addr', header: 'Address', hideSm: true, cell: (w) => <span className="line-clamp-1 max-w-xs">{w.addressText}</span> },
    { key: 'dist', header: 'District', cell: (w) => w.district || '—' },
    { key: 'items', header: 'Lines', cell: (w) => <span className="tabular-nums">{fmtNum(w.totalItems)}</span> },
    { key: 'qty', header: 'Units', hideSm: true, cell: (w) => <span className="tabular-nums">{fmtNum(w.totalStockQuantity)}</span> },
    { key: 'st', header: 'Status', cell: (w) => <Pill value={w.isActive ? 'active' : 'closed'} label={w.isActive ? 'Active' : 'Inactive'} /> },
    {
      key: 'act',
      header: '',
      cell: (w) =>
        canManage && (
          <div className="flex justify-end gap-1">
            <Button size="xs" variant="ghost" onClick={() => setEditing(w)}>
              Edit
            </Button>
            {w.isActive && (
              <Button size="xs" variant="outline" disabled={deactivate.isPending} onClick={() => deactivate.mutate(w.id)}>
                Deactivate
              </Button>
            )}
          </div>
        ),
    },
  ];
  return (
    <Panel
      title="Warehouses"
      actions={
        canManage && (
          <PrimaryButton onClick={() => setEditing('new')}>
            <Plus className="size-3.5" /> New warehouse
          </PrimaryButton>
        )
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No warehouses">
        <DataTable rows={rows} columns={cols} rowKey={(w) => w.id} />
      </DataState>
      {editing && <WarehouseDialog wh={editing === 'new' ? null : editing} crisisId={crisisId} onClose={() => setEditing(null)} />}
    </Panel>
  );
}

function WarehouseDialog({ wh, crisisId, onClose }: { wh: Warehouse | null; crisisId: string; onClose: () => void }) {
  const orgsQ = useQuery({ queryKey: ['ops', 'partners', 'organisations', 'active'], queryFn: () => partners.organisations({ isActive: true }) });
  const [f, setF] = React.useState({
    name: wh?.name ?? '',
    organisationId: wh?.organisationId ?? '',
    addressText: wh?.addressText ?? '',
    district: wh?.district ?? '',
    province: wh?.province ?? '',
    latitude: wh ? String(wh.latitude) : '',
    longitude: wh ? String(wh.longitude) : '',
    isActive: wh?.isActive ?? true,
  });
  const body = {
    name: f.name.trim(),
    crisisEventId: wh?.crisisEventId ?? (crisisId || undefined),
    addressText: f.addressText.trim(),
    district: f.district.trim() || undefined,
    province: f.province.trim() || undefined,
    latitude: Number(f.latitude),
    longitude: Number(f.longitude),
    isActive: f.isActive,
  };
  const m = useOpsMutation(() => (wh ? logistics.updateWarehouse(wh.id, body) : logistics.createWarehouse({ ...body, organisationId: f.organisationId })), {
    success: wh ? 'Warehouse updated' : 'Warehouse created',
    onSuccess: onClose,
  });
  return (
    <FormDialog open onOpenChange={(o) => !o && onClose()} title={wh ? `Edit ${wh.name}` : 'New warehouse'} pending={m.isPending} onSubmit={() => m.mutate(undefined)} wide>
      <div className="grid gap-3 sm:grid-cols-2">
        <Field label="Name *" htmlFor="wh-name">
          <TextInput id="wh-name" required maxLength={200} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        {!wh && (
          <Field label="Operating organisation *" htmlFor="wh-org">
            <NativeSelect id="wh-org" className="w-full" required value={f.organisationId} onChange={(v) => setF({ ...f, organisationId: v })} placeholder="Select…" options={(orgsQ.data ?? []).map((o) => ({ value: o.id, label: o.name }))} />
          </Field>
        )}
        <Field label="Address *" htmlFor="wh-addr" className="sm:col-span-2">
          <TextInput id="wh-addr" required value={f.addressText} onChange={(e) => setF({ ...f, addressText: e.target.value })} />
        </Field>
        <Field label="District" htmlFor="wh-dist">
          <TextInput id="wh-dist" value={f.district} onChange={(e) => setF({ ...f, district: e.target.value })} />
        </Field>
        <Field label="Province" htmlFor="wh-prov">
          <TextInput id="wh-prov" value={f.province} onChange={(e) => setF({ ...f, province: e.target.value })} />
        </Field>
        <Field label="Latitude *" htmlFor="wh-lat">
          <TextInput id="wh-lat" type="number" step="any" min={-90} max={90} required value={f.latitude} onChange={(e) => setF({ ...f, latitude: e.target.value })} />
        </Field>
        <Field label="Longitude *" htmlFor="wh-lng">
          <TextInput id="wh-lng" type="number" step="any" min={-180} max={180} required value={f.longitude} onChange={(e) => setF({ ...f, longitude: e.target.value })} />
        </Field>
      </div>
      <label className="flex items-center gap-2 text-xs">
        <input type="checkbox" checked={f.isActive} onChange={(e) => setF({ ...f, isActive: e.target.checked })} className="accent-[var(--brand-orange)]" /> Active
      </label>
    </FormDialog>
  );
}

/* ─── Resource types ────────────────────────────────────────────────────── */

function TypesTab({ canManage, q }: { canManage: boolean; q: ReturnType<typeof useQuery<{ id: string; name: string; category: ResourceCategory; unit: string; isPerishable: boolean }[]>> }) {
  const [open, setOpen] = React.useState(false);
  const [f, setF] = React.useState({ name: '', category: 'food' as ResourceCategory, unit: '', isPerishable: false });
  const m = useOpsMutation(() => logistics.createResourceType({ ...f, name: f.name.trim(), unit: f.unit.trim() }), {
    success: 'Resource type created',
    onSuccess: () => {
      setOpen(false);
      setF({ name: '', category: 'food', unit: '', isPerishable: false });
    },
  });
  const rows = q.data ?? [];
  return (
    <Panel
      title="Resource catalogue"
      actions={
        canManage && (
          <PrimaryButton onClick={() => setOpen(true)}>
            <Plus className="size-3.5" /> New type
          </PrimaryButton>
        )
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No resource types">
        <DataTable
          rows={rows}
          rowKey={(t) => t.id}
          columns={[
            { key: 'n', header: 'Name', cell: (t) => <span className="font-medium">{t.name}</span> },
            { key: 'c', header: 'Category', cell: (t) => humanize(t.category) },
            { key: 'u', header: 'Unit', cell: (t) => t.unit },
            { key: 'p', header: 'Perishable', cell: (t) => (t.isPerishable ? 'Yes' : 'No') },
          ]}
        />
      </DataState>
      <FormDialog open={open} onOpenChange={setOpen} title="New resource type" pending={m.isPending} onSubmit={() => m.mutate(undefined)}>
        <Field label="Name *" htmlFor="rt-name">
          <TextInput id="rt-name" required maxLength={200} value={f.name} onChange={(e) => setF({ ...f, name: e.target.value })} />
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field label="Category *" htmlFor="rt-cat">
            <NativeSelect id="rt-cat" className="w-full" value={f.category} onChange={(v) => setF({ ...f, category: v as ResourceCategory })} options={opts(CATS)} />
          </Field>
          <Field label="Unit *" htmlFor="rt-unit">
            <TextInput id="rt-unit" required maxLength={50} value={f.unit} onChange={(e) => setF({ ...f, unit: e.target.value })} placeholder="kg, litres, kits…" />
          </Field>
        </div>
        <label className="flex items-center gap-2 text-xs">
          <input type="checkbox" checked={f.isPerishable} onChange={(e) => setF({ ...f, isPerishable: e.target.checked })} className="accent-[var(--brand-orange)]" /> Perishable
        </label>
      </FormDialog>
    </Panel>
  );
}

/* ─── Allocations ───────────────────────────────────────────────────────── */

function AllocationsTab({ canManage, crisisId, types }: { canManage: boolean; crisisId: string; types: { id: string; name: string; unit: string }[] }) {
  const [status, setStatus] = React.useState('all');
  const [planning, setPlanning] = React.useState(false);
  const [dispatchFor, setDispatchFor] = React.useState<ResourceAllocation | null>(null);
  const q = useQuery({ queryKey: ['ops', 'logistics', 'allocations', status], queryFn: () => logistics.allocations({ status: status === 'all' ? undefined : (status as ResourceAllocation['status']) }) });
  const dispQ = useQuery({ queryKey: ['ops', 'logistics', 'dispatches', 'all'], queryFn: () => logistics.dispatches() });
  const reserve = useOpsMutation((id: string) => logistics.setAllocationStatus(id, 'allocated'), { success: 'Stock reserved for allocation' });
  const dispatched = new Set((dispQ.data ?? []).filter((d) => d.status !== 'failed').map((d) => d.resourceAllocationId));
  const rows = q.data ?? [];

  const cols: Column<ResourceAllocation>[] = [
    { key: 'when', header: 'Allocated', cell: (a) => <span className="whitespace-nowrap text-muted-foreground">{fmtDate(a.allocatedAt)}</span> },
    { key: 'res', header: 'Resource', cell: (a) => <span className="font-medium">{a.resourceName}</span> },
    { key: 'qty', header: 'Qty', cell: (a) => <span className="tabular-nums">{fmtNum(a.quantity, 2)}</span> },
    { key: 'req', header: 'Request', cell: (a) => <span className="font-mono text-[11px]">{a.requestReferenceNumber ?? a.recipientLabel ?? '—'}</span> },
    { key: 'by', header: 'By', hideSm: true, cell: (a) => a.allocatedBy },
    { key: 'st', header: 'Status', cell: (a) => <Pill value={a.status} /> },
    {
      key: 'act',
      header: '',
      cell: (a) =>
        canManage && (
          <div className="flex justify-end gap-1">
            {a.status === 'requested' && (
              <Button size="xs" variant="outline" disabled={reserve.isPending} onClick={() => reserve.mutate(a.id)}>
                Reserve stock
              </Button>
            )}
            {a.status === 'allocated' && !dispatched.has(a.id) && (
              <Button size="xs" variant="outline" className="gap-1" onClick={() => setDispatchFor(a)}>
                <Truck className="size-3" /> Dispatch
              </Button>
            )}
          </div>
        ),
    },
  ];

  return (
    <Panel
      title="Allocations"
      description="Stock committed to assistance requests"
      actions={
        <>
          <NativeSelect ariaLabel="Allocation status" value={status} onChange={setStatus} options={opts(['requested', 'allocated', 'dispatched', 'delivered'], 'All statuses')} />
          {canManage && (
            <PrimaryButton onClick={() => setPlanning(true)}>
              <Route className="size-3.5" /> Plan allocation
            </PrimaryButton>
          )}
        </>
      }
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No allocations yet">
        <DataTable rows={rows} columns={cols} rowKey={(a) => a.id} />
      </DataState>
      {planning && <PlanAllocationDialog crisisId={crisisId} types={types} onClose={() => setPlanning(false)} />}
      {dispatchFor && <DispatchDialog allocation={dispatchFor} onClose={() => setDispatchFor(null)} />}
    </Panel>
  );
}

function PlanAllocationDialog({ crisisId, types, onClose }: { crisisId: string; types: { id: string; name: string; unit: string }[]; onClose: () => void }) {
  const reqQ = useQuery({ queryKey: ['ops', 'requests', 'list', { crisisId, purpose: 'allocation' }], queryFn: () => requests.list({ crisisEventId: crisisId || undefined, pageSize: 200 }) });
  const candidates = (reqQ.data?.items ?? []).filter((r) => OPEN_STATUSES.includes(r.status) && r.status !== 'dispatched');
  const [requestId, setRequestId] = React.useState('');
  const [typeId, setTypeId] = React.useState('');
  const [qty, setQty] = React.useState('');
  const [proposal, setProposal] = React.useState<AllocationProposal | null>(null);
  const propose = useOpsMutation(() => logistics.propose({ requestId, resourceTypeId: typeId, requestedQuantity: Number(qty), maxCandidates: 5 }), {
    onSuccess: (p) => setProposal(p),
    invalidate: [['ops', 'ai']],
  });
  const allocate = useOpsMutation(
    (v: { resourceId: string; quantity: number }) => logistics.allocate({ resourceId: v.resourceId, quantity: v.quantity, requestId, unit: proposal?.unit ?? undefined }),
    { success: 'Allocation created', onSuccess: onClose },
  );
  return (
    <FormDialog
      open
      wide
      onOpenChange={(o) => !o && onClose()}
      title="Plan an allocation"
      description="The allocation engine ranks warehouses by stock, distance and constraints. You choose which match to commit."
      submitLabel={proposal ? 'Re-run matching' : 'Find matches'}
      pending={propose.isPending}
      onSubmit={() => requestId && typeId && Number(qty) > 0 && propose.mutate(undefined)}
    >
      <Field label="Assistance request *" htmlFor="pa-req">
        <NativeSelect
          id="pa-req"
          className="w-full"
          required
          value={requestId}
          onChange={(v) => (setRequestId(v), setProposal(null))}
          placeholder={reqQ.isLoading ? 'Loading…' : 'Select a request…'}
          options={candidates.map((r) => ({ value: r.id, label: `${r.referenceNumber} · ${humanize(r.priority)} · ${r.title || humanize(r.category)}` }))}
        />
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Resource type *" htmlFor="pa-type">
          <NativeSelect id="pa-type" className="w-full" required value={typeId} onChange={(v) => (setTypeId(v), setProposal(null))} placeholder="Select…" options={types.map((t) => ({ value: t.id, label: `${t.name} (${t.unit})` }))} />
        </Field>
        <Field label="Quantity needed *" htmlFor="pa-qty">
          <TextInput id="pa-qty" type="number" min={0} step="any" required value={qty} onChange={(e) => (setQty(e.target.value), setProposal(null))} />
        </Field>
      </div>
      {proposal && (
        <div className="space-y-2 rounded-xl border border-border p-3">
          <p className="text-xs">{proposal.summary}</p>
          {proposal.hasShortage && <Pill tone="red" label={`Shortage: ${fmtNum(proposal.totalMatchedQuantity)} of ${fmtNum(proposal.requestedQuantity)} matched`} />}
          {proposal.rankedMatches.length === 0 && <p className="text-xs text-muted-foreground">No warehouse has this resource available.</p>}
          <ul className="divide-y divide-border">
            {proposal.rankedMatches.map((m) => (
              <li key={m.resourceId} className="flex flex-wrap items-center justify-between gap-2 py-2 text-xs">
                <div className="min-w-0">
                  <p className="font-medium">
                    {m.depotName} <span className="text-muted-foreground">· score {Math.round(m.totalScore)}</span>
                  </p>
                  <p className="text-[11px] text-muted-foreground">
                    {fmtNum(m.availableQuantity)} available · {m.distanceKm.toFixed(1)} km · ~{m.estimatedDeliveryMins} min
                  </p>
                  {m.rationale && <p className="text-[11px] text-muted-foreground">{m.rationale}</p>}
                </div>
                <Button type="button" size="xs" className="bg-[var(--navy)] text-white" disabled={allocate.isPending || m.allocatedQuantity <= 0} onClick={() => allocate.mutate({ resourceId: m.resourceId, quantity: m.allocatedQuantity })}>
                  Allocate {fmtNum(m.allocatedQuantity, 2)}
                </Button>
              </li>
            ))}
          </ul>
          {proposal.alternatives.length > 0 && (
            <div className="space-y-1">
              <p className="text-[11px] font-semibold uppercase tracking-wide text-muted-foreground">Alternatives</p>
              {proposal.alternatives.map((a, i) => (
                <p key={i} className="text-[11px] text-muted-foreground">
                  {humanize(a.alternativeType)}: {a.description}
                </p>
              ))}
            </div>
          )}
        </div>
      )}
    </FormDialog>
  );
}

/* ─── Dispatches ────────────────────────────────────────────────────────── */

function DispatchDialog({ allocation, onClose }: { allocation: ResourceAllocation; onClose: () => void }) {
  const [f, setF] = React.useState({ vehicleDescription: '', driverName: '', driverPhone: '', notes: '' });
  const m = useOpsMutation(
    () =>
      logistics.createDispatch({
        resourceAllocationId: allocation.id,
        vehicleDescription: f.vehicleDescription.trim(),
        driverName: f.driverName.trim(),
        driverPhone: f.driverPhone.trim(),
        notes: f.notes.trim() || undefined,
      }),
    { success: 'Dispatch scheduled', onSuccess: onClose },
  );
  return (
    <FormDialog
      open
      onOpenChange={(o) => !o && onClose()}
      title="Schedule dispatch"
      description={`${fmtNum(allocation.quantity, 2)} × ${allocation.resourceName} for ${allocation.requestReferenceNumber ?? 'request'}`}
      submitLabel="Schedule"
      pending={m.isPending}
      onSubmit={() => m.mutate(undefined)}
    >
      <Field label="Vehicle *" htmlFor="d-veh">
        <TextInput id="d-veh" required maxLength={200} value={f.vehicleDescription} onChange={(e) => setF({ ...f, vehicleDescription: e.target.value })} placeholder="Truck WP-LB-4421" />
      </Field>
      <div className="grid grid-cols-2 gap-3">
        <Field label="Driver *" htmlFor="d-name">
          <TextInput id="d-name" required maxLength={200} value={f.driverName} onChange={(e) => setF({ ...f, driverName: e.target.value })} />
        </Field>
        <Field label="Driver phone *" htmlFor="d-phone">
          <TextInput id="d-phone" required type="tel" maxLength={30} value={f.driverPhone} onChange={(e) => setF({ ...f, driverPhone: e.target.value })} />
        </Field>
      </div>
      <Field label="Notes" htmlFor="d-notes">
        <TextArea id="d-notes" value={f.notes} onChange={(e) => setF({ ...f, notes: e.target.value })} maxLength={1000} />
      </Field>
    </FormDialog>
  );
}

const DISPATCH_NEXT: Partial<Record<DispatchStatus, DispatchStatus[]>> = { scheduled: ['in_transit'], in_transit: ['delivered', 'failed'] };

function DispatchesTab({ canManage }: { canManage: boolean }) {
  const [status, setStatus] = React.useState('all');
  const q = useQuery({ queryKey: ['ops', 'logistics', 'dispatches', status], queryFn: () => logistics.dispatches({ status: status === 'all' ? undefined : (status as DispatchStatus) }) });
  const allocQ = useQuery({ queryKey: ['ops', 'logistics', 'allocations', 'all'], queryFn: () => logistics.allocations() });
  const allocById = new Map((allocQ.data ?? []).map((a) => [a.id, a]));
  const m = useOpsMutation((v: { id: string; status: DispatchStatus }) => logistics.setDispatchStatus(v.id, v.status), { success: (_, v) => `Dispatch marked ${humanize(v.status)}` });
  const rows = q.data ?? [];
  const cols: Column<DispatchRecord>[] = [
    {
      key: 'load',
      header: 'Load',
      cell: (d) => {
        const a = allocById.get(d.resourceAllocationId);
        return a ? (
          <div>
            <p className="font-medium">
              {fmtNum(a.quantity, 2)} × {a.resourceName}
            </p>
            <p className="font-mono text-[11px] text-muted-foreground">{a.requestReferenceNumber ?? '—'}</p>
          </div>
        ) : (
          <span className="font-mono text-[11px]">{d.resourceAllocationId.slice(0, 8)}</span>
        );
      },
    },
    { key: 'veh', header: 'Vehicle', cell: (d) => d.vehicleDescription },
    { key: 'drv', header: 'Driver', hideSm: true, cell: (d) => `${d.driverName} · ${d.driverPhone}` },
    { key: 'route', header: 'Route', hideSm: true, cell: (d) => (d.routeDistanceKm != null ? `${d.routeDistanceKm.toFixed(1)} km · ~${d.estimatedMinutes ?? '—'} min` : '—') },
    { key: 'out', header: 'Departed', hideSm: true, cell: (d) => <span className="text-muted-foreground">{fmtDate(d.dispatchedAtUtc)}</span> },
    { key: 'st', header: 'Status', cell: (d) => <Pill value={d.status} /> },
    {
      key: 'act',
      header: '',
      cell: (d) =>
        canManage && (
          <div className="flex justify-end gap-1">
            {(DISPATCH_NEXT[d.status] ?? []).map((s) => (
              <Button key={s} size="xs" variant={s === 'failed' ? 'destructive' : 'outline'} disabled={m.isPending} onClick={() => m.mutate({ id: d.id, status: s })}>
                {s === 'in_transit' ? 'Depart' : s === 'delivered' ? 'Delivered' : 'Failed'}
              </Button>
            ))}
          </div>
        ),
    },
  ];
  return (
    <Panel
      title="Dispatches"
      description="Delivering a dispatch completes its allocation and the request's delivery step"
      actions={<NativeSelect ariaLabel="Dispatch status" value={status} onChange={setStatus} options={opts(['scheduled', 'in_transit', 'delivered', 'failed'], 'All statuses')} />}
      bodyClassName="p-3"
    >
      <DataState query={q} empty={!rows.length} emptyTitle="No dispatches" emptyText="Schedule a dispatch from an allocated row on the Allocations tab.">
        <DataTable rows={rows} columns={cols} rowKey={(d) => d.id} />
      </DataState>
    </Panel>
  );
}
