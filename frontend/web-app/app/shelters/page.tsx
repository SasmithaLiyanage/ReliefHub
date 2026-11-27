'use client';

import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getShelters } from '@/lib/api';
import { AppShell } from '@/components/layout/app-shell';
import { Shelter } from '@/types';
import {
  Home, Users, MapPin, Phone, Plus, CheckCircle2, AlertTriangle,
  Search, Filter, ShieldCheck, HeartPulse, Sparkles, Bed, Utensils
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function SheltersPage() {
  const [search, setSearch] = useState('');
  const [districtFilter, setDistrictFilter] = useState('all');
  const [selectedShelter, setSelectedShelter] = useState<Shelter | null>(null);
  const [checkInModalOpen, setCheckInModalOpen] = useState(false);
  const [checkInCount, setCheckInCount] = useState(4);
  const [headOfHousehold, setHeadOfHousehold] = useState('');

  const { data: initialShelters = [], isLoading } = useQuery({
    queryKey: ['shelters'],
    queryFn: () => getShelters(),
  });

  const [shelters, setShelters] = useState<Shelter[] | null>(null);
  const currentShelters = shelters || initialShelters;

  const totalCapacity = currentShelters.reduce((acc, s) => acc + s.totalCapacity, 0);
  const totalOccupancy = currentShelters.reduce((acc, s) => acc + s.currentOccupancy, 0);
  const overallRate = totalCapacity > 0 ? Math.round((totalOccupancy / totalCapacity) * 100) : 0;

  const filteredShelters = currentShelters.filter((s) => {
    if (search && !s.name.toLowerCase().includes(search.toLowerCase())) return false;
    if (districtFilter !== 'all' && s.location.district !== districtFilter) return false;
    return true;
  });

  const handleConfirmCheckIn = () => {
    if (!selectedShelter || !headOfHousehold) {
      toast.error('Please enter Head of Household name');
      return;
    }

    if (selectedShelter.currentOccupancy + checkInCount > selectedShelter.totalCapacity) {
      toast.error('Shelter does not have enough remaining capacity');
      return;
    }

    const updated = currentShelters.map((s) =>
      s.id === selectedShelter.id
        ? { ...s, currentOccupancy: s.currentOccupancy + checkInCount }
        : s
    );

    setShelters(updated);
    setCheckInModalOpen(false);
    toast.success(`Checked in family of ${checkInCount} (${headOfHousehold}) into ${selectedShelter.name}`);
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Bar ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Shelter Operations & Evacuation Centers</span>
              <span className="rounded-full bg-blue-500/10 px-2.5 py-0.5 text-xs font-semibold text-blue-600 dark:text-blue-400">
                {currentShelters.length} Shelters
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              Live capacity monitoring, family registration, and facility management
            </p>
          </div>

          <div className="flex items-center gap-2">
            <Button
              onClick={() => {
                setSelectedShelter(currentShelters[0] || null);
                setCheckInModalOpen(true);
              }}
              className="brand-gradient text-white font-semibold text-xs shadow-sm"
            >
              <Plus className="size-3.5 mr-1.5" />
              Check-In Displaced Family
            </Button>
          </div>
        </div>

        {/* ── 3 Summary KPI Meters ── */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Total Capacity</span>
              <Bed className="size-4 text-primary" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {totalCapacity.toLocaleString()} <span className="text-xs text-muted-foreground font-normal">beds</span>
            </p>
            <p className="text-[10px] text-muted-foreground mt-1">Across Western, Sabaragamuwa & Eastern zones</p>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Current Occupancy</span>
              <Users className="size-4 text-blue-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {totalOccupancy.toLocaleString()} <span className="text-xs text-muted-foreground font-normal">evacuees</span>
            </p>
            <p className="text-[10px] text-blue-600 font-medium mt-1">
              {totalCapacity - totalOccupancy} remaining beds available
            </p>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">System Occupancy Load</span>
              <ShieldCheck className="size-4 text-emerald-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {overallRate}%
            </p>
            <div className="h-1.5 w-full rounded-full bg-[var(--surface)] border mt-2 overflow-hidden">
              <div
                className={`h-full rounded-full ${
                  overallRate > 85 ? 'bg-red-500' : 'bg-emerald-500'
                }`}
                style={{ width: `${overallRate}%` }}
              />
            </div>
          </div>
        </div>

        {/* ── Filters ── */}
        <div className="flex flex-wrap items-center gap-3">
          <div className="relative w-full sm:w-64">
            <Search className="pointer-events-none absolute left-2.5 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
            <Input
              placeholder="Search shelter by name..."
              value={search}
              onChange={(e) => setSearch(e.target.value)}
              className="h-8 pl-8 text-xs bg-card"
            />
          </div>

          <select
            value={districtFilter}
            onChange={(e) => setDistrictFilter(e.target.value)}
            className="h-8 rounded-lg border border-border bg-card px-2.5 text-xs text-foreground"
          >
            <option value="all">All Districts</option>
            <option value="Colombo">Colombo</option>
            <option value="Gampaha">Gampaha</option>
            <option value="Ratnapura">Ratnapura</option>
            <option value="Batticaloa">Batticaloa</option>
          </select>
        </div>

        {/* ── Shelters Grid ── */}
        <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-5">
          {filteredShelters.map((s) => {
            const occupancyPct = Math.round((s.currentOccupancy / s.totalCapacity) * 100);
            const isFull = occupancyPct >= 95;
            const isHigh = occupancyPct >= 80;

            return (
              <div
                key={s.id}
                className="rounded-2xl border border-border bg-card p-5 shadow-sm space-y-4 flex flex-col justify-between hover:border-slate-400 transition-all"
              >
                <div>
                  <div className="flex items-start justify-between gap-2">
                    <div>
                      <h4 className="font-bold text-foreground text-sm font-heading">
                        {s.name}
                      </h4>
                      <p className="text-xs text-muted-foreground flex items-center gap-1 mt-1">
                        <MapPin className="size-3.5 text-slate-400" />
                        <span>{s.location.address} ({s.location.district})</span>
                      </p>
                    </div>

                    <span
                      className={`rounded-full px-2 py-0.5 text-[10px] font-bold shrink-0 ${
                        isFull
                          ? 'bg-red-500/10 text-red-600'
                          : isHigh
                          ? 'bg-amber-500/10 text-amber-600'
                          : 'bg-emerald-500/10 text-emerald-600'
                      }`}
                    >
                      {isFull ? 'At Capacity' : `${occupancyPct}% Full`}
                    </span>
                  </div>

                  {/* Meter Bar */}
                  <div className="mt-4 space-y-1">
                    <div className="flex justify-between text-[11px]">
                      <span className="text-muted-foreground">Capacity</span>
                      <span className="font-mono font-semibold text-foreground">
                        {s.currentOccupancy} / {s.totalCapacity} Beds
                      </span>
                    </div>
                    <div className="h-2 w-full rounded-full bg-[var(--surface)] overflow-hidden">
                      <div
                        className={`h-full rounded-full transition-all ${
                          isFull ? 'bg-red-500' : isHigh ? 'bg-amber-500' : 'bg-primary'
                        }`}
                        style={{ width: `${occupancyPct}%` }}
                      />
                    </div>
                  </div>

                  {/* Services & Facilities */}
                  <div className="mt-4 space-y-1.5">
                    <p className="text-[10px] font-semibold text-muted-foreground uppercase tracking-wider">
                      Available Facilities
                    </p>
                    <div className="flex flex-wrap gap-1">
                      {s.facilities.map((fac, idx) => (
                        <span
                          key={idx}
                          className="rounded-md bg-[var(--surface)] px-2 py-0.5 text-[10px] font-medium text-muted-foreground border border-border"
                        >
                          {fac}
                        </span>
                      ))}
                    </div>
                  </div>

                  {s.accessibilityFeatures && s.accessibilityFeatures.length > 0 && (
                    <div className="mt-2.5 flex flex-wrap gap-1">
                      {s.accessibilityFeatures.map((acc, idx) => (
                        <span
                          key={idx}
                          className="rounded-md bg-blue-500/10 px-2 py-0.5 text-[10px] font-semibold text-blue-600 dark:text-blue-400"
                        >
                          ♿ {acc}
                        </span>
                      ))}
                    </div>
                  )}
                </div>

                {/* Footer Actions */}
                <div className="pt-3 border-t border-border flex items-center justify-between">
                  <div className="text-xs">
                    <p className="text-[10px] text-muted-foreground">Coordinator</p>
                    <p className="font-bold text-foreground">{s.contactPerson}</p>
                  </div>

                  <Button
                    size="xs"
                    variant="outline"
                    onClick={() => {
                      setSelectedShelter(s);
                      setCheckInModalOpen(true);
                    }}
                  >
                    Check In
                  </Button>
                </div>
              </div>
            );
          })}
        </div>

        {/* ── Check-In Modal ── */}
        {selectedShelter && (
          <Dialog open={checkInModalOpen} onOpenChange={setCheckInModalOpen}>
            <DialogContent className="max-w-md">
              <DialogHeader>
                <DialogTitle className="text-base font-heading font-bold text-foreground">
                  Check-In Evacuees to {selectedShelter.name}
                </DialogTitle>
                <DialogDescription className="text-xs text-muted-foreground">
                  Available space: {selectedShelter.totalCapacity - selectedShelter.currentOccupancy} beds remaining.
                </DialogDescription>
              </DialogHeader>

              <div className="space-y-4 pt-2 text-xs">
                <div>
                  <label className="font-semibold text-foreground">Head of Household Name *</label>
                  <Input
                    placeholder="e.g. Sunil Weerasinghe"
                    value={headOfHousehold}
                    onChange={(e) => setHeadOfHousehold(e.target.value)}
                    className="mt-1 h-9 text-xs"
                  />
                </div>

                <div>
                  <label className="font-semibold text-foreground">Number of Family Members Checking In</label>
                  <Input
                    type="number"
                    min={1}
                    max={selectedShelter.totalCapacity - selectedShelter.currentOccupancy}
                    value={checkInCount}
                    onChange={(e) => setCheckInCount(Number(e.target.value))}
                    className="mt-1 h-9 text-xs font-mono"
                  />
                </div>

                <div className="flex justify-end gap-2 pt-2 border-t border-border">
                  <Button variant="outline" size="sm" onClick={() => setCheckInModalOpen(false)}>
                    Cancel
                  </Button>
                  <Button size="sm" className="brand-gradient text-white font-semibold" onClick={handleConfirmCheckIn}>
                    Confirm Check-In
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
