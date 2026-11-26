'use client';

import { useState } from 'react';
import { useQueryClient, useMutation } from '@tanstack/react-query';
import { useOrganisations, usePartnerRequests } from '@/lib/hooks/data-hooks';
import { createPartnerRequest } from '@/lib/api/partners';
import { AppShell } from '@/components/layout/app-shell';
import { Organisation, PartnerRequest } from '@/types';
import { useAuth, PERMISSIONS } from '@/lib/auth';
import { QueryState } from '@/components/shared/query-state';
import {
  Building2, Handshake, Mail, Phone,
  Search, ShieldCheck
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function PartnersPage() {
  const queryClient = useQueryClient();
  const { can } = useAuth();
  const canManagePartners = can(PERMISSIONS.MANAGE_PARTNERS);

  const [search, setSearch] = useState('');
  const [requestModalOpen, setRequestModalOpen] = useState(false);
  const [selectedOrg, setSelectedOrg] = useState<Organisation | null>(null);
  const [requestItem, setRequestItem] = useState('2x Heavy Inflatable Rescue Boats with Outboard Motors');
  const [sector, setSector] = useState('Rescue Operations');

  const {
    data: organisations = [],
    isLoading: orgsLoading,
    error: orgsError,
    refetch: refetchOrgs,
  } = useOrganisations();

  const {
    data: partnerRequests = [],
    isLoading: reqsLoading,
    error: reqsError,
    refetch: refetchReqs,
  } = usePartnerRequests();

  const createRequestMutation = useMutation({
    mutationFn: (data: { toOrganisationId: string; type: string; description: string }) =>
      createPartnerRequest(data),
    onSuccess: () => {
      queryClient.invalidateQueries({ queryKey: ['partnerRequests'] });
      setRequestModalOpen(false);
      toast.success(`Inter-agency assistance request dispatched to ${selectedOrg?.name}!`);
    },
    onError: (err: Error) => {
      toast.error(err.message || 'Failed to dispatch partner request');
    },
  });

  const filteredOrgs = organisations.filter((org) => {
    if (search && !org.name.toLowerCase().includes(search.toLowerCase())) return false;
    return true;
  });

  const handleCreateRequest = () => {
    if (!selectedOrg) return;
    if (!requestItem.trim()) {
      toast.error('Please specify the requested asset or capability');
      return;
    }

    createRequestMutation.mutate({
      toOrganisationId: selectedOrg.id,
      type: 'resource_request',
      description: `[Sector: ${sector}] ${requestItem}`,
    });
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Bar ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Partner Organisations & Inter-Agency Coordination</span>
              <span className="rounded-full bg-blue-500/10 px-2.5 py-0.5 text-xs font-semibold text-blue-600 dark:text-blue-400">
                {organisations.length} Active Partners
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              UN agencies, Red Cross Society, local NGOs, and Tri-forces disaster response integration
            </p>
          </div>

          <div className="flex items-center gap-2">
            {canManagePartners && (
              <Button
                onClick={() => {
                  setSelectedOrg(organisations[0] || null);
                  setRequestModalOpen(true);
                }}
                className="brand-gradient text-white font-semibold text-xs shadow-sm"
              >
                <Handshake className="size-3.5 mr-1.5" />
                Request Inter-Agency Support
              </Button>
            )}
          </div>
        </div>

        {/* ── 3 Summary KPI Cards ── */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Accredited Humanitarian Partners</span>
              <Building2 className="size-4 text-primary" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {organisations.length} Agencies
            </p>
            <span className="text-[10px] text-emerald-600 font-medium">Active bilateral operational MOUs</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Joint Operations Requests</span>
              <Handshake className="size-4 text-blue-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {partnerRequests.length}
            </p>
            <span className="text-[10px] text-blue-600 font-medium">Inter-agency resource sharing requests</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Interoperability Score</span>
              <ShieldCheck className="size-4 text-emerald-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              99.2%
            </p>
            <span className="text-[10px] text-emerald-600 font-medium">OCHA/Cluster coordination compliance</span>
          </div>
        </div>

        {/* ── Partners Directory Grid ── */}
        <div className="space-y-4">
          <div className="flex items-center justify-between">
            <h3 className="font-heading font-bold text-base text-foreground">
              Humanitarian Agency Directory
            </h3>
            <div className="w-64">
              <Input
                placeholder="Search partner organization..."
                value={search}
                onChange={(e) => setSearch(e.target.value)}
                className="h-8 text-xs bg-card"
              />
            </div>
          </div>

          <QueryState
            isLoading={orgsLoading}
            error={orgsError as Error}
            onRetry={() => refetchOrgs()}
            isEmpty={filteredOrgs.length === 0}
            emptyTitle="No Partner Organisations"
            emptyMessage="No humanitarian agencies found matching your search."
            skeletonCount={3}
            skeletonHeight="h-44"
          >
            <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-5">
              {filteredOrgs.map((org) => (
                <div
                  key={org.id}
                  className="rounded-2xl border border-border bg-card p-5 shadow-sm space-y-4 flex flex-col justify-between hover:border-slate-400 transition-all"
                >
                  <div>
                    <div className="flex items-start justify-between gap-2">
                      <h4 className="font-bold text-foreground text-sm font-heading">
                        {org.name}
                      </h4>
                      <span className="rounded-md bg-blue-500/10 px-2 py-0.5 text-[10px] font-bold text-blue-600 uppercase">
                        {org.type}
                      </span>
                    </div>

                    <p className="text-xs text-muted-foreground mt-1">
                      Frontline humanitarian disaster relief and cluster coordination partner.
                    </p>

                    {/* Contact Info */}
                    <div className="mt-3 space-y-1 text-xs text-muted-foreground">
                      <p className="flex items-center gap-1.5">
                        <Mail className="size-3 text-slate-400" />
                        {org.contactEmail}
                      </p>
                      <p className="flex items-center gap-1.5">
                        <Phone className="size-3 text-slate-400" />
                        {org.contactPhone}
                      </p>
                    </div>
                  </div>

                  <div className="pt-3 border-t border-border flex items-center justify-between text-xs">
                    <span className="text-muted-foreground">{org.contactPerson}</span>
                    {canManagePartners && (
                      <Button
                        size="xs"
                        variant="outline"
                        onClick={() => {
                          setSelectedOrg(org);
                          setRequestModalOpen(true);
                        }}
                      >
                        Request Aid
                      </Button>
                    )}
                  </div>
                </div>
              ))}
            </div>
          </QueryState>
        </div>

        {/* ── Joint Assistance Request Modal ── */}
        {selectedOrg && (
          <Dialog open={requestModalOpen} onOpenChange={setRequestModalOpen}>
            <DialogContent className="max-w-md">
              <DialogHeader>
                <DialogTitle className="text-base font-heading font-bold text-foreground">
                  Request Support from {selectedOrg.name}
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Submit a formal mutual aid resource requisition through the inter-agency cluster.
                </DialogDescription>
              </DialogHeader>

              <div className="space-y-4 pt-2 text-xs">
                <div>
                  <label className="font-semibold text-foreground">Requested Asset / Capability *</label>
                  <Input
                    value={requestItem}
                    onChange={(e) => setRequestItem(e.target.value)}
                    className="mt-1 h-9 text-xs"
                    placeholder="e.g. 2x Heavy Inflatable Rescue Boats"
                  />
                </div>

                <div>
                  <label className="font-semibold text-foreground">Operational Sector</label>
                  <select
                    value={sector}
                    onChange={(e) => setSector(e.target.value)}
                    className="mt-1 h-9 w-full rounded-md border border-border bg-card px-3 text-xs"
                  >
                    <option value="Emergency Food & Water">Emergency Food & Water</option>
                    <option value="Medical & First Aid">Medical & First Aid</option>
                    <option value="Rescue Operations">Rescue Operations</option>
                    <option value="Shelter Logistics">Shelter Logistics</option>
                  </select>
                </div>

                <div className="flex justify-end gap-2 pt-2 border-t border-border">
                  <Button variant="outline" size="sm" onClick={() => setRequestModalOpen(false)}>
                    Cancel
                  </Button>
                  <Button
                    size="sm"
                    className="brand-gradient text-white font-semibold"
                    onClick={handleCreateRequest}
                    disabled={createRequestMutation.isPending}
                  >
                    {createRequestMutation.isPending ? 'Sending...' : 'Send Requisition'}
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
