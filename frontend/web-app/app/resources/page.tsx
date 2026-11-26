'use client';

import { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { getResources, getResourceDepots, getResourceAllocations, createResourceAllocation } from '@/lib/api';
import { useAuth } from '@/lib/auth';
import { AppShell } from '@/components/layout/app-shell';
import { QueryState } from '@/components/shared/query-state';
import { Resource, ResourceDepot, ResourceAllocation, ResourceType } from '@/types';
import {
  Package, Truck, AlertTriangle, CheckCircle2, Warehouse,
  Search, Filter, Plus, ArrowUpRight, ArrowDownRight, Clock,
  MapPin, ShieldAlert, RefreshCw, Loader2
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function ResourcesPage() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const [search, setSearch] = useState('');
  const [selectedDepot, setSelectedDepot] = useState<string>('all');
  const [selectedType, setSelectedType] = useState<string>('all');
  const [allocationModalOpen, setAllocationModalOpen] = useState(false);
  const [targetResource, setTargetResource] = useState<Resource | null>(null);
  const [allocateQty, setAllocateQty] = useState(50);
  const [recipient, setRecipient] = useState('Maligawatta Community Hall (Shelter-001)');

  const { data: resources = [], isLoading, error, refetch } = useQuery({
    queryKey: ['resources'],
    queryFn: () => getResources(),
  });

  const { data: depots = [] } = useQuery({
    queryKey: ['resourceDepots'],
    queryFn: () => getResourceDepots(),
  });

  const { data: allocations = [] } = useQuery({
    queryKey: ['resourceAllocations'],
    queryFn: () => getResourceAllocations(),
  });

  const createAllocationMutation = useMutation({
    mutationFn: (data: {
      resourceId: string;
      quantity: number;
      requestId: string;
      recipient: string;
      unit?: string;
      notes?: string;
    }) => createResourceAllocation(data),
    onSuccess: (_, vars) => {
      queryClient.invalidateQueries({ queryKey: ['resources'] });
      queryClient.invalidateQueries({ queryKey: ['resourceAllocations'] });
      setAllocationModalOpen(false);
      toast.success(`Allocated ${vars.quantity} units to ${vars.recipient}`);
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to create resource allocation';
      toast.error(msg);
    },
  });

  const lowStockCount = resources.filter(
    (r) => r.availableQuantity <= r.reorderLevel
  ).length;

  const totalAvailable = resources.reduce((acc, r) => acc + r.availableQuantity, 0);

  const filteredResources = resources.filter((r) => {
    if (search && !r.name.toLowerCase().includes(search.toLowerCase())) return false;
    if (selectedDepot !== 'all' && r.depotId !== selectedDepot) return false;
    if (selectedType !== 'all' && r.type !== selectedType) return false;
    return true;
  });

  const canAllocate = can('allocate_resources');

  const handleConfirmAllocation = () => {
    if (!canAllocate) {
      toast.error('You do not have permission to allocate resources');
      return;
    }
    if (!targetResource) return;
    if (allocateQty <= 0) {
      toast.error('Please enter a positive allocation quantity');
      return;
    }
    if (allocateQty > targetResource.availableQuantity) {
      toast.error('Requested quantity exceeds available inventory');
      return;
    }

    createAllocationMutation.mutate({
      resourceId: targetResource.id,
      quantity: allocateQty,
      requestId: 'ALLOC-DIRECT',
      recipient,
      unit: targetResource.unit,
      notes: `Allocated to ${recipient}`,
    });
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Header ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Resource & Logistics Command</span>
              <span className="rounded-full bg-primary/10 px-2.5 py-0.5 text-xs font-semibold text-primary">
                {depots.length} Depots Online
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              Monitor stockpile inventory, prevent bottlenecks, and coordinate distribution to disaster zones
            </p>
          </div>

          {canAllocate && (
            <div className="flex items-center gap-2">
              <Button
                onClick={() => {
                  setTargetResource(resources[0] || null);
                  setAllocationModalOpen(true);
                }}
                className="brand-gradient text-white text-xs font-semibold shadow-sm"
              >
                <Plus className="size-3.5 mr-1.5" />
                Quick Stock Allocation
              </Button>
            </div>
          )}
        </div>

        {/* ── 4 KPI Summary Cards ── */}
        <div className="grid grid-cols-2 lg:grid-cols-4 gap-4">
          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Total Available Units</span>
              <Package className="size-4 text-primary" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-2">
              {totalAvailable.toLocaleString()}
            </p>
            <span className="text-[10px] text-emerald-600 font-medium">Across all regional hubs</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Stock Depots</span>
              <Warehouse className="size-4 text-blue-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-2">
              {depots.length}
            </p>
            <span className="text-[10px] text-blue-600 font-medium">Regional hubs online</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Low-Stock Warnings</span>
              <AlertTriangle className="size-4 text-amber-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-amber-600 dark:text-amber-400 mt-2">
              {lowStockCount}
            </p>
            <span className="text-[10px] text-amber-600 font-medium">Below reserve reorder threshold</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Active Shipments</span>
              <Truck className="size-4 text-purple-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-2">
              {allocations.length}
            </p>
            <span className="text-[10px] text-purple-600 font-medium">Allocated or en route to shelters</span>
          </div>
        </div>

        {/* ── Filters Bar ── */}
        <div className="flex flex-wrap items-center gap-3">
          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input
              placeholder="Search supplies..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="h-8 pl-8 text-xs bg-card"
            />
          </div>

          <select
            value={selectedDepot}
            onChange={(e) => setSelectedDepot(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Depots</option>
            {depots.map((d) => (
              <option key={d.id} value={d.id}>
                {d.name}
              </option>
            ))}
          </select>

          <select
            value={selectedType}
            onChange={(e) => setSelectedType(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Resource Types</option>
            <option value="food">Food</option>
            <option value="water">Drinking Water</option>
            <option value="medicine">Medicine</option>
            <option value="tents">Tents & Tarpaulins</option>
            <option value="blankets">Blankets</option>
            <option value="clothing">Clothing</option>
          </select>
        </div>

        {/* ── Inventory Table with QueryState ── */}
        <QueryState
          isLoading={isLoading}
          error={error}
          onRetry={() => refetch()}
          isEmpty={filteredResources.length === 0}
          emptyTitle="No resources found"
          emptyMessage="No stockpile inventory items match your current filter."
        >
          <div className="rounded-2xl border border-border bg-card overflow-hidden shadow-xs">
            <div className="overflow-x-auto custom-scrollbar">
              <table className="w-full text-left text-xs">
                <thead className="bg-[var(--surface)] border-b border-border text-muted-foreground font-semibold">
                  <tr>
                    <th className="py-3 px-4">Supply Item</th>
                    <th className="py-3 px-4">Category</th>
                    <th className="py-3 px-4">Depot Location</th>
                    <th className="py-3 px-4">Total Stock</th>
                    <th className="py-3 px-4">Available</th>
                    <th className="py-3 px-4">Stock Health</th>
                    <th className="py-3 px-4 text-right">Actions</th>
                  </tr>
                </thead>
                <tbody className="divide-y divide-border/60">
                  {filteredResources.map((res) => {
                    const isLow = res.availableQuantity <= res.reorderLevel;
                    const availablePct = Math.round((res.availableQuantity / res.totalQuantity) * 100);

                    return (
                      <tr key={res.id} className="hover:bg-[var(--surface)] transition-colors">
                        <td className="py-3.5 px-4 font-bold text-foreground">
                          {res.name}
                        </td>
                        <td className="py-3.5 px-4 uppercase text-[10px] font-mono font-semibold text-muted-foreground">
                          {res.type}
                        </td>
                        <td className="py-3.5 px-4 text-muted-foreground font-medium">
                          {res.depotName}
                        </td>
                        <td className="py-3.5 px-4 font-mono">
                          {res.totalQuantity.toLocaleString()} {res.unit}
                        </td>
                        <td className="py-3.5 px-4 font-mono font-bold text-foreground">
                          {res.availableQuantity.toLocaleString()} {res.unit}
                        </td>
                        <td className="py-3.5 px-4">
                          <div className="flex items-center gap-2">
                            <div className="h-1.5 w-24 rounded-full bg-[var(--surface)] border overflow-hidden">
                              <div
                                className={`h-full rounded-full ${
                                  isLow ? 'bg-red-500' : 'bg-emerald-500'
                                }`}
                                style={{ width: `${availablePct}%` }}
                              />
                            </div>
                            {isLow && (
                              <span className="rounded bg-red-500/10 px-1.5 py-0.5 text-[9px] font-bold text-red-600 dark:text-red-400">
                                LOW
                              </span>
                            )}
                          </div>
                        </td>
                        <td className="py-3.5 px-4 text-right">
                          {canAllocate ? (
                            <Button
                              size="xs"
                              variant="outline"
                              onClick={() => {
                                setTargetResource(res);
                                setAllocationModalOpen(true);
                              }}
                            >
                              Allocate
                            </Button>
                          ) : (
                            <span className="text-[11px] text-muted-foreground italic">View only</span>
                          )}
                        </td>
                      </tr>
                    );
                  })}
                </tbody>
              </table>
            </div>
          </div>
        </QueryState>

        {/* ── Allocation Modal ── */}
        {targetResource && (
          <Dialog open={allocationModalOpen} onOpenChange={setAllocationModalOpen}>
            <DialogContent className="max-w-md">
              <DialogHeader>
                <DialogTitle className="text-base font-heading font-bold text-foreground">
                  Allocate Stock: {targetResource.name}
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Available in {targetResource.depotName}: {targetResource.availableQuantity} {targetResource.unit}
                </DialogDescription>
              </DialogHeader>

              <div className="space-y-4 pt-2 text-xs">
                <div>
                  <label className="font-semibold text-foreground">Quantity to Dispatch ({targetResource.unit})</label>
                  <Input
                    type="number"
                    min={1}
                    max={targetResource.availableQuantity}
                    value={allocateQty}
                    onChange={(e) => setAllocateQty(Number(e.target.value))}
                    className="mt-1 h-9 text-xs font-mono"
                  />
                </div>

                <div>
                  <label className="font-semibold text-foreground">Destination / Recipient</label>
                  <select
                    value={recipient}
                    onChange={(e) => setRecipient(e.target.value)}
                    className="mt-1 h-9 w-full rounded-md border border-border bg-card px-3 text-xs"
                  >
                    <option value="Maligawatta Community Hall (Shelter-001)">Maligawatta Community Hall (Shelter-001)</option>
                    <option value="Kelaniya Temple Grounds (Shelter-002)">Kelaniya Temple Grounds (Shelter-002)</option>
                    <option value="Kaduwela Flood Safe Center (Shelter-003)">Kaduwela Flood Safe Center (Shelter-003)</option>
                    <option value="Ratnapura Central Relief Camp (Shelter-004)">Ratnapura Central Relief Camp (Shelter-004)</option>
                    <option value="Mobile Field Squad Alpha (Rescue Team)">Mobile Field Squad Alpha (Rescue Team)</option>
                  </select>
                </div>

                <div className="rounded-lg bg-[var(--surface)] p-3 border border-border text-[11px] text-muted-foreground space-y-1">
                  <p className="font-semibold text-foreground">Logistics Route Optimization</p>
                  <p>Estimated dispatch transit time: 35 minutes via Expressway corridor.</p>
                </div>

                <div className="flex justify-end gap-2 pt-2 border-t border-border">
                  <Button variant="outline" size="sm" onClick={() => setAllocationModalOpen(false)}>
                    Cancel
                  </Button>
                  <Button
                    size="sm"
                    disabled={createAllocationMutation.isPending}
                    className="brand-gradient text-white font-semibold"
                    onClick={handleConfirmAllocation}
                  >
                    {createAllocationMutation.isPending ? (
                      <>
                        <Loader2 className="size-3.5 mr-1.5 animate-spin" />
                        Allocating…
                      </>
                    ) : (
                      'Confirm & Dispatch'
                    )}
                  </Button>
                </div>
              </div>
            </DialogContent>
          </Dialog>
        )}
      </div>
    </AppShell>
  );
}
