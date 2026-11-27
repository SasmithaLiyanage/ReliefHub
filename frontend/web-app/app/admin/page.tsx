'use client';

import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getCrisisEvents } from '@/lib/api';
import { AppShell } from '@/components/layout/app-shell';
import { UserRole, CrisisEvent } from '@/types';
import { DEMO_USERS } from '@/lib/auth';
import {
  Settings, Users, Server, ShieldCheck, AlertTriangle, Plus,
  CheckCircle2, RefreshCw, Lock, Database, Cpu, Radio, Globe
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function AdminPage() {
  const [newCrisisOpen, setNewCrisisOpen] = useState(false);
  const [crisisName, setCrisisName] = useState('');
  const [crisisType, setCrisisType] = useState('flood');
  const [crisisDistrict, setCrisisDistrict] = useState('Kalutara');
  const [affectedCount, setAffectedCount] = useState('50000');

  const { data: initialCrises = [] } = useQuery({
    queryKey: ['crisisEvents'],
    queryFn: () => getCrisisEvents(),
  });

  const [crises, setCrises] = useState<CrisisEvent[] | null>(null);
  const currentCrises = crises || initialCrises;

  const handleDeclareCrisis = () => {
    if (!crisisName) {
      toast.error('Please enter a crisis event name');
      return;
    }

    const newEvent: CrisisEvent = {
      id: `crisis-${Date.now()}`,
      name: crisisName,
      type: crisisType as any,
      description: `Emergency crisis event declared for ${crisisDistrict} district.`,
      location: { lat: 6.5856, lng: 79.962, district: crisisDistrict, address: crisisDistrict },
      operationalArea: { type: 'circle', radiusKm: 25 },
      startDate: new Date().toISOString(),
      isActive: true,
      affectedPopulation: Number(affectedCount) || 25000,
      totalRequests: 0,
      resolvedRequests: 0,
    };

    setCrises([newEvent, ...currentCrises]);
    setNewCrisisOpen(false);
    toast.success(`Declared new active crisis event: "${crisisName}"`);
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Bar ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>System Administration & Crisis Governance</span>
              <span className="rounded-full bg-red-500/10 px-2.5 py-0.5 text-xs font-semibold text-red-600 dark:text-red-400">
                Root Access
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              Service uptime telemetry, crisis event declarations, and user role permission controls
            </p>
          </div>

          <div className="flex items-center gap-2">
            <Button
              onClick={() => setNewCrisisOpen(true)}
              className="brand-gradient text-white font-semibold text-xs shadow-sm"
            >
              <Plus className="size-3.5 mr-1.5" />
              Declare New Crisis Event
            </Button>
          </div>
        </div>

        {/* ── Microservice Health Checks ── */}
        <div className="space-y-3">
          <h3 className="font-heading font-bold text-base text-foreground flex items-center gap-2">
            <Server className="size-4 text-primary" />
            <span>Infrastructure & Microservice Health</span>
          </h3>

          <div className="grid sm:grid-cols-2 lg:grid-cols-4 gap-4">
            {[
              { name: 'Core Web API (ASP.NET 9)', latency: '14ms', status: 'Healthy', icon: Database },
              { name: 'AI Triage Engine (ReliefNet)', latency: '182ms', status: 'Healthy', icon: Cpu },
              { name: 'Cell Broadcast Gateway', latency: '42ms', status: 'Healthy', icon: Radio },
              { name: 'Google Maps GIS Service', latency: '68ms', status: 'Healthy', icon: Globe },
            ].map((srv, idx) => {
              const Icon = srv.icon;
              return (
                <div key={idx} className="rounded-2xl border border-border bg-card p-4 shadow-xs space-y-2">
                  <div className="flex items-center justify-between">
                    <span className="text-xs font-semibold text-foreground truncate">{srv.name}</span>
                    <Icon className="size-4 text-muted-foreground shrink-0" />
                  </div>
                  <div className="flex items-center justify-between pt-1">
                    <span className="font-mono text-xs text-muted-foreground">{srv.latency}</span>
                    <span className="flex items-center gap-1 text-[10px] font-bold text-emerald-600">
                      <span className="size-1.5 rounded-full bg-emerald-500" />
                      {srv.status}
                    </span>
                  </div>
                </div>
              );
            })}
          </div>
        </div>

        {/* ── Active Crisis Events Manager ── */}
        <div className="rounded-2xl border border-border bg-card p-6 shadow-xs space-y-4">
          <div className="flex items-center justify-between border-b border-border pb-3">
            <div>
              <h3 className="font-heading font-bold text-base text-foreground">
                Active Crisis Operations
              </h3>
              <p className="text-xs text-muted-foreground">
                High-level disaster incidents currently active on ReliefHub
              </p>
            </div>
          </div>

          <div className="grid sm:grid-cols-3 gap-4">
            {currentCrises.map((c) => (
              <div key={c.id} className="rounded-xl border border-border bg-[var(--surface)] p-4 space-y-2">
                <div className="flex items-start justify-between">
                  <h4 className="font-bold text-sm text-foreground">{c.name}</h4>
                  <span className="rounded-full bg-emerald-500/10 px-2 py-0.5 text-[10px] font-bold text-emerald-600">
                    Active
                  </span>
                </div>
                <p className="text-xs text-muted-foreground line-clamp-2">{c.description}</p>
                <div className="pt-2 border-t border-border/60 flex items-center justify-between text-[11px] text-muted-foreground font-mono">
                  <span>{c.location.district}</span>
                  <span>{c.affectedPopulation.toLocaleString()} affected</span>
                </div>
              </div>
            ))}
          </div>
        </div>

        {/* ── User & Role Administration Table ── */}
        <div className="rounded-2xl border border-border bg-card overflow-hidden shadow-xs space-y-3 p-4">
          <div className="border-b border-border pb-3">
            <h3 className="font-heading font-bold text-base text-foreground flex items-center gap-2">
              <Users className="size-4 text-primary" />
              <span>User & Role Governance</span>
            </h3>
            <p className="text-xs text-muted-foreground">
              Manage operational personnel, assign RBAC privileges, and audit access credentials
            </p>
          </div>

          <div className="overflow-x-auto custom-scrollbar">
            <table className="w-full text-left text-xs">
              <thead className="bg-[var(--surface)] border-b border-border text-muted-foreground font-semibold">
                <tr>
                  <th className="py-2.5 px-3">Personnel</th>
                  <th className="py-2.5 px-3">Email</th>
                  <th className="py-2.5 px-3">Assigned Role</th>
                  <th className="py-2.5 px-3">Organisation</th>
                  <th className="py-2.5 px-3">Account Status</th>
                  <th className="py-2.5 px-3 text-right">Actions</th>
                </tr>
              </thead>
              <tbody className="divide-y divide-border/60">
                {Object.values(DEMO_USERS).map((u) => (
                  <tr key={u.id} className="hover:bg-[var(--surface)] transition-colors">
                    <td className="py-3 px-3 font-bold text-foreground">{u.name}</td>
                    <td className="py-3 px-3 text-muted-foreground font-mono">{u.email}</td>
                    <td className="py-3 px-3">
                      <span className="rounded bg-primary/10 px-2 py-0.5 text-[10px] font-bold text-primary capitalize">
                        {u.role.replace('_', ' ')}
                      </span>
                    </td>
                    <td className="py-3 px-3 text-muted-foreground">{u.organisation || 'ReliefHub National'}</td>
                    <td className="py-3 px-3">
                      <span className="flex items-center gap-1 text-[10px] font-bold text-emerald-600">
                        <CheckCircle2 className="size-3" />
                        Active
                      </span>
                    </td>
                    <td className="py-3 px-3 text-right">
                      <Button
                        size="xs"
                        variant="ghost"
                        onClick={() => toast.info(`Managing permissions for ${u.name}`)}
                      >
                        Edit Privileges
                      </Button>
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </div>

        {/* ── Declare New Crisis Modal ── */}
        <Dialog open={newCrisisOpen} onOpenChange={setNewCrisisOpen}>
          <DialogContent className="max-w-md">
            <DialogHeader>
              <DialogTitle className="text-base font-heading font-bold text-foreground">
                Declare New Disaster Crisis Event
              </DialogTitle>
              <DialogDescription className="text-xs text-muted-foreground">
                Creates a new operational command environment with dedicated incident triage queues.
              </DialogDescription>
            </DialogHeader>

            <div className="space-y-4 pt-2 text-xs">
              <div>
                <label className="font-semibold text-foreground">Crisis Name *</label>
                <Input
                  placeholder="e.g. Kalutara River Basin Flood 2026"
                  value={crisisName}
                  onChange={(e) => setCrisisName(e.target.value)}
                  className="mt-1 h-9 text-xs"
                />
              </div>

              <div className="grid grid-cols-2 gap-3">
                <div>
                  <label className="font-semibold text-foreground">Disaster Type</label>
                  <select
                    value={crisisType}
                    onChange={(e) => setCrisisType(e.target.value)}
                    className="mt-1 h-9 w-full rounded-md border border-border bg-card px-2 text-xs"
                  >
                    <option value="flood">Flood</option>
                    <option value="landslide">Landslide</option>
                    <option value="earthquake">Earthquake</option>
                    <option value="cyclone">Cyclone / Storm</option>
                    <option value="drought">Drought</option>
                  </select>
                </div>

                <div>
                  <label className="font-semibold text-foreground">Primary District</label>
                  <Input
                    value={crisisDistrict}
                    onChange={(e) => setCrisisDistrict(e.target.value)}
                    className="mt-1 h-9 text-xs"
                  />
                </div>
              </div>

              <div>
                <label className="font-semibold text-foreground">Estimated Affected Population</label>
                <Input
                  value={affectedCount}
                  onChange={(e) => setAffectedCount(e.target.value)}
                  className="mt-1 h-9 text-xs font-mono"
                />
              </div>

              <div className="flex justify-end gap-2 pt-2 border-t border-border">
                <Button variant="outline" size="sm" onClick={() => setNewCrisisOpen(false)}>
                  Cancel
                </Button>
                <Button size="sm" className="brand-gradient text-white font-semibold" onClick={handleDeclareCrisis}>
                  Declare Crisis Event
                </Button>
              </div>
            </div>
          </DialogContent>
        </Dialog>
      </div>
    </AppShell>
  );
}
