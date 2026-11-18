  'use client';

import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';
import { getDonations, getDonationCampaigns } from '@/lib/api';
import { AppShell } from '@/components/layout/app-shell';
import { Donation, DonationCampaign } from '@/types';
import {
  Heart, DollarSign, Package, CheckCircle2, ShieldCheck,
  TrendingUp, Sparkles, Plus, ExternalLink, ArrowRight, Building
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import {
  Dialog, DialogContent, DialogHeader, DialogTitle, DialogDescription
} from '@/components/ui/dialog';
import { toast } from 'sonner';

export default function DonorsPage() {
  const [pledgeModalOpen, setPledgeModalOpen] = useState(false);
  const [donorName, setDonorName] = useState('');
  const [amount, setAmount] = useState('25000');
  const [donationType, setDonationType] = useState<'monetary' | 'material'>('monetary');
  const [campaignId, setCampaignId] = useState('camp-001');

  const { data: campaigns = [] } = useQuery({
    queryKey: ['donationCampaigns'],
    queryFn: () => getDonationCampaigns(),
  });

  const { data: initialDonations = [] } = useQuery({
    queryKey: ['donations'],
    queryFn: () => getDonations(),
  });

  const [donations, setDonations] = useState<Donation[] | null>(null);
  const currentDonations = donations || initialDonations;

  const totalRaised = campaigns.reduce((acc, c) => acc + c.raisedAmount, 0);
  const totalTarget = campaigns.reduce((acc, c) => acc + c.goalAmount, 0);

  const handlePledge = () => {
    if (!amount) {
      toast.error('Please enter an amount or item quantity');
      return;
    }

    const newDonation: Donation = {
      id: `DON-${Date.now()}`,
      donorId: 'donor-custom',
      donorName: donorName || 'Anonymous Humanitarian',
      campaignId,
      campaignName: campaigns.find((c) => c.id === campaignId)?.name || 'Flood Relief',
      type: donationType,
      amount: donationType === 'monetary' ? Number(amount) : undefined,
      items: donationType === 'material' ? [{ name: 'Relief Supplies', quantity: Number(amount) || 100, unit: 'kits' }] : undefined,
      status: 'received',
      isSuspicious: false,
      createdAt: new Date().toISOString(),
      crisisEventId: 'crisis-001',
    };

    setDonations([newDonation, ...currentDonations]);
    setPledgeModalOpen(false);
    toast.success(`Thank you! Your donation pledge of ${donationType === 'monetary' ? 'LKR ' + Number(amount).toLocaleString() : amount + ' items'} was recorded.`);
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Top Bar ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Donor Funding & Transparency Portal</span>
              <span className="rounded-full bg-emerald-500/10 px-2.5 py-0.5 text-xs font-semibold text-emerald-600 dark:text-emerald-400">
                100% Audited
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              Live crisis appeal campaigns, financial transparency breakdown, and donor pledges
            </p>
          </div>

          <div className="flex items-center gap-2">
            <Button
              onClick={() => setPledgeModalOpen(true)}
              className="brand-gradient text-white font-semibold text-xs shadow-sm"
            >
              <Heart className="size-3.5 mr-1.5 fill-current" />
              Pledge Aid / Donate
            </Button>
          </div>
        </div>

        {/* ── 3 Summary KPI Cards ── */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Total Aid Mobilized</span>
              <DollarSign className="size-4 text-emerald-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              LKR {(totalRaised / 1000000).toFixed(1)}M
            </p>
            <span className="text-[10px] text-emerald-600 font-medium">
              Target: LKR {(totalTarget / 1000000).toFixed(1)}M ({Math.round((totalRaised / totalTarget) * 100)}% Funded)
            </span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Direct Aid Efficiency</span>
              <ShieldCheck className="size-4 text-primary" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              91.4%
            </p>
            <span className="text-[10px] text-primary font-medium">Direct aid to affected households</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Verified Donors</span>
              <Heart className="size-4 text-rose-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              {currentDonations.length * 8 + 42}
            </p>
            <span className="text-[10px] text-rose-600 font-medium">Citizens, diaspora & corporate partners</span>
          </div>
        </div>

        {/* ── Active Appeal Campaigns ── */}
        <div className="space-y-4">
          <h3 className="font-heading text-base font-bold text-foreground">
            Active Humanitarian Appeals
          </h3>

          <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-5">
            {campaigns.map((camp) => {
              const progressPct = Math.min(100, Math.round((camp.raisedAmount / camp.goalAmount) * 100));

              return (
                <div
                  key={camp.id}
                  className="rounded-2xl border border-border bg-card p-5 shadow-sm space-y-4 flex flex-col justify-between"
                >
                  <div>
                    <div className="flex items-start justify-between gap-2">
                      <h4 className="font-bold text-foreground text-sm font-heading">
                        {camp.name}
                      </h4>
                      <span className="rounded-full bg-emerald-500/10 px-2 py-0.5 text-[10px] font-bold text-emerald-600">
                        {progressPct}%
                      </span>
                    </div>

                    <p className="text-xs text-muted-foreground mt-1 line-clamp-2 leading-relaxed">
                      {camp.description}
                    </p>

                    {/* Progress Bar */}
                    <div className="mt-4 space-y-1">
                      <div className="flex justify-between text-[11px] font-mono">
                        <span className="font-bold text-foreground">
                          LKR {camp.raisedAmount.toLocaleString()}
                        </span>
                        <span className="text-muted-foreground">
                          LKR {camp.goalAmount.toLocaleString()}
                        </span>
                      </div>
                      <div className="h-2 w-full rounded-full bg-[var(--surface)] overflow-hidden">
                        <div
                          className="h-full rounded-full brand-gradient"
                          style={{ width: `${progressPct}%` }}
                        />
                      </div>
                    </div>
                  </div>

                  <div className="pt-3 border-t border-border flex items-center justify-between text-xs">
                    <span className="text-[11px] text-muted-foreground">
                      {camp.crisisEventId === 'crisis-001' ? 'Western Floods' : 'National Relief'}
                    </span>
                    <Button
                      size="xs"
                      className="brand-gradient text-white font-semibold"
                      onClick={() => {
                        setCampaignId(camp.id);
                        setPledgeModalOpen(true);
                      }}
                    >
                      Pledge to Fund
                    </Button>
                  </div>
                </div>
              );
            })}
          </div>
        </div>

        {/* ── Financial Transparency Breakdown & Recent Stream ── */}
        <div className="grid lg:grid-cols-12 gap-6">
          {/* Transparency Breakdown Card */}
          <div className="lg:col-span-5 rounded-2xl border border-border bg-card p-6 shadow-xs space-y-4">
            <h4 className="font-heading font-bold text-base text-foreground flex items-center gap-2">
              <ShieldCheck className="size-4 text-emerald-500" />
              <span>Fund Allocation Transparency</span>
            </h4>
            <p className="text-xs text-muted-foreground">
              Every rupee donated is audited in real-time on our immutable transparency ledger.
            </p>

            <div className="space-y-3 pt-2">
              <div>
                <div className="flex justify-between text-xs font-semibold mb-1">
                  <span>Direct Household Aid (Food, Water, Medical)</span>
                  <span className="text-emerald-600 font-mono">85%</span>
                </div>
                <div className="h-2 rounded-full bg-[var(--surface)] overflow-hidden">
                  <div className="h-full bg-emerald-500 rounded-full" style={{ width: '85%' }} />
                </div>
              </div>

              <div>
                <div className="flex justify-between text-xs font-semibold mb-1">
                  <span>Rescue Logistics & Fuel for Boats/Trucks</span>
                  <span className="text-primary font-mono">10%</span>
                </div>
                <div className="h-2 rounded-full bg-[var(--surface)] overflow-hidden">
                  <div className="h-full bg-primary rounded-full" style={{ width: '10%' }} />
                </div>
              </div>

              <div>
                <div className="flex justify-between text-xs font-semibold mb-1">
                  <span>Depot Operations & Administrative Audits</span>
                  <span className="text-slate-400 font-mono">5%</span>
                </div>
                <div className="h-2 rounded-full bg-[var(--surface)] overflow-hidden">
                  <div className="h-full bg-slate-400 rounded-full" style={{ width: '5%' }} />
                </div>
              </div>
            </div>
          </div>

          {/* Recent Contributions Feed */}
          <div className="lg:col-span-7 rounded-2xl border border-border bg-card p-6 shadow-xs space-y-4">
            <h4 className="font-heading font-bold text-base text-foreground">
              Live Donation Stream
            </h4>

            <div className="space-y-3 divide-y divide-border/60">
              {currentDonations.slice(0, 6).map((don) => (
                <div key={don.id} className="pt-3 first:pt-0 flex items-center justify-between text-xs">
                  <div>
                    <p className="font-bold text-foreground">
                      {don.donorName}
                    </p>
                    <p className="text-[11px] text-muted-foreground mt-0.5">
                      {don.campaignName} • {new Date(don.createdAt).toLocaleDateString()}
                    </p>
                  </div>
                  <div className="text-right">
                    <span className="font-mono font-bold text-emerald-600 dark:text-emerald-400">
                      {don.type === 'monetary'
                        ? `LKR ${don.amount?.toLocaleString()}`
                        : `${don.items?.[0]?.quantity || 100} ${don.items?.[0]?.unit || 'kits'}`}
                    </span>
                    <span className="block text-[10px] text-muted-foreground uppercase">
                      {don.status}
                    </span>
                  </div>
                </div>
              ))}
            </div>
          </div>
        </div>

        {/* ── Pledge Modal ── */}
        <Dialog open={pledgeModalOpen} onOpenChange={setPledgeModalOpen}>
          <DialogContent className="max-w-md">
            <DialogHeader>
              <DialogTitle className="text-base font-heading font-bold text-foreground">
                Pledge Humanitarian Aid
              </DialogTitle>
              <DialogDescription className="text-xs text-muted-foreground">
                Support disaster relief efforts with monetary contributions or material supplies.
              </DialogDescription>
            </DialogHeader>

            <div className="space-y-4 pt-2 text-xs">
              <div>
                <label className="font-semibold text-foreground">Donor Name (Leave blank for Anonymous)</label>
                <Input
                  placeholder="e.g. John Keells Foundation / Anonymous"
                  value={donorName}
                  onChange={(e) => setDonorName(e.target.value)}
                  className="mt-1 h-9 text-xs"
                />
              </div>

              <div>
                <label className="font-semibold text-foreground">Donation Type</label>
                <div className="grid grid-cols-2 gap-2 mt-1">
                  <button
                    type="button"
                    onClick={() => setDonationType('monetary')}
                    className={`rounded-lg py-2 text-xs font-semibold border transition-colors ${
                      donationType === 'monetary'
                        ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                        : 'border-border text-muted-foreground'
                    }`}
                  >
                    Monetary (LKR)
                  </button>
                  <button
                    type="button"
                    onClick={() => setDonationType('material')}
                    className={`rounded-lg py-2 text-xs font-semibold border transition-colors ${
                      donationType === 'material'
                        ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                        : 'border-border text-muted-foreground'
                    }`}
                  >
                    Material Supplies
                  </button>
                </div>
              </div>

              <div>
                <label className="font-semibold text-foreground">
                  {donationType === 'monetary' ? 'Contribution Amount (LKR)' : 'Supply Quantity (Units)'}
                </label>
                <Input
                  value={amount}
                  onChange={(e) => setAmount(e.target.value)}
                  className="mt-1 h-9 text-xs font-mono"
                />
              </div>

              <div className="flex justify-end gap-2 pt-2 border-t border-border">
                <Button variant="outline" size="sm" onClick={() => setPledgeModalOpen(false)}>
                  Cancel
                </Button>
                <Button size="sm" className="brand-gradient text-white font-semibold" onClick={handlePledge}>
                  Confirm Pledge
                </Button>
              </div>
            </div>
          </DialogContent>
        </Dialog>
      </div>
    </AppShell>
  );
}
