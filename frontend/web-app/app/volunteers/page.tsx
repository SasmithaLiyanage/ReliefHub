'use client';

import { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { getVolunteers, getVolunteerTasks, createVolunteerTask, mobilizeVolunteers } from '@/lib/api';
import { useAuth } from '@/lib/auth';
import { AppShell } from '@/components/layout/app-shell';
import { QueryState } from '@/components/shared/query-state';
import { Volunteer, VolunteerTask, VolunteerStatus } from '@/types';
import {
  UserCheck, Users, ShieldAlert, Award, Phone, CheckCircle2,
  Clock, MapPin, Search, Plus, Radio, Send, Sparkles, Loader2
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function VolunteersPage() {
  const queryClient = useQueryClient();
  const { can, user } = useAuth();
  const [search, setSearch] = useState('');
  const [statusFilter, setStatusFilter] = useState<string>('all');
  const [skillFilter, setSkillFilter] = useState<string>('all');
  const [assignModalOpen, setAssignModalOpen] = useState(false);
  const [selectedVolunteer, setSelectedVolunteer] = useState<Volunteer | null>(null);
  const [taskDescription, setTaskDescription] = useState('Distribute dry rations to Kolonnawa flood victims');

  const { data: volunteers = [], isLoading, error, refetch } = useQuery({
    queryKey: ['volunteers'],
    queryFn: () => getVolunteers(),
  });

  const canManage = can('manage_volunteers') || can('assign_tasks') || user?.role === 'emergency_coordinator' || user?.role === 'volunteer_coordinator' || user?.role === 'system_admin';

  const assignTaskMutation = useMutation({
    mutationFn: ({ volunteerId, description }: { volunteerId: string; description: string }) =>
      createVolunteerTask(volunteerId, {
        title: 'Emergency Response Task',
        description,
        location: selectedVolunteer?.location || { lat: 6.9271, lng: 79.8612, district: 'Western' },
      }),
    onSuccess: (_, vars) => {
      queryClient.invalidateQueries({ queryKey: ['volunteers'] });
      queryClient.invalidateQueries({ queryKey: ['volunteerTasks'] });
      setAssignModalOpen(false);
      toast.success(`Dispatched volunteer to mission: "${vars.description}"`);
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to assign volunteer mission';
      toast.error(msg);
    },
  });

  const mobilizeMutation = useMutation({
    mutationFn: () =>
      mobilizeVolunteers({
        message: 'EMERGENCY MOBILIZATION BROADCAST: Responders needed in Western Province flood zone',
        channels: ['sms', 'push'],
      }),
    onSuccess: () => {
      toast.warning('EMERGENCY MOBILIZATION BROADCAST sent to all available volunteers via SMS & Push!');
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to broadcast mobilization';
      toast.error(msg);
    },
  });

  const availableCount = volunteers.filter((v) => v.status === 'available').length;
  const onTaskCount = volunteers.filter((v) => v.status === 'on_task').length;

  const filteredVolunteers = volunteers.filter((v) => {
    if (search && !v.name.toLowerCase().includes(search.toLowerCase())) return false;
    if (statusFilter !== 'all' && v.status !== statusFilter) return false;
    if (skillFilter !== 'all' && !v.skills.some((s) => s.toLowerCase().includes(skillFilter.toLowerCase())))
      return false;
    return true;
  });

  const handleAssignTask = () => {
    if (!canManage) {
      toast.error('You do not have permission to deploy volunteers');
      return;
    }
    if (!selectedVolunteer) return;
    if (!taskDescription.trim()) {
      toast.error('Please enter mission instructions');
      return;
    }
    assignTaskMutation.mutate({
      volunteerId: selectedVolunteer.id,
      description: taskDescription.trim(),
    });
  };

  const handleBroadcastMobilization = () => {
    if (!canManage) {
      toast.error('You do not have permission to mobilize volunteers');
      return;
    }
    mobilizeMutation.mutate();
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Bar ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Volunteer Operations & Deployment</span>
              <span className="rounded-full bg-emerald-500/10 px-2.5 py-0.5 text-xs font-semibold text-emerald-600 dark:text-emerald-400">
                {availableCount} Responders Ready
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              Roster management, skill matching, field dispatch, and rapid emergency mobilization
            </p>
          </div>

          {canManage && (
            <div className="flex items-center gap-2">
              <Button
                onClick={handleBroadcastMobilization}
                disabled={mobilizeMutation.isPending}
                className="bg-red-600 hover:bg-red-700 text-white font-semibold text-xs shadow-sm"
              >
                {mobilizeMutation.isPending ? (
                  <Loader2 className="size-3.5 mr-1.5 animate-spin" />
                ) : (
                  <Radio className="size-3.5 mr-1.5 animate-pulse" />
                )}
                Mobilize All Responders
              </Button>
            </div>
          )}
        </div>

        {/* ── 3 Summary KPI Cards ── */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Available Responders</span>
              <UserCheck className="size-4 text-emerald-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {availableCount}
            </p>
            <span className="text-[10px] text-emerald-600 font-medium">Equipped & standing by for dispatch</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Currently Deployed</span>
              <Clock className="size-4 text-primary" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {onTaskCount}
            </p>
            <span className="text-[10px] text-primary font-medium">Active in field flood zones</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Total Registered Force</span>
              <Users className="size-4 text-blue-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {volunteers.length}
            </p>
            <span className="text-[10px] text-blue-600 font-medium">Certified emergency disaster responders</span>
          </div>
        </div>

        {/* ── Filters ── */}
        <div className="flex flex-wrap items-center gap-3">
          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input
              placeholder="Search volunteers by name..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="h-8 pl-8 text-xs bg-card"
            />
          </div>

          <select
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Statuses</option>
            <option value="available">Available</option>
            <option value="on_task">On Task</option>
            <option value="unavailable">Unavailable</option>
          </select>

          <select
            value={skillFilter}
            onChange={(e) => setSkillFilter(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Skills</option>
            <option value="First Aid">First Aid</option>
            <option value="Search & Rescue">Search & Rescue</option>
            <option value="Boat">Boat Operator</option>
            <option value="Medical">Medical / Doctor</option>
            <option value="Logistics">Logistics</option>
          </select>
        </div>

        {/* ── Volunteer Grid with QueryState ── */}
        <QueryState
          isLoading={isLoading}
          error={error}
          onRetry={() => refetch()}
          isEmpty={filteredVolunteers.length === 0}
          emptyTitle="No volunteers found"
          emptyMessage="No volunteer responders match your search or filter criteria."
        >
          <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-5">
            {filteredVolunteers.map((v) => {
              const isAvailable = v.status === 'available';
              const isOnTask = v.status === 'on_task';

              return (
                <div
                  key={v.id}
                  className="rounded-2xl border border-border bg-card p-5 shadow-sm space-y-4 flex flex-col justify-between hover:border-slate-400 transition-all"
                >
                  <div>
                    <div className="flex items-start justify-between gap-2">
                      <div>
                        <h4 className="font-bold text-foreground text-sm font-heading">
                          {v.name}
                        </h4>
                        <p className="text-xs text-muted-foreground flex items-center gap-1 mt-0.5">
                          <Phone className="size-3 text-slate-400" />
                          <span>{v.phone}</span>
                        </p>
                      </div>

                      <span
                        className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                          isAvailable
                            ? 'bg-emerald-500/10 text-emerald-600'
                            : isOnTask
                            ? 'bg-amber-500/10 text-amber-600'
                            : 'bg-slate-500/10 text-slate-600'
                        }`}
                      >
                        {v.status.replace('_', ' ').toUpperCase()}
                      </span>
                    </div>

                    {/* Skills badges */}
                    <div className="mt-3 space-y-1.5">
                      <p className="text-[10px] font-semibold text-muted-foreground uppercase tracking-wider">
                        Certified Skills
                      </p>
                      <div className="flex flex-wrap gap-1">
                        {v.skills.map((skill, idx) => (
                          <span
                            key={idx}
                            className="rounded-md bg-[var(--surface)] px-2 py-0.5 text-[10px] font-medium text-muted-foreground border border-border"
                          >
                            {skill}
                          </span>
                        ))}
                      </div>
                    </div>

                    {/* Location & Rating */}
                    <div className="mt-3 flex items-center justify-between text-[11px] text-muted-foreground">
                      <span className="flex items-center gap-1">
                        <MapPin className="size-3.5 text-slate-400" />
                        {v.location.district || 'Western'}
                      </span>
                      <span className="font-semibold text-amber-500">
                        ★ {v.rating.toFixed(1)}
                      </span>
                    </div>
                  </div>

                  <div className="pt-3 border-t border-border flex items-center justify-between">
                    <span className="text-[11px] font-mono text-muted-foreground">
                      {v.completedTasks} missions completed
                    </span>

                    {canManage ? (
                      <Button
                        size="xs"
                        disabled={!isAvailable}
                        variant={isAvailable ? 'default' : 'outline'}
                        className={isAvailable ? 'brand-gradient text-white font-medium' : ''}
                        onClick={() => {
                          setSelectedVolunteer(v);
                          setAssignModalOpen(true);
                        }}
                      >
                        {isAvailable ? 'Assign Mission' : 'Deployed'}
                      </Button>
                    ) : (
                      <span className="text-[11px] text-muted-foreground italic">View only</span>
                    )}
                  </div>
                </div>
              );
            })}
          </div>
        </QueryState>

        {/* ── Assign Task Modal ── */}
        {selectedVolunteer && (
          <Dialog open={assignModalOpen} onOpenChange={setAssignModalOpen}>
            <DialogContent className="max-w-md">
              <DialogHeader>
                <DialogTitle className="text-base font-heading font-bold text-foreground">
                  Deploy Volunteer: {selectedVolunteer.name}
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Skills: {selectedVolunteer.skills.join(', ')}
                </DialogDescription>
              </DialogHeader>

              <div className="space-y-4 pt-2 text-xs">
                <div>
                  <label className="font-semibold text-foreground">Mission Instructions & Destination</label>
                  <Input
                    value={taskDescription}
                    onChange={(e) => setTaskDescription(e.target.value)}
                    className="mt-1 h-9 text-xs"
                  />
                </div>

                <div>
                  <label className="font-semibold text-foreground">Associated Incident ID</label>
                  <Input defaultValue="REQ-0001 (Family on roof evacuation)" className="mt-1 h-9 text-xs" />
                </div>

                <div className="flex justify-end gap-2 pt-2 border-t border-border">
                  <Button variant="outline" size="sm" onClick={() => setAssignModalOpen(false)}>
                    Cancel
                  </Button>
                  <Button
                    size="sm"
                    disabled={assignTaskMutation.isPending}
                    className="brand-gradient text-white font-semibold"
                    onClick={handleAssignTask}
                  >
                    {assignTaskMutation.isPending ? (
                      <>
                        <Loader2 className="size-3.5 mr-1.5 animate-spin" />
                        Deploying…
                      </>
                    ) : (
                      'Confirm Field Dispatch'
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
