'use client';

import { useState } from 'react';
import { useQuery, useMutation, useQueryClient } from '@tanstack/react-query';
import { getCommunications, broadcastCommunication } from '@/lib/api';
import { useAuth } from '@/lib/auth';
import { AppShell } from '@/components/layout/app-shell';
import { QueryState } from '@/components/shared/query-state';
import { Communication } from '@/types';
import {
  MessageSquare, Radio, Send, Bell, AlertTriangle, CheckCircle2,
  Phone, Globe, Users, ShieldAlert, Sparkles, Clock, Check, Loader2
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { Textarea } from '@/components/ui/textarea';
import { toast } from 'sonner';
import { z } from 'zod';

const broadcastSchema = z.object({
  title: z.string().trim().min(3, 'Please enter a broadcast title (at least 3 characters)'),
  message: z.string().trim().min(10, 'Message body must be at least 10 characters'),
  channels: z.array(z.string()).min(1, 'Select at least one delivery gateway'),
});

export default function CommunicationsPage() {
  const queryClient = useQueryClient();
  const { can, user } = useAuth();
  const [channels, setChannels] = useState<string[]>(['sms', 'push', 'radio']);
  const [district, setDistrict] = useState('Western Province (Colombo, Gampaha, Kalutara)');
  const [severity, setSeverity] = useState<'critical' | 'high' | 'info'>('critical');
  const [title, setTitle] = useState('URGENT: Kelani River Inundation Warning — Evacuation Advisory');
  const [message, setMessage] = useState(
    'Kelani River water levels have breached major spill thresholds. Residents in Kaduwela, Kolonnawa and Kelaniya low-lying areas are advised to immediately evacuate to identified high-ground shelters. Disaster Hotline: 117.'
  );

  const { data: comms = [], isLoading, error, refetch } = useQuery({
    queryKey: ['communications'],
    queryFn: () => getCommunications(),
  });

  const canBroadcast = can('send_communications') || user?.role === 'emergency_coordinator' || user?.role === 'system_admin';

  const broadcastMutation = useMutation({
    mutationFn: (data: Parameters<typeof broadcastCommunication>[0]) => broadcastCommunication(data),
    onSuccess: (data) => {
      queryClient.invalidateQueries({ queryKey: ['communications'] });
      toast.success(`Emergency broadcast successfully transmitted across ${channels.length} channels!`);
    },
    onError: (err: unknown) => {
      const msg = err instanceof Error ? err.message : 'Failed to transmit broadcast';
      toast.error(msg);
    },
  });

  const handleToggleChannel = (ch: string) => {
    setChannels((prev) =>
      prev.includes(ch) ? prev.filter((c) => c !== ch) : [...prev, ch]
    );
  };

  const handleSendBroadcast = () => {
    if (!canBroadcast) {
      toast.error('You do not have permission to transmit public emergency broadcasts');
      return;
    }

    const validation = broadcastSchema.safeParse({ title, message, channels });
    if (!validation.success) {
      const err = validation.error.issues[0]?.message || 'Please check broadcast details';
      toast.error(err);
      return;
    }

    broadcastMutation.mutate({
      subject: title.trim(),
      body: message.trim(),
      severity,
      channels,
      language: 'en',
    });
  };

  return (
    <AppShell>
      <div className="p-4 sm:p-6 lg:p-8 space-y-6">
        {/* ── Header ── */}
        <div className="flex flex-col sm:flex-row sm:items-center justify-between gap-4 border-b border-border pb-4">
          <div>
            <h1 className="font-heading text-xl sm:text-2xl font-extrabold text-foreground flex items-center gap-2">
              <span>Emergency Communications & Broadcast Center</span>
              <span className="rounded-full bg-red-500/10 px-2.5 py-0.5 text-xs font-semibold text-red-600 dark:text-red-400">
                Early Warning System Active
              </span>
            </h1>
            <p className="text-xs sm:text-sm text-muted-foreground mt-0.5">
              Rapid multi-channel public dissemination via Cellular SMS Broadcast, Disaster Push Notifications & FM Radio
            </p>
          </div>
        </div>

        {/* ── 3 Summary KPI Cards ── */}
        <div className="grid grid-cols-1 sm:grid-cols-3 gap-4">
          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Citizens Reached Today</span>
              <Users className="size-4 text-emerald-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              425,000+
            </p>
            <span className="text-[10px] text-emerald-600 font-medium">98.4% Cellular Delivery Rate</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Active Channels</span>
              <Radio className="size-4 text-primary" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              4 Gateways
            </p>
            <span className="text-[10px] text-primary font-medium">Cell Broadcast, SMS, Radio, In-App Push</span>
          </div>

          <div className="rounded-2xl border border-border bg-card p-4 shadow-xs">
            <div className="flex items-center justify-between text-muted-foreground">
              <span className="text-xs font-medium">Avg Dissemination Speed</span>
              <Clock className="size-4 text-blue-500" />
            </div>
            <p className="font-heading text-2xl font-bold text-foreground mt-1">
              1.4s
            </p>
            <span className="text-[10px] text-blue-600 font-medium">From alert trigger to citizen handset</span>
          </div>
        </div>

        {/* ── Broadcast Composer & History Grid ── */}
        <div className="grid lg:grid-cols-12 gap-6">
          {/* Composer Form */}
          <div className="lg:col-span-6 rounded-2xl border border-border bg-card p-6 shadow-sm space-y-4">
            <h3 className="font-heading font-bold text-base text-foreground flex items-center gap-2">
              <Send className="size-4 text-primary" />
              <span>Compose Emergency Public Broadcast</span>
            </h3>

            {/* Severity Picker */}
            <div>
              <label className="text-xs font-semibold text-foreground">Alert Severity Level</label>
              <div className="grid grid-cols-3 gap-2 mt-1.5">
                {[
                  { id: 'critical', label: 'Critical Evacuation', color: 'border-red-500 bg-red-500/10 text-red-600' },
                  { id: 'high', label: 'High Warning', color: 'border-orange-500 bg-orange-500/10 text-orange-600' },
                  { id: 'info', label: 'Public Advisory', color: 'border-blue-500 bg-blue-500/10 text-blue-600' },
                ].map((s) => (
                  <button
                    key={s.id}
                    type="button"
                    onClick={() => setSeverity(s.id as 'critical' | 'high' | 'info')}
                    className={`rounded-lg py-1.5 text-xs font-bold border transition-all ${
                      severity === s.id ? s.color : 'border-border text-muted-foreground'
                    }`}
                  >
                    {s.label}
                  </button>
                ))}
              </div>
            </div>

            {/* Channels Multi-Toggle */}
            <div>
              <label className="text-xs font-semibold text-foreground">Delivery Gateways</label>
              <div className="flex flex-wrap gap-2 mt-1.5">
                {[
                  { id: 'sms', label: 'Cell Broadcast / SMS' },
                  { id: 'push', label: 'ReliefHub App Push' },
                  { id: 'radio', label: 'National Radio Feed' },
                  { id: 'email', label: 'NGO Agency Dispatch' },
                ].map((ch) => (
                  <button
                    key={ch.id}
                    type="button"
                    onClick={() => handleToggleChannel(ch.id)}
                    className={`rounded-lg px-3 py-1.5 text-xs font-semibold border transition-colors ${
                      channels.includes(ch.id)
                        ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                        : 'border-border text-muted-foreground'
                    }`}
                  >
                    {ch.label}
                  </button>
                ))}
              </div>
            </div>

            {/* Target Area */}
            <div>
              <label className="text-xs font-semibold text-foreground">Target Geographic Geo-Fence</label>
              <select
                value={district}
                onChange={(e) => setDistrict(e.target.value)}
                className="mt-1.5 h-9 w-full rounded-md border border-border bg-[var(--surface)] px-3 text-xs"
              >
                <option value="Western Province (Colombo, Gampaha, Kalutara)">Western Province (Colombo, Gampaha, Kalutara)</option>
                <option value="Kelani River Inundation Corridor Only">Kelani River Inundation Corridor Only</option>
                <option value="Sabaragamuwa Landslide Zones (Ratnapura, Kegalle)">Sabaragamuwa Landslide Zones (Ratnapura, Kegalle)</option>
                <option value="Eastern Province (Batticaloa, Ampara)">Eastern Province (Batticaloa, Ampara)</option>
                <option value="Islandwide All Provinces">Islandwide All Provinces</option>
              </select>
            </div>

            {/* Title */}
            <div>
              <label className="text-xs font-semibold text-foreground">Broadcast Headline</label>
              <Input
                value={title}
                onChange={(e) => setTitle(e.target.value)}
                className="mt-1 h-9 text-xs"
              />
            </div>

            {/* Message Body */}
            <div>
              <label className="text-xs font-semibold text-foreground">Message Content (English / Sinhala / Tamil)</label>
              <Textarea
                rows={4}
                value={message}
                onChange={(e) => setMessage(e.target.value)}
                className="mt-1 text-xs"
              />
            </div>

            <Button
              onClick={handleSendBroadcast}
              disabled={broadcastMutation.isPending || !canBroadcast}
              className="w-full brand-gradient text-white font-semibold h-11 shadow-sm"
            >
              {broadcastMutation.isPending ? (
                <>
                  <Loader2 className="size-4 mr-2 animate-spin" />
                  Transmitting Broadcast…
                </>
              ) : (
                <>
                  <Send className="size-4 mr-2" />
                  Transmit Multi-Channel Broadcast Now
                </>
              )}
            </Button>
          </div>

          {/* Broadcast History */}
          <div className="lg:col-span-6 rounded-2xl border border-border bg-card p-6 shadow-sm space-y-4">
            <h3 className="font-heading font-bold text-base text-foreground">
              Broadcast Log & Transmission History
            </h3>

            <QueryState
              isLoading={isLoading}
              error={error}
              onRetry={() => refetch()}
              isEmpty={comms.length === 0}
              emptyTitle="No broadcasts sent"
              emptyMessage="No emergency broadcast communications have been recorded."
            >
              <div className="space-y-3.5 divide-y divide-border/60">
                {comms.map((item) => (
                  <div key={item.id} className="pt-3.5 first:pt-0 space-y-2 text-xs">
                    <div className="flex items-start justify-between gap-2">
                      <h4 className="font-bold text-foreground text-xs leading-snug">
                        {item.subject}
                      </h4>
                      <span className="rounded bg-emerald-500/10 px-1.5 py-0.5 text-[10px] font-mono font-bold text-emerald-600 shrink-0">
                        {item.recipientCount > 0 ? Math.round((item.deliveredCount / item.recipientCount) * 100) : 99}% Delivered
                      </span>
                    </div>

                    <p className="text-muted-foreground leading-relaxed line-clamp-2">
                      {item.body}
                    </p>

                    <div className="flex items-center justify-between text-[11px] text-muted-foreground pt-1">
                      <span className="uppercase text-[10px] font-mono font-semibold text-primary">{item.type} • {item.recipientCount.toLocaleString()} recipients</span>
                      <span className="font-mono">
                        {item.sentAt ? new Date(item.sentAt).toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }) : 'Recent'}
                      </span>
                    </div>
                  </div>
                ))}
              </div>
            </QueryState>
          </div>
        </div>
      </div>
    </AppShell>
  );
}
