'use client';

import { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { getShelters, getAssistanceRequests, createAssistanceRequest, trackAssistanceRequest } from '@/lib/api';
import { AppShell } from '@/components/layout/app-shell';
import { QueryState } from '@/components/shared/query-state';
import {
  Flame, Utensils, Droplets, Home, Stethoscope, Shirt,
  Phone, MapPin, Users, CheckCircle2, Clock, Upload, AlertTriangle,
  ArrowRight, ArrowLeft, Sparkles, Search, Compass, Shield, Loader2
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { PriorityBadge, StatusBadge, CategoryIcon } from '@/components/shared/badges';
import { RequestCategory, Priority, Shelter, AssistanceRequest } from '@/types';
import { toast } from 'sonner';
import { z } from 'zod';

const citizenRequestSchema = z.object({
  citizenName: z.string().trim().min(2, 'Name must be at least 2 characters'),
  phone: z.string().trim().min(9, 'Please enter a valid phone number (at least 9 digits)'),
  description: z.string().trim().min(5, 'Please describe your situation in detail'),
  householdSize: z.number().min(1, 'Household size must be at least 1'),
  address: z.string().trim().min(3, 'Please enter your street address or landmark'),
});

export default function CitizenPortalPage() {
  const queryClient = useQueryClient();
  const [activeTab, setActiveTab] = useState<'request' | 'track' | 'shelters'>('request');

  // Wizard state
  const [step, setStep] = useState(1);
  const [category, setCategory] = useState<RequestCategory>('food');
  const [citizenName, setCitizenName] = useState('');
  const [phone, setPhone] = useState('');
  const [district, setDistrict] = useState('Colombo');
  const [address, setAddress] = useState('');
  const [householdSize, setHouseholdSize] = useState(4);
  const [description, setDescription] = useState('');
  const [specialNeeds, setSpecialNeeds] = useState<string[]>([]);
  const [submittedRequestId, setSubmittedRequestId] = useState<string | null>(null);

  // Tracking query state
  const [trackQuery, setTrackQuery] = useState('');
  const [isTrackingSearching, setIsTrackingSearching] = useState(false);
  const [fetchedTrackedRequest, setFetchedTrackedRequest] = useState<AssistanceRequest | null>(null);

  const { data: shelters = [], isLoading: sheltersLoading, error: sheltersError, refetch: refetchShelters } = useQuery({
    queryKey: ['shelters'],
    queryFn: () => getShelters(),
  });

  const { data: existingRequests = [] } = useQuery({
    queryKey: ['assistanceRequests'],
    queryFn: () => getAssistanceRequests(),
  });

  const createRequestMutation = useMutation({
    mutationFn: (data: Parameters<typeof createAssistanceRequest>[0]) =>
      createAssistanceRequest(data),
    onSuccess: (data) => {
      queryClient.invalidateQueries({ queryKey: ['assistanceRequests'] });
      queryClient.invalidateQueries({ queryKey: ['requests'] });
      const refId = (data as unknown as { referenceNumber?: string }).referenceNumber || data.id || 'REQ-SUBMITTED';
      setSubmittedRequestId(refId);
      setStep(4);
      toast.success('Emergency Assistance Request Submitted Successfully!');
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to submit emergency request';
      toast.error(msg);
    },
  });

  const categories: { id: RequestCategory; label: string; icon: typeof Utensils; desc: string }[] = [
    { id: 'food', label: 'Food & Rations', icon: Utensils, desc: 'Dry rations, cooked meals, baby formula' },
    { id: 'water', label: 'Drinking Water', icon: Droplets, desc: 'Clean bottled water, water purification kits' },
    { id: 'medical', label: 'Medical & First Aid', icon: Stethoscope, desc: 'Emergency medication, insulin, trauma aid' },
    { id: 'shelter', label: 'Emergency Shelter', icon: Home, desc: 'Evacuation safe zone, tarpaulins, bedding' },
    { id: 'clothing', label: 'Clothing & Blankets', icon: Shirt, desc: 'Dry clothes, warm blankets, sanitary kits' },
    { id: 'transport', label: 'Rescue Evacuation', icon: Compass, desc: 'Boat rescue, flooded area extraction' },
  ];

  const handleToggleSpecialNeed = (need: string) => {
    setSpecialNeeds((prev) =>
      prev.includes(need) ? prev.filter((n) => n !== need) : [...prev, need]
    );
  };

  const handleSubmitRequest = async () => {
    const validation = citizenRequestSchema.safeParse({
      citizenName,
      phone,
      description,
      householdSize,
      address,
    });

    if (!validation.success) {
      const firstError = validation.error.issues[0]?.message || 'Please check the form fields';
      toast.error(firstError);
      return;
    }

    createRequestMutation.mutate({
      category,
      priority: 'high',
      title: `${category.toUpperCase()} Assistance - ${citizenName}`,
      description,
      location: {
        lat: 6.9271,
        lng: 79.8612,
        address,
        district,
      },
      householdSize,
      specialNeeds,
    });
  };

  const handleSearchTrack = async () => {
    if (!trackQuery.trim()) {
      toast.error('Please enter a Request ID or Reference Number');
      return;
    }
    const query = trackQuery.trim();
    const local = existingRequests.find(
      (r) => r.id.toLowerCase() === query.toLowerCase() || (r as unknown as { referenceNumber?: string }).referenceNumber?.toLowerCase() === query.toLowerCase()
    );
    if (local) {
      setFetchedTrackedRequest(local);
      return;
    }

    setIsTrackingSearching(true);
    try {
      const res = await trackAssistanceRequest(query);
      setFetchedTrackedRequest(res);
    } catch {
      toast.error(`No assistance request found matching "${query}"`);
      setFetchedTrackedRequest(null);
    } finally {
      setIsTrackingSearching(false);
    }
  };

  const trackedRequest = fetchedTrackedRequest || existingRequests.find(
    (r) =>
      r.id.toLowerCase() === trackQuery.trim().toLowerCase() ||
      (r as unknown as { referenceNumber?: string }).referenceNumber?.toLowerCase() === trackQuery.trim().toLowerCase()
  );

  return (
    <AppShell>
      <div className="max-w-6xl mx-auto p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Header & Tab Navigation ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-2xl sm:text-3xl font-extrabold text-foreground flex items-center gap-2">
              <span>Citizen Assistance Portal</span>
              <span className="rounded-full bg-emerald-500/10 px-2.5 py-0.5 text-xs font-semibold text-emerald-600 dark:text-emerald-400">
                Active 24/7
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-1">
              Submit emergency assistance requests, track delivery status, or locate safe shelters.
            </p>
          </div>

          {/* Quick SOS Helpline buttons */}
          <div className="flex items-center gap-2 shrink-0">
            <a
              href="tel:1990"
              className="flex items-center gap-1.5 rounded-lg border border-red-500/30 bg-red-500/10 px-3 py-1.5 text-xs font-bold text-red-600 dark:text-red-400 hover:bg-red-500/20 transition-colors"
            >
              <Phone className="size-3.5" />
              <span>Ambulance: 1990</span>
            </a>
            <a
              href="tel:117"
              className="flex items-center gap-1.5 rounded-lg border border-amber-500/30 bg-amber-500/10 px-3 py-1.5 text-xs font-bold text-amber-700 dark:text-amber-400 hover:bg-amber-500/20 transition-colors"
            >
              <Phone className="size-3.5" />
              <span>Disaster DMC: 117</span>
            </a>
          </div>
        </div>

        {/* Tab Selection */}
        <div className="flex rounded-xl bg-[var(--surface)] p-1 border border-border text-xs sm:text-sm font-semibold max-w-md">
          <button
            onClick={() => {
              setActiveTab('request');
              setStep(1);
            }}
            className={`flex-1 rounded-lg py-2 transition-all ${
              activeTab === 'request'
                ? 'bg-card text-foreground shadow-xs'
                : 'text-muted-foreground hover:text-foreground'
            }`}
          >
            Request Aid
          </button>
          <button
            onClick={() => setActiveTab('track')}
            className={`flex-1 rounded-lg py-2 transition-all ${
              activeTab === 'track'
                ? 'bg-card text-foreground shadow-xs'
                : 'text-muted-foreground hover:text-foreground'
            }`}
          >
            Track My Request
          </button>
          <button
            onClick={() => setActiveTab('shelters')}
            className={`flex-1 rounded-lg py-2 transition-all ${
              activeTab === 'shelters'
                ? 'bg-card text-foreground shadow-xs'
                : 'text-muted-foreground hover:text-foreground'
            }`}
          >
            Find Shelters ({shelters.length})
          </button>
        </div>

        {/* ── TAB 1: Request Aid Wizard ── */}
        {activeTab === 'request' && (
          <div className="rounded-2xl border border-border bg-card p-6 shadow-sm max-w-3xl">
            {step < 4 && (
              <div className="mb-6 flex items-center justify-between border-b border-border pb-4">
                <div className="flex items-center gap-2">
                  <span className="flex size-7 items-center justify-center rounded-full brand-gradient text-white font-bold text-xs">
                    {step}
                  </span>
                  <span className="font-heading font-bold text-sm text-foreground">
                    {step === 1 && 'Step 1: Choose Assistance Category'}
                    {step === 2 && 'Step 2: Emergency Details & Household'}
                    {step === 3 && 'Step 3: Location & Contact Verification'}
                  </span>
                </div>
                <span className="text-xs text-muted-foreground font-mono">
                  Step {step} of 3
                </span>
              </div>
            )}

            {/* Step 1: Select Category */}
            {step === 1 && (
              <div className="space-y-4 animate-in fade-in">
                <div className="grid sm:grid-cols-2 gap-3">
                  {categories.map((c) => {
                    const Icon = c.icon;
                    const isSelected = category === c.id;
                    return (
                      <div
                        key={c.id}
                        onClick={() => setCategory(c.id)}
                        className={`cursor-pointer rounded-xl border p-4 transition-all ${
                          isSelected
                            ? 'border-[var(--brand-orange)] bg-orange-500/5 ring-2 ring-[var(--brand-orange)]/30'
                            : 'border-border bg-card hover:border-slate-400'
                        }`}
                      >
                        <div className="flex items-center gap-3">
                          <div
                            className={`rounded-lg p-2.5 ${
                              isSelected
                                ? 'bg-[var(--brand-orange)] text-white'
                                : 'bg-[var(--surface)] text-muted-foreground'
                            }`}
                          >
                            <Icon className="size-5" />
                          </div>
                          <div>
                            <p className="font-bold text-sm text-foreground">{c.label}</p>
                            <p className="text-xs text-muted-foreground mt-0.5">{c.desc}</p>
                          </div>
                        </div>
                      </div>
                    );
                  })}
                </div>

                <div className="flex justify-end pt-4">
                  <Button
                    onClick={() => setStep(2)}
                    className="brand-gradient text-white font-semibold"
                  >
                    Continue to Details
                    <ArrowRight className="size-4 ml-1.5" />
                  </Button>
                </div>
              </div>
            )}

            {/* Step 2: Emergency Details & Family Composition */}
            {step === 2 && (
              <div className="space-y-4 animate-in fade-in">
                <div>
                  <label className="text-xs font-semibold text-foreground">
                    Describe your urgent situation & requirements *
                  </label>
                  <Textarea
                    rows={4}
                    placeholder="e.g. Water is entering the ground floor. 4 family members including an 80-year-old on roof terrace. Need immediate evacuation and dry food rations."
                    value={description}
                    onChange={(e) => setDescription(e.target.value)}
                    className="mt-1.5 text-xs bg-[var(--surface)]"
                  />
                </div>

                <div className="grid sm:grid-cols-2 gap-4">
                  <div>
                    <label className="text-xs font-semibold text-foreground">
                      Total Family / Household Members
                    </label>
                    <div className="flex items-center gap-3 mt-1.5">
                      <Input
                        type="number"
                        min={1}
                        max={30}
                        value={householdSize}
                        onChange={(e) => setHouseholdSize(Number(e.target.value))}
                        className="h-9 w-24 text-xs font-mono bg-[var(--surface)]"
                      />
                      <span className="text-xs text-muted-foreground">people in household</span>
                    </div>
                  </div>

                  <div>
                    <label className="text-xs font-semibold text-foreground">
                      Special Vulnerabilities / Needs
                    </label>
                    <div className="flex flex-wrap gap-1.5 mt-1.5">
                      {[
                        'Elderly (65+)',
                        'Infants / Babies',
                        'Pregnant Mother',
                        'Wheelchair / Mobility',
                        'Chronic Illness (Insulin/Dialysis)',
                      ].map((need) => (
                        <button
                          key={need}
                          type="button"
                          onClick={() => handleToggleSpecialNeed(need)}
                          className={`rounded-lg px-2.5 py-1 text-xs font-medium transition-colors ${
                            specialNeeds.includes(need)
                              ? 'bg-rose-500 text-white'
                              : 'bg-[var(--surface)] border border-border text-muted-foreground hover:text-foreground'
                          }`}
                        >
                          {need}
                        </button>
                      ))}
                    </div>
                  </div>
                </div>

                <div className="flex items-center justify-between pt-4 border-t border-border">
                  <Button variant="outline" onClick={() => setStep(1)} size="sm">
                    <ArrowLeft className="size-4 mr-1.5" /> Back
                  </Button>
                  <Button
                    onClick={() => {
                      if (!description.trim()) {
                        toast.error('Please describe your situation');
                        return;
                      }
                      setStep(3);
                    }}
                    className="brand-gradient text-white font-semibold"
                  >
                    Continue to Location & Contact
                    <ArrowRight className="size-4 ml-1.5" />
                  </Button>
                </div>
              </div>
            )}

            {/* Step 3: Location & Contact */}
            {step === 3 && (
              <div className="space-y-4 animate-in fade-in">
                <div className="grid sm:grid-cols-2 gap-4">
                  <div>
                    <label className="text-xs font-semibold text-foreground">Full Name *</label>
                    <Input
                      placeholder="e.g. Kamani Perera"
                      value={citizenName}
                      onChange={(e) => setCitizenName(e.target.value)}
                      className="mt-1 h-9 text-xs bg-[var(--surface)]"
                    />
                  </div>

                  <div>
                    <label className="text-xs font-semibold text-foreground">Mobile Phone Number *</label>
                    <Input
                      placeholder="e.g. +94 77 123 4567"
                      value={phone}
                      onChange={(e) => setPhone(e.target.value)}
                      className="mt-1 h-9 text-xs bg-[var(--surface)]"
                    />
                  </div>
                </div>

                <div className="grid sm:grid-cols-2 gap-4">
                  <div>
                    <label className="text-xs font-semibold text-foreground">District</label>
                    <select
                      value={district}
                      onChange={(e) => setDistrict(e.target.value)}
                      className="mt-1 h-9 w-full rounded-md border border-border bg-[var(--surface)] px-3 text-xs"
                    >
                      {['Colombo', 'Gampaha', 'Kalutara', 'Ratnapura', 'Kegalle', 'Badulla', 'Batticaloa', 'Ampara'].map(
                        (d) => (
                          <option key={d} value={d}>
                            {d}
                          </option>
                        )
                      )}
                    </select>
                  </div>

                  <div>
                    <label className="text-xs font-semibold text-foreground">Street Address / Landmark *</label>
                    <Input
                      placeholder="e.g. 45/2 Temple Road, Kelaniya (Near Bridge)"
                      value={address}
                      onChange={(e) => setAddress(e.target.value)}
                      className="mt-1 h-9 text-xs bg-[var(--surface)]"
                    />
                  </div>
                </div>

                {/* AI Assurance Callout */}
                <div className="rounded-xl border border-violet-500/30 bg-violet-500/5 p-3.5 flex items-start gap-3">
                  <Sparkles className="size-5 text-violet-500 shrink-0 mt-0.5" />
                  <div className="text-xs space-y-1">
                    <p className="font-semibold text-violet-900 dark:text-violet-200">
                      Automated AI Triage Prioritization
                    </p>
                    <p className="text-muted-foreground leading-relaxed">
                      Your request will be evaluated by ReliefHub AI in real-time to determine urgency score and match the closest stockpile depot or rescue squad.
                    </p>
                  </div>
                </div>

                <div className="flex items-center justify-between pt-4 border-t border-border">
                  <Button variant="outline" onClick={() => setStep(2)} size="sm">
                    <ArrowLeft className="size-4 mr-1.5" /> Back
                  </Button>
                  <Button
                    onClick={handleSubmitRequest}
                    disabled={createRequestMutation.isPending}
                    className="brand-gradient text-white font-semibold"
                  >
                    {createRequestMutation.isPending ? (
                      <>
                        <Loader2 className="size-4 mr-1.5 animate-spin" />
                        Submitting…
                      </>
                    ) : (
                      <>
                        <CheckCircle2 className="size-4 mr-1.5" />
                        Submit Emergency Request
                      </>
                    )}
                  </Button>
                </div>
              </div>
            )}

            {/* Step 4: Submission Confirmation */}
            {step === 4 && (
              <div className="text-center py-6 space-y-4 animate-in zoom-in-95">
                <div className="inline-flex size-14 items-center justify-center rounded-full bg-emerald-500/10 text-emerald-600">
                  <CheckCircle2 className="size-8" />
                </div>

                <h3 className="font-heading text-xl font-bold text-foreground">
                  Assistance Request Submitted!
                </h3>

                <p className="text-xs text-muted-foreground max-w-md mx-auto">
                  Your request has been received by the Disaster Operations Center and prioritized.
                </p>

                <div className="inline-block rounded-xl border border-border bg-[var(--surface)] p-4 font-mono">
                  <p className="text-xs text-muted-foreground">Your Request Tracking ID:</p>
                  <p className="text-2xl font-bold text-primary mt-1">{submittedRequestId}</p>
                </div>

                <div className="pt-2 flex justify-center gap-3">
                  <Button
                    variant="outline"
                    onClick={() => {
                      setTrackQuery(submittedRequestId || '');
                      setActiveTab('track');
                    }}
                  >
                    Track Progress
                  </Button>
                  <Button
                    onClick={() => {
                      setStep(1);
                      setDescription('');
                    }}
                    className="brand-gradient text-white"
                  >
                    Submit Another Request
                  </Button>
                </div>
              </div>
            )}
          </div>
        )}

        {/* ── TAB 2: Track My Request ── */}
        {activeTab === 'track' && (
          <div className="space-y-6">
            <div className="rounded-2xl border border-border bg-card p-6 shadow-sm max-w-2xl">
              <h3 className="font-heading text-lg font-bold text-foreground mb-2">
                Track Assistance Status
              </h3>
              <p className="text-xs text-muted-foreground mb-4">
                Enter your Request ID (e.g. REQ-0001) to view live status and dispatch updates.
              </p>

              <div className="flex gap-2">
                <Input
                  placeholder="Enter Request ID or Reference Number..."
                  value={trackQuery}
                  onChange={(e) => setTrackQuery(e.target.value)}
                  onKeyDown={(e) => e.key === 'Enter' && handleSearchTrack()}
                  className="bg-[var(--surface)] text-xs h-10"
                />
                <Button
                  onClick={handleSearchTrack}
                  disabled={isTrackingSearching}
                  className="brand-gradient text-white font-semibold h-10"
                >
                  {isTrackingSearching ? (
                    <Loader2 className="size-4 mr-1.5 animate-spin" />
                  ) : (
                    <Search className="size-4 mr-1.5" />
                  )}
                  Search
                </Button>
              </div>
            </div>

            {/* Display Found Request */}
            {trackedRequest && (
              <div className="rounded-2xl border border-border bg-card p-6 shadow-sm max-w-2xl space-y-6 animate-in fade-in">
                <div className="flex items-center justify-between border-b border-border pb-4">
                  <div>
                    <div className="flex items-center gap-2 mb-1">
                      <PriorityBadge priority={trackedRequest.priority} />
                      <span className="font-mono text-xs font-bold text-muted-foreground">
                        {trackedRequest.id}
                      </span>
                    </div>
                    <h4 className="font-bold text-foreground text-base">
                      {trackedRequest.citizenName}
                    </h4>
                  </div>
                  <StatusBadge status={trackedRequest.status} />
                </div>

                {/* Progress Stepper */}
                <div>
                  <p className="text-xs font-semibold text-muted-foreground uppercase tracking-wider mb-3">
                    Fulfilment Journey
                  </p>
                  <div className="grid grid-cols-5 gap-2 text-center text-[10px]">
                    {[
                      { label: 'Submitted', done: true },
                      { label: 'Reviewed', done: trackedRequest.status !== 'submitted' },
                      { label: 'Allocated', done: ['allocated', 'dispatched', 'delivered'].includes(trackedRequest.status) },
                      { label: 'Dispatched', done: ['dispatched', 'delivered'].includes(trackedRequest.status) },
                      { label: 'Delivered', done: trackedRequest.status === 'delivered' },
                    ].map((stepItem, idx) => (
                      <div key={idx} className="space-y-1.5">
                        <div
                          className={`h-2 rounded-full transition-colors ${
                            stepItem.done ? 'bg-emerald-500' : 'bg-[var(--surface)] border border-border'
                          }`}
                        />
                        <span className={`font-semibold ${stepItem.done ? 'text-foreground' : 'text-muted-foreground'}`}>
                          {stepItem.label}
                        </span>
                      </div>
                    ))}
                  </div>
                </div>

                <div className="rounded-xl bg-[var(--surface)] p-3 text-xs space-y-1">
                  <p className="text-muted-foreground">Request Details:</p>
                  <p className="text-foreground">{trackedRequest.description}</p>
                  <p className="text-[11px] text-muted-foreground pt-1">
                    Location: {trackedRequest.location.address || trackedRequest.location.district}
                  </p>
                </div>
              </div>
            )}
          </div>
        )}

        {/* ── TAB 3: Find Shelters ── */}
        {activeTab === 'shelters' && (
          <div className="space-y-4">
            <QueryState
              isLoading={sheltersLoading}
              error={sheltersError}
              onRetry={() => refetchShelters()}
              isEmpty={shelters.length === 0}
              emptyTitle="No shelters available"
              emptyMessage="There are currently no active emergency relief shelters registered in this district."
            >
              <div className="flex items-center justify-between">
                <p className="text-xs text-muted-foreground">
                  Showing {shelters.length} active emergency relief centers & safe evacuation halls
                </p>
              </div>

              <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-4">
                {shelters.map((s) => {
                  const occupancyRate = Math.round((s.currentOccupancy / s.totalCapacity) * 100);
                  const isFull = occupancyRate >= 95;

                  return (
                    <div
                      key={s.id}
                      className="rounded-2xl border border-border bg-card p-5 shadow-sm space-y-3 flex flex-col justify-between"
                    >
                      <div>
                        <div className="flex items-start justify-between gap-2">
                          <h4 className="font-bold text-foreground text-sm font-heading">
                            {s.name}
                          </h4>
                          <span
                            className={`rounded-full px-2 py-0.5 text-[10px] font-bold ${
                              isFull
                                ? 'bg-red-500/10 text-red-600'
                                : 'bg-emerald-500/10 text-emerald-600'
                            }`}
                          >
                            {isFull ? 'Full' : 'Space Available'}
                          </span>
                        </div>

                        <p className="text-xs text-muted-foreground flex items-center gap-1 mt-1">
                          <MapPin className="size-3.5 text-slate-400" />
                          <span>{s.location.address} ({s.location.district})</span>
                        </p>

                        {/* Capacity Meter */}
                        <div className="mt-3 space-y-1">
                          <div className="flex justify-between text-[11px]">
                            <span className="text-muted-foreground">Occupancy</span>
                            <span className="font-mono font-semibold text-foreground">
                              {s.currentOccupancy} / {s.totalCapacity} ({occupancyRate}%)
                            </span>
                          </div>
                          <div className="h-2 w-full rounded-full bg-[var(--surface)] overflow-hidden">
                            <div
                              className={`h-full rounded-full transition-all ${
                                occupancyRate > 85 ? 'bg-red-500' : 'bg-primary'
                              }`}
                              style={{ width: `${occupancyRate}%` }}
                            />
                          </div>
                        </div>

                        {/* Facilities list */}
                        <div className="mt-3 flex flex-wrap gap-1">
                          {s.facilities.map((fac, idx) => (
                            <span
                              key={idx}
                              className="rounded-md bg-[var(--surface)] px-2 py-0.5 text-[10px] text-muted-foreground border border-border/80"
                            >
                              {fac}
                            </span>
                          ))}
                        </div>
                      </div>

                      <div className="pt-3 border-t border-border flex items-center justify-between text-xs">
                        <span className="text-muted-foreground">{s.contactPerson}</span>
                        <a
                          href={`tel:${s.contactPhone}`}
                          className="font-bold text-[var(--brand-orange)] hover:underline"
                        >
                          {s.contactPhone}
                        </a>
                      </div>
                    </div>
                  );
                })}
              </div>
            </QueryState>
          </div>
        )}
      </div>
    </AppShell>
  );
}
