'use client';

import Link from 'next/link';
import { useState } from 'react';
import { useRouter } from 'next/navigation';
import {
  ShieldAlert, Flame, Home, Heart, Users, ArrowRight, CheckCircle2,
  Phone, Sparkles, MapPin, Clock, Search, ExternalLink, ChevronRight,
  Droplets, Utensils, Stethoscope
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { useAuth } from '@/lib/auth';
import { UserRole } from '@/types';
import { toast } from 'sonner';

export default function LandingPage() {
  const router = useRouter();
  const { login } = useAuth();
  const [trackId, setTrackId] = useState('');

  const handleTrack = (e: React.FormEvent) => {
    e.preventDefault();
    if (!trackId.trim()) {
      toast.error('Please enter a valid Request ID (e.g., REQ-0001)');
      return;
    }
    router.push(`/citizen?track=${encodeURIComponent(trackId.trim())}`);
  };

  const quickRoles: { role: UserRole; label: string; desc: string; href: string }[] = [
    {
      role: 'emergency_coordinator',
      label: 'Emergency Coordinator',
      desc: 'Real-time Command Center with interactive map & live incident queue',
      href: '/dashboard',
    },
    {
      role: 'citizen',
      label: 'Citizen Portal',
      desc: 'Request emergency food, water, medical aid, or find nearest shelter',
      href: '/citizen',
    },
    {
      role: 'case_manager',
      label: 'Case Manager',
      desc: 'Review triage, approve AI recommendations, and assign resources',
      href: '/cases',
    },
    {
      role: 'resource_manager',
      label: 'Logistics & Depots',
      desc: 'Manage stockpiles, dispatch tracking, and prevent supply deficits',
      href: '/resources',
    },
    {
      role: 'volunteer_coordinator',
      label: 'Volunteer Ops',
      desc: 'Coordinate field rescue teams, skill matching, and tasks',
      href: '/volunteers',
    },
    {
      role: 'donor_officer',
      label: 'Donors & Transparency',
      desc: 'Track public aid campaigns, funding allocations, and transparency',
      href: '/donors',
    },
  ];

  return (
    <div className="min-h-screen bg-background text-foreground flex flex-col selection:bg-[var(--brand-orange)]/20 selection:text-[var(--brand-orange)]">
      {/* ── Top Alert Banner ── */}
      <div className="bg-red-600 px-4 py-2 text-white text-xs font-medium">
        <div className="max-w-7xl mx-auto flex items-center justify-between gap-3">
          <div className="flex items-center gap-2 truncate">
            <span className="flex size-2 rounded-full bg-white animate-ping" />
            <span className="font-bold uppercase tracking-wider text-[11px] bg-red-700 px-1.5 py-0.5 rounded">
              Level 3 Warning
            </span>
            <span className="truncate">
              Western Province Floods 2026: Kelani River flood spill alert active for Kaduwela, Kolonnawa & Kelaniya.
            </span>
          </div>
          <div className="flex items-center gap-4 shrink-0 text-[11px]">
            <span className="hidden sm:inline">Disaster Hotline: <strong>117</strong></span>
            <Link href="/citizen" className="underline hover:text-red-100 font-semibold">
              Emergency SOS →
            </Link>
          </div>
        </div>
      </div>

      {/* ── Navigation Header ── */}
      <header className="sticky top-0 z-40 border-b border-border/80 bg-background/90 backdrop-blur-md px-4 sm:px-8 py-3.5 flex items-center justify-between">
        <div className="flex items-center gap-3">
          <div className="flex size-9 items-center justify-center rounded-xl bg-white shadow-sm border border-slate-200">
            <img
              src="/brand/Reliefhub_without_bg.png"
              alt="ReliefHub"
              className="h-8 w-auto"
              onError={(e) => {
                (e.target as HTMLImageElement).style.display = 'none';
              }}
            />
          </div>
          <span className="font-heading text-xl font-bold tracking-tight text-[var(--navy)] dark:text-white">
            Relief<span className="text-[var(--brand-orange)]">Hub</span>
          </span>
        </div>

        <nav className="hidden md:flex items-center gap-6 text-sm font-medium text-muted-foreground">
          <Link href="/dashboard" className="hover:text-foreground transition-colors">
            Command Center
          </Link>
          <Link href="/citizen" className="hover:text-foreground transition-colors">
            Request Aid
          </Link>
          <Link href="/shelters" className="hover:text-foreground transition-colors">
            Find Shelters
          </Link>
          <Link href="/donors" className="hover:text-foreground transition-colors">
            Donate
          </Link>
          <Link href="/ai-governance" className="hover:text-foreground transition-colors">
            AI Ethics & Audit
          </Link>
        </nav>

        <div className="flex items-center gap-2.5">
          <Link href="/login">
            <Button variant="outline" size="sm" className="font-medium text-xs">
              Sign In
            </Button>
          </Link>
          <Link href="/citizen">
            <Button size="sm" className="brand-gradient text-white font-medium text-xs shadow-sm">
              <Flame className="size-3.5 mr-1 text-amber-200" />
              Emergency Request
            </Button>
          </Link>
        </div>
      </header>

      {/* ── Hero Section ── */}
      <section className="relative overflow-hidden pt-12 pb-16 lg:pt-20 lg:pb-24 border-b border-border bg-gradient-to-b from-[var(--surface)] to-background">
        <div className="max-w-7xl mx-auto px-4 sm:px-6 lg:px-8">
          <div className="grid lg:grid-cols-12 gap-12 items-center">
            {/* Left copy */}
            <div className="lg:col-span-7 space-y-6">
              <div className="inline-flex items-center gap-2 rounded-full border border-[var(--brand-orange)]/30 bg-orange-500/10 px-3 py-1 text-xs font-semibold text-[var(--brand-orange)]">
                <Sparkles className="size-3.5" />
                <span>AI-Assisted Humanitarian Crisis Management & Triage</span>
              </div>

              <h1 className="font-heading text-4xl sm:text-5xl lg:text-6xl font-extrabold tracking-tight text-[var(--navy)] dark:text-white leading-[1.12]">
                Coordinating Relief.{' '}
                <span className="bg-gradient-to-r from-[var(--brand-red)] to-[var(--brand-orange)] bg-clip-text text-transparent">
                  Saving Lives
                </span>{' '}
                in Real-Time.
              </h1>

              <p className="text-base sm:text-lg text-muted-foreground max-w-2xl leading-relaxed">
                ReliefHub connects affected citizens, emergency coordinators, ground volunteers, and aid depots during natural disasters. Intelligent automated triage prioritizes critical requests in seconds.
              </p>

              {/* Action Buttons */}
              <div className="flex flex-wrap gap-3 pt-2">
                <Link href="/citizen">
                  <Button size="lg" className="brand-gradient text-white font-semibold shadow-lg hover:shadow-orange-500/25 transition-all text-sm h-12 px-6">
                    <Flame className="size-4 mr-2 text-amber-200" />
                    Request Emergency Aid
                  </Button>
                </Link>
                <Link href="/dashboard">
                  <Button size="lg" variant="outline" className="font-semibold text-sm h-12 px-6">
                    Open Command Center
                    <ArrowRight className="size-4 ml-2" />
                  </Button>
                </Link>
              </div>

              {/* Fast Track Request ID Bar */}
              <form onSubmit={handleTrack} className="pt-2 flex max-w-md gap-2">
                <div className="relative flex-1">
                  <Search className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                  <Input
                    placeholder="Track existing request (e.g. REQ-0001)..."
                    value={trackId}
                    onChange={(e) => setTrackId(e.target.value)}
                    className="pl-9 h-10 text-xs bg-card"
                  />
                </div>
                <Button type="submit" variant="secondary" size="sm" className="h-10 px-4 text-xs font-semibold">
                  Track Status
                </Button>
              </form>
            </div>

            {/* Right Live Operational Telemetry Card */}
            <div className="lg:col-span-5">
              <div className="rounded-2xl border border-border bg-card p-6 shadow-xl space-y-6">
                <div className="flex items-center justify-between pb-3 border-b border-border">
                  <div className="flex items-center gap-2">
                    <span className="relative flex size-3">
                      <span className="absolute inline-flex h-full w-full animate-ping rounded-full bg-emerald-400 opacity-75"></span>
                      <span className="relative inline-flex size-3 rounded-full bg-emerald-500"></span>
                    </span>
                    <span className="font-heading font-bold text-sm text-foreground">
                      Live Operational Status
                    </span>
                  </div>
                  <span className="text-xs font-mono text-muted-foreground">
                    Active Incident: WP-FL-26
                  </span>
                </div>

                {/* 4 Key KPI Metrics */}
                <div className="grid grid-cols-2 gap-3">
                  <div className="rounded-xl bg-[var(--surface)] p-3.5 border border-border/80">
                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="text-xs font-medium">Assistance Ingested</span>
                      <Users className="size-4 text-primary" />
                    </div>
                    <p className="font-heading text-2xl font-bold text-foreground mt-1">1,420</p>
                    <span className="text-[10px] text-emerald-600 font-medium">↑ 42 in past hour</span>
                  </div>

                  <div className="rounded-xl bg-[var(--surface)] p-3.5 border border-border/80">
                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="text-xs font-medium">Triage Latency</span>
                      <Clock className="size-4 text-violet-500" />
                    </div>
                    <p className="font-heading text-2xl font-bold text-foreground mt-1">1.8s</p>
                    <span className="text-[10px] text-violet-600 font-medium">AI Automated Classification</span>
                  </div>

                  <div className="rounded-xl bg-[var(--surface)] p-3.5 border border-border/80">
                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="text-xs font-medium">Shelters Active</span>
                      <Home className="size-4 text-blue-500" />
                    </div>
                    <p className="font-heading text-2xl font-bold text-foreground mt-1">12</p>
                    <span className="text-[10px] text-blue-600 font-medium">78% Avg Occupancy</span>
                  </div>

                  <div className="rounded-xl bg-[var(--surface)] p-3.5 border border-border/80">
                    <div className="flex items-center justify-between text-muted-foreground">
                      <span className="text-xs font-medium">Aid Delivered</span>
                      <CheckCircle2 className="size-4 text-emerald-500" />
                    </div>
                    <p className="font-heading text-2xl font-bold text-foreground mt-1">84%</p>
                    <span className="text-[10px] text-emerald-600 font-medium">Critical cases fulfilled</span>
                  </div>
                </div>

                {/* Emergency Contact Strip */}
                <div className="rounded-xl border border-red-500/30 bg-red-500/5 p-3.5 flex items-center justify-between">
                  <div className="flex items-center gap-2.5">
                    <Phone className="size-4 text-red-500" />
                    <div>
                      <p className="text-xs font-bold text-foreground">Disaster Management Call Center</p>
                      <p className="text-[11px] text-muted-foreground">24/7 Sinhala, Tamil & English Helpline</p>
                    </div>
                  </div>
                  <a
                    href="tel:117"
                    className="font-mono text-sm font-bold text-red-600 dark:text-red-400 bg-red-100 dark:bg-red-950/60 px-3 py-1 rounded-lg hover:bg-red-200 transition-colors"
                  >
                    Dial 117
                  </a>
                </div>
              </div>
            </div>
          </div>
        </div>
      </section>

      {/* ── Interactive Role Switcher & Screen Explorer ── */}
      <section className="py-16 max-w-7xl mx-auto px-4 sm:px-6 lg:px-8 w-full">
        <div className="text-center max-w-2xl mx-auto mb-10">
          <h2 className="font-heading text-2xl sm:text-3xl font-bold text-foreground">
            Explore ReliefHub by User Role
          </h2>
          <p className="text-sm text-muted-foreground mt-2">
            Switch between personas or click any role below to launch right into that specialized interface.
          </p>
        </div>

        <div className="grid sm:grid-cols-2 lg:grid-cols-3 gap-4">
          {quickRoles.map((qr) => (
            <div
              key={qr.role}
              onClick={() => {
                login(qr.role);
                router.push(qr.href);
              }}
              className="group cursor-pointer rounded-2xl border border-border bg-card p-5 transition-all duration-200 hover:border-[var(--brand-orange)] hover:shadow-lg hover:-translate-y-0.5"
            >
              <div className="flex items-center justify-between mb-3">
                <span className="rounded-lg bg-[var(--surface)] px-2.5 py-1 text-xs font-semibold text-primary">
                  {qr.label}
                </span>
                <ChevronRight className="size-4 text-muted-foreground group-hover:translate-x-1 group-hover:text-[var(--brand-orange)] transition-all" />
              </div>
              <p className="text-xs text-muted-foreground leading-relaxed">
                {qr.desc}
              </p>
              <div className="mt-4 flex items-center text-xs font-semibold text-[var(--brand-orange)]">
                <span>Open {qr.label} Screen →</span>
              </div>
            </div>
          ))}
        </div>
      </section>

      {/* ── Footer ── */}
      <footer className="mt-auto border-t border-border bg-[var(--surface)] py-8 px-4 sm:px-8 text-center text-xs text-muted-foreground">
        <div className="max-w-7xl mx-auto flex flex-col sm:flex-row items-center justify-between gap-4">
          <p>© 2026 ReliefHub Humanitarian Platform. Open-source crisis management system.</p>
          <div className="flex items-center gap-6">
            <Link href="/ai-governance" className="hover:text-foreground">AI Governance</Link>
            <Link href="/analytics" className="hover:text-foreground">Analytics</Link>
            <Link href="/admin" className="hover:text-foreground">System Health</Link>
          </div>
        </div>
      </footer>
    </div>
  );
}
