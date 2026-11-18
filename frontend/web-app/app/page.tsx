'use client';

import Link from 'next/link';
import { useState, useEffect } from 'react';
import { useRouter } from 'next/navigation';
import {
  Flame,
  ArrowRight,
  Search,
  ChevronRight,
  CheckCircle2,
  Users,
  Clock,
  Home,
  Phone,
  Sparkles,
  ShieldCheck,
  Lock,
  Languages,
  Zap,
  Map,
  AlertTriangle,
  Anchor,
  Compass,
  Satellite,
  ClipboardCheck,
  Package,
  HeartHandshake,
  Landmark,
  Shield,
  Stethoscope,
  Check,
  User,
  Radio,
  ExternalLink
} from 'lucide-react';
import { useAuth } from '@/lib/auth';
import { UserRole } from '@/types';
import { toast } from 'sonner';

export default function LandingPage() {
  const router = useRouter();
  const { login } = useAuth();

  const [trackInput, setTrackInput] = useState('');
  const [trackedData, setTrackedData] = useState<{
    id: string;
    unit: string;
    eta: string;
  } | null>(null);

  // Live ticking clock in GMT+5:30 (Sri Lanka Standard Time)
  const [liveTime, setLiveTime] = useState('');

  useEffect(() => {
    const updateClock = () => {
      const now = new Date();
      const timeStr = now.toLocaleTimeString('en-US', {
        timeZone: 'Asia/Colombo',
        hour12: false,
        hour: '2-digit',
        minute: '2-digit',
        second: '2-digit',
      });
      setLiveTime(`${timeStr} GMT+5:30`);
    };

    updateClock();
    const interval = setInterval(updateClock, 1000);
    return () => clearInterval(interval);
  }, []);

  const handleTrackSubmit = (e?: React.FormEvent) => {
    if (e) e.preventDefault();
    const clean = trackInput.trim();
    if (!clean) {
      toast.error('Please enter a valid Request ID (e.g. REQ-0001) or Phone / National ID');
      return;
    }

    const formattedId = clean.toUpperCase();
    setTrackedData({
      id: formattedId,
      unit: 'Boat Squad Bravo',
      eta: '18 mins',
    });
    toast.success(`Active emergency unit telemetry retrieved for ${formattedId}`);
  };

  const handleRoleSelect = (role: UserRole, href: string) => {
    login(role);
    router.push(href);
  };

  const quickRoles: {
    role: UserRole;
    label: string;
    desc: string;
    href: string;
    icon: typeof Satellite;
    tagClass: string;
    tagTextClass: string;
  }[] = [
    {
      role: 'emergency_coordinator',
      label: 'Emergency Coordinator',
      desc: 'Real-time Command Center with interactive map & live incident queue',
      href: '/dashboard',
      icon: Satellite,
      tagClass: 'bg-[#ffdbce] text-[#370e00] dark:bg-amber-950/70 dark:text-amber-200',
      tagTextClass: 'text-[#a73a00] dark:text-amber-300',
    },
    {
      role: 'citizen',
      label: 'Citizen Portal',
      desc: 'Request emergency food, water, medical aid, or find nearest shelter',
      href: '/citizen',
      icon: User,
      tagClass: 'bg-[#ffdad6] text-[#93000a] dark:bg-red-950/70 dark:text-red-200',
      tagTextClass: 'text-[#b70011] dark:text-red-400',
    },
    {
      role: 'case_manager',
      label: 'Case Manager',
      desc: 'Review triage, approve AI recommendations, and assign resources',
      href: '/cases',
      icon: ClipboardCheck,
      tagClass: 'bg-[#e2e7ff] text-[#131b2e] dark:bg-slate-800 dark:text-slate-200',
      tagTextClass: 'text-indigo-600 dark:text-indigo-400',
    },
    {
      role: 'resource_manager',
      label: 'Logistics & Depots',
      desc: 'Manage stockpiles, dispatch tracking, and prevent supply deficits',
      href: '/resources',
      icon: Package,
      tagClass: 'bg-[#85f8c4] text-[#002114] dark:bg-emerald-950/70 dark:text-emerald-200',
      tagTextClass: 'text-[#00825a] dark:text-emerald-400',
    },
    {
      role: 'volunteer_coordinator',
      label: 'Volunteer Ops',
      desc: 'Coordinate field rescue teams, skill matching, and tasks',
      href: '/volunteers',
      icon: HeartHandshake,
      tagClass: 'bg-[#ffb599] text-[#370e00] dark:bg-orange-950/70 dark:text-orange-200',
      tagTextClass: 'text-[#a73a00] dark:text-orange-400',
    },
    {
      role: 'donor_officer',
      label: 'Donors & Transparency',
      desc: 'Track public aid campaigns, funding allocations, and transparency',
      href: '/donors',
      icon: Landmark,
      tagClass: 'bg-[#eaedff] text-[#131b2e] dark:bg-blue-950/70 dark:text-blue-200',
      tagTextClass: 'text-blue-600 dark:text-blue-400',
    },
  ];

  return (
    <div className="bg-[#faf8ff] dark:bg-slate-950 text-[#131b2e] dark:text-slate-100 min-h-screen flex flex-col font-sans antialiased selection:bg-[#fd651e]/20 selection:text-[#b70011]">
      {/* ── Fixed Header ── */}
      <header className="fixed top-0 left-0 w-full z-50 shadow-[0_1px_8px_rgba(0,0,0,0.04)]">
        {/* Top Emergency Warning Bar */}
        <div className="bg-[#b70011] text-white px-4 sm:px-8 py-2 flex items-center justify-between text-xs font-normal">
          <div className="flex items-center gap-2 overflow-hidden">
            <span className="flex h-2 w-2 relative flex-shrink-0">
              <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-white opacity-75"></span>
              <span className="relative inline-flex rounded-full h-2 w-2 bg-white"></span>
            </span>
            <span className="text-[11px] font-bold uppercase tracking-wider bg-[#410002] text-white px-2 py-0.5 rounded flex-shrink-0">
              LEVEL 3 WARNING
            </span>
            <span className="truncate text-xs font-medium">
              Western Province Floods 2026: Kelani River flood spill alert active for Kaduwela, Kolonnawa &amp; Kelaniya.
            </span>
          </div>
          <div className="flex items-center gap-4 flex-shrink-0 ml-4">
            <span className="hidden md:inline text-xs text-white">
              Disaster Hotline: <strong className="text-sm font-bold">117</strong>
            </span>
            <Link
              href="/citizen"
              className="inline-flex items-center gap-1 text-white text-xs font-semibold hover:underline"
            >
              Emergency SOS <ArrowRight className="w-3.5 h-3.5" />
            </Link>
          </div>
        </div>

        {/* Main Navbar */}
        <div className="h-16 bg-white/90 dark:bg-slate-900/90 backdrop-blur-xl px-4 sm:px-8 flex items-center justify-between border-b border-slate-200/60 dark:border-slate-800">
          <div className="flex items-center gap-6 lg:gap-8">
            <Link href="/" className="flex items-center gap-2.5 focus:outline-none">
              <img
                alt="ReliefHub Logo"
                className="h-8 w-auto object-contain"
                src="https://lh3.googleusercontent.com/aida-public/AB6AXuDyO5yOnIBt8cwzpt70SHW7F_C0UIs_twAjjGAKxjf9B6DFkyhHDnKv6S3HhDfdN8olOKR273FW-OVNN1f2yTzmDnmkNNuFetKFgbz4dHJ64bNtzJ_oa89dWeiaMftZH9YuzSGg5nOouh5FLFHFCVYZAu56c6f2x0V6CEkiUWUPvbuq-IC_a_XkWzuz5F195uEKo1L1HporKBv_yLH8W75jBIoCoZSCof0pFa5pTsnC"
                onError={(e) => {
                  (e.target as HTMLImageElement).style.display = 'none';
                }}
              />
              <span className="text-xl font-bold tracking-tight text-[#131b2e] dark:text-white font-heading">
                Relief<span className="text-[#b70011]">Hub</span>
              </span>
            </Link>

            <nav className="hidden xl:flex items-center gap-1">
              <Link
                href="/dashboard"
                className="px-3 py-1.5 rounded-lg text-sm font-semibold transition-colors bg-[#e2e7ff] dark:bg-slate-800 text-[#131b2e] dark:text-white"
              >
                Command Center
              </Link>
              <Link
                href="/citizen"
                className="px-3 py-1.5 rounded-lg text-sm font-medium text-slate-600 dark:text-slate-300 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 hover:text-[#131b2e] dark:hover:text-white transition-colors"
              >
                Request Aid
              </Link>
              <Link
                href="/shelters"
                className="px-3 py-1.5 rounded-lg text-sm font-medium text-slate-600 dark:text-slate-300 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 hover:text-[#131b2e] dark:hover:text-white transition-colors"
              >
                Find Shelters
              </Link>
              <Link
                href="/donors"
                className="px-3 py-1.5 rounded-lg text-sm font-medium text-slate-600 dark:text-slate-300 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 hover:text-[#131b2e] dark:hover:text-white transition-colors"
              >
                Donate
              </Link>
              <Link
                href="/ai-governance"
                className="px-3 py-1.5 rounded-lg text-sm font-medium text-slate-600 dark:text-slate-300 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 hover:text-[#131b2e] dark:hover:text-white transition-colors"
              >
                AI Ethics &amp; Governance
              </Link>
            </nav>
          </div>

          <div className="flex items-center gap-2.5 sm:gap-3">
            <Link
              href="/login"
              className="hidden sm:inline-flex items-center px-3.5 py-1.5 rounded-lg text-sm font-semibold text-[#131b2e] dark:text-slate-200 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 transition-colors"
            >
              Sign In
            </Link>
            <Link
              href="/citizen"
              className="inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg bg-[#dc2626] text-white text-sm font-semibold hover:bg-[#b70011] transition-all shadow-[0_1px_8px_rgba(0,0,0,0.04)] active:scale-95"
            >
              <AlertTriangle className="w-4 h-4" />
              <span>Emergency Request</span>
            </Link>
            <Link
              href="/login"
              className="w-8 h-8 rounded-full bg-[#b70011] text-white flex items-center justify-center flex-shrink-0 hover:opacity-90 transition-opacity"
              title="Sign in / Profile"
            >
              <User className="w-4 h-4" />
            </Link>
          </div>
        </div>
      </header>

      {/* ── Main Content Area (padding-top accounts for fixed navbar) ── */}
      <main className="w-full pt-28 bg-[#f8fafc] dark:bg-slate-950 min-h-screen">
        <div className="flex flex-col w-full">
          {/* ── Top Level Status Beacon Ribbon ── */}
          <section className="w-full bg-[#e2e7ff]/60 dark:bg-slate-900/60 backdrop-blur-md py-2 px-4 sm:px-8 border-b border-slate-200 dark:border-slate-800">
            <div className="max-w-[1360px] mx-auto flex flex-wrap items-center justify-between gap-2 text-xs text-slate-600 dark:text-slate-300">
              <div className="flex items-center gap-2 flex-wrap">
                <span className="inline-flex items-center gap-1.5 px-2.5 py-1 rounded-full bg-[#dae2fd] dark:bg-slate-800 text-[#131b2e] dark:text-slate-100 text-[11px] font-bold uppercase tracking-wider">
                  <span className="w-2 h-2 rounded-full bg-[#b70011] animate-ping"></span>
                  Telemetry Live
                </span>
                <span className="font-semibold text-[#131b2e] dark:text-slate-100">
                  Kelani River Basin Telemetry:
                </span>
                <span className="text-[#dc2626] font-semibold">
                  Nagalgam Street Spill +2.84m (Critical Overflow)
                </span>
                <span className="hidden lg:inline text-slate-400">•</span>
                <span className="hidden lg:inline text-slate-600 dark:text-slate-400">
                  DMC Ops Node Sri Lanka active across 14 DS Divisions
                </span>
              </div>
              <div className="flex items-center gap-4 ml-auto">
                <span className="text-[#006646] dark:text-emerald-400 font-medium flex items-center gap-1">
                  <CheckCircle2 className="w-4 h-4 text-[#006646] dark:text-emerald-400" />
                  99.98% System Uptime
                </span>
                <span className="text-slate-600 dark:text-slate-400">
                  Sync:{' '}
                  <span className="font-semibold text-[#131b2e] dark:text-slate-100">
                    {liveTime || '14:02:18 GMT+5:30'}
                  </span>
                </span>
              </div>
            </div>
          </section>

          {/* ── Hero Section (Asymmetric Split: 7 Cols / 5 Cols) ── */}
          <section className="w-full px-4 sm:px-8 pt-8 pb-12">
            <div className="max-w-[1360px] mx-auto grid grid-cols-1 xl:grid-cols-12 gap-8 items-start">
              {/* Left Column (Content & Triage Ingestion Trigger) */}
              <div className="xl:col-span-7 flex flex-col justify-center space-y-6">
                {/* Live AI Badge */}
                <div className="inline-flex items-center gap-2 px-3 py-1.5 rounded-full bg-[#ffdbce] text-[#370e00] dark:bg-amber-950/80 dark:text-amber-200 text-xs font-semibold self-start shadow-xs hover:shadow transition-shadow">
                  <Sparkles className="w-4 h-4 text-[#ea580c] fill-[#ea580c]" />
                  <span>AI-Assisted Humanitarian Crisis Management &amp; Triage</span>
                  <span className="w-1.5 h-1.5 rounded-full bg-[#ea580c] animate-pulse"></span>
                </div>

                {/* Headline */}
                <div className="space-y-2">
                  <h1 className="text-4xl sm:text-5xl lg:text-[56px] lg:leading-[64px] font-extrabold text-[#131b2e] dark:text-white tracking-tight font-heading">
                    Coordinating Relief.<br />
                    <span className="text-transparent bg-clip-text bg-gradient-to-r from-[#b70011] via-[#ea580c] to-[#fd651e]">
                      Saving Lives
                    </span>{' '}
                    in Real-Time.
                  </h1>
                  <p className="text-base sm:text-lg text-slate-600 dark:text-slate-300 max-w-2xl pt-1 leading-relaxed">
                    ReliefHub connects affected citizens, emergency coordinators, ground volunteers, and aid depots during natural disasters. Intelligent automated triage prioritizes critical requests in seconds.
                  </p>
                </div>

                {/* Primary Emergency CTAs */}
                <div className="flex flex-col sm:flex-row items-stretch sm:items-center gap-3 pt-1">
                  <Link
                    href="/citizen"
                    className="inline-flex items-center justify-center gap-2 px-6 py-3.5 rounded-xl bg-gradient-to-r from-[#dc2626] to-[#ea580c] text-white font-semibold text-base hover:brightness-110 shadow-lg shadow-red-600/20 active:scale-95 transition-all"
                  >
                    <Flame className="w-5 h-5 fill-white text-white" />
                    <span>Request Emergency Aid</span>
                  </Link>
                  <Link
                    href="/dashboard"
                    className="inline-flex items-center justify-center gap-2 px-6 py-3.5 rounded-xl bg-[#eaedff] dark:bg-slate-800 text-[#131b2e] dark:text-white font-semibold text-base hover:bg-[#e2e7ff] dark:hover:bg-slate-700 transition-colors"
                  >
                    <span>Open Command Center</span>
                    <ArrowRight className="w-4 h-4" />
                  </Link>
                </div>

                {/* Quick Incident Track Widget */}
                <div className="p-4 rounded-xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-md max-w-xl space-y-2">
                  <label
                    htmlFor="tracking-input"
                    className="text-xs text-slate-600 dark:text-slate-400 flex items-center justify-between"
                  >
                    <span className="flex items-center gap-1.5 font-semibold text-slate-800 dark:text-slate-200">
                      <Radio className="w-4 h-4 text-[#b70011]" />
                      Live Incident &amp; Request Tracking
                    </span>
                    <span className="text-[#0284c7] text-[11px] font-bold uppercase tracking-wider">
                      Instant Query
                    </span>
                  </label>

                  <form onSubmit={handleTrackSubmit} className="flex items-center gap-2">
                    <div className="relative flex-1">
                      <Search className="w-4 h-4 absolute left-3 top-1/2 -translate-y-1/2 text-slate-400 pointer-events-none" />
                      <input
                        id="tracking-input"
                        type="text"
                        value={trackInput}
                        onChange={(e) => setTrackInput(e.target.value)}
                        placeholder="e.g. REQ-0001 or National ID / Phone..."
                        className="w-full pl-9 pr-3 py-2 rounded-lg bg-[#f8fafc] dark:bg-slate-800 text-[#131b2e] dark:text-slate-100 placeholder:text-slate-400 text-xs focus:outline-none focus:bg-[#f2f3ff] dark:focus:bg-slate-750 border border-slate-200 dark:border-slate-700 transition-all"
                      />
                    </div>
                    <button
                      type="submit"
                      className="px-4 py-2 rounded-lg bg-[#0f172a] hover:bg-[#1e293b] text-white text-xs font-semibold active:scale-95 transition-all flex items-center gap-1 flex-shrink-0"
                    >
                      <span>Track Status</span>
                      <ChevronRight className="w-3.5 h-3.5" />
                    </button>
                  </form>

                  {/* Tracking Feedback State */}
                  {trackedData && (
                    <div className="pt-2 text-xs font-medium text-[#006646] dark:text-emerald-400 flex items-center justify-between gap-2 border-t border-slate-100 dark:border-slate-800">
                      <div className="flex items-center gap-1.5">
                        <CheckCircle2 className="w-4 h-4 text-emerald-600 shrink-0" />
                        <span>
                          {trackedData.id}: <strong>{trackedData.unit}</strong> assigned. Estimated reach:{' '}
                          {trackedData.eta}.
                        </span>
                      </div>
                      <Link
                        href={`/citizen?track=${encodeURIComponent(trackedData.id)}`}
                        className="text-xs font-bold text-[#b70011] hover:underline flex items-center gap-0.5 shrink-0"
                      >
                        View Full SOS <ExternalLink className="w-3 h-3" />
                      </Link>
                    </div>
                  )}
                </div>

                {/* Rapid Access Micro-Bar */}
                <div className="flex flex-wrap items-center gap-6 pt-1 text-slate-600 dark:text-slate-400 text-xs">
                  <div className="flex items-center gap-1.5">
                    <ShieldCheck className="w-4 h-4 text-[#059669]" />
                    <span>Government Verified</span>
                  </div>
                  <div className="flex items-center gap-1.5">
                    <Lock className="w-4 h-4 text-[#0284c7]" />
                    <span>Encrypted Triage Data</span>
                  </div>
                  <div className="flex items-center gap-1.5">
                    <Languages className="w-4 h-4 text-[#a73a00]" />
                    <span>Sinhala / Tamil / English</span>
                  </div>
                </div>
              </div>

              {/* Right Column: Live Operational Status Command Card */}
              <div className="xl:col-span-5 flex flex-col">
                <div className="rounded-2xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-xl p-6 space-y-4 relative overflow-hidden">
                  {/* Tactical Top Ribbon */}
                  <div className="flex items-center justify-between pb-2 border-b border-slate-100 dark:border-slate-800">
                    <div className="flex items-center gap-2">
                      <span className="relative flex h-3 w-3">
                        <span className="animate-ping absolute inline-flex h-full w-full rounded-full bg-[#059669] opacity-75"></span>
                        <span className="relative inline-flex rounded-full h-3 w-3 bg-[#059669]"></span>
                      </span>
                      <h2 className="text-base font-bold text-[#131b2e] dark:text-white font-heading">
                        Live Operational Status
                      </h2>
                    </div>
                    <span className="px-2 py-0.5 rounded-md bg-[#ffdad6] text-[#93000a] text-[11px] font-bold uppercase tracking-wider">
                      Active Incident: WP-FL-26
                    </span>
                  </div>

                  {/* 2x2 Operational Telemetry Bento Matrix */}
                  <div className="grid grid-cols-2 gap-3 sm:gap-4">
                    {/* Metric 1: Assistance Ingested */}
                    <div className="p-3.5 rounded-xl bg-[#f8fafc] dark:bg-slate-800/60 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 transition-colors space-y-1 border border-slate-100 dark:border-slate-800">
                      <div className="flex items-center justify-between text-slate-500 dark:text-slate-400">
                        <span className="text-xs font-medium">Assistance Ingested</span>
                        <Users className="w-4 h-4 text-[#fd651e]" />
                      </div>
                      <div className="text-2xl sm:text-3xl font-extrabold text-[#131b2e] dark:text-white">
                        1,420
                      </div>
                      <div className="inline-flex items-center gap-1 text-[11px] text-[#006646] dark:text-emerald-400 font-semibold">
                        <span>↑ 42 in past hour</span>
                      </div>
                    </div>

                    {/* Metric 2: Triage Latency */}
                    <div className="p-3.5 rounded-xl bg-[#f8fafc] dark:bg-slate-800/60 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 transition-colors space-y-1 border border-slate-100 dark:border-slate-800">
                      <div className="flex items-center justify-between text-slate-500 dark:text-slate-400">
                        <span className="text-xs font-medium">Triage Latency</span>
                        <Zap className="w-4 h-4 text-[#0284c7]" />
                      </div>
                      <div className="text-2xl sm:text-3xl font-extrabold text-[#131b2e] dark:text-white">
                        1.8s
                      </div>
                      <div className="inline-flex items-center gap-1 text-[11px] text-[#0284c7] font-medium">
                        <Sparkles className="w-3 h-3" />
                        <span>AI Automated Classification</span>
                      </div>
                    </div>

                    {/* Metric 3: Shelters Active */}
                    <div className="p-3.5 rounded-xl bg-[#f8fafc] dark:bg-slate-800/60 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 transition-colors space-y-1 border border-slate-100 dark:border-slate-800">
                      <div className="flex items-center justify-between text-slate-500 dark:text-slate-400">
                        <span className="text-xs font-medium">Shelters Active</span>
                        <Home className="w-4 h-4 text-[#006646] dark:text-emerald-400" />
                      </div>
                      <div className="text-2xl sm:text-3xl font-extrabold text-[#131b2e] dark:text-white">
                        12
                      </div>
                      <div className="space-y-1">
                        <div className="flex items-center justify-between text-[11px] text-[#ea580c] font-semibold">
                          <span>78% Avg Occupancy</span>
                          <span className="text-slate-500 text-[10px]">4,820 / 6,200</span>
                        </div>
                        <div className="w-full h-1.5 rounded-full bg-[#e2e7ff] dark:bg-slate-700 overflow-hidden">
                          <div className="h-full bg-[#ea580c] rounded-full" style={{ width: '78%' }}></div>
                        </div>
                      </div>
                    </div>

                    {/* Metric 4: Aid Delivered */}
                    <div className="p-3.5 rounded-xl bg-[#f8fafc] dark:bg-slate-800/60 hover:bg-[#f2f3ff] dark:hover:bg-slate-800 transition-colors space-y-1 border border-slate-100 dark:border-slate-800">
                      <div className="flex items-center justify-between text-slate-500 dark:text-slate-400">
                        <span className="text-xs font-medium">Aid Delivered</span>
                        <CheckCircle2 className="w-4 h-4 text-[#059669]" />
                      </div>
                      <div className="text-2xl sm:text-3xl font-extrabold text-[#131b2e] dark:text-white">
                        84%
                      </div>
                      <div className="inline-flex items-center gap-1 text-[11px] text-[#006646] dark:text-emerald-400 font-semibold">
                        <Check className="w-3.5 h-3.5" />
                        <span>Critical cases fulfilled</span>
                      </div>
                    </div>
                  </div>

                  {/* Live Ingestion Sparkline Telemetry Simulation */}
                  <div className="p-3 rounded-xl bg-[#f2f3ff] dark:bg-slate-800/80 flex items-center justify-between gap-4 border border-slate-200/50 dark:border-slate-700">
                    <div className="space-y-0.5">
                      <span className="text-[11px] font-bold uppercase tracking-wider text-slate-500 dark:text-slate-400">
                        SOS Ingestion Flux
                      </span>
                      <span className="text-xs font-semibold text-[#131b2e] dark:text-slate-100 block">
                        +18 Critical Triaged (Last 15m)
                      </span>
                    </div>

                    {/* Inline Mini Wave Chart */}
                    <svg
                      className="h-9 w-32 text-[#b70011] shrink-0"
                      fill="none"
                      viewBox="0 0 120 30"
                      xmlns="http://www.w3.org/2000/svg"
                    >
                      <path
                        d="M0 25C15 25 18 12 30 14C42 16 48 2 60 4C72 6 78 22 90 18C102 14 108 5 120 7"
                        stroke="currentColor"
                        strokeLinecap="round"
                        strokeWidth="2.5"
                      />
                      <path
                        d="M0 25C15 25 18 12 30 14C42 16 48 2 60 4C72 6 78 22 90 18C102 14 108 5 120 7V30H0V25Z"
                        fill="currentColor"
                        fillOpacity="0.12"
                      />
                    </svg>
                  </div>

                  {/* Disaster Management Quick Dial Call Center */}
                  <div className="p-3.5 rounded-xl bg-[#ffdad6]/40 dark:bg-red-950/30 border border-red-200/60 dark:border-red-900/40 flex items-center justify-between gap-2">
                    <div className="flex items-center gap-3">
                      <div className="w-10 h-10 rounded-full bg-[#dc2626] text-white flex items-center justify-center flex-shrink-0 shadow-sm">
                        <Phone className="w-5 h-5" />
                      </div>
                      <div>
                        <h3 className="text-xs font-bold text-[#131b2e] dark:text-white">
                          Disaster Management Call Center
                        </h3>
                        <p className="text-[11px] text-slate-600 dark:text-slate-400">
                          24/7 Sinhala, Tamil &amp; English Helpline
                        </p>
                      </div>
                    </div>
                    <a
                      className="inline-flex items-center gap-1.5 px-3.5 py-1.5 rounded-lg bg-[#dc2626] hover:bg-[#b70011] text-white text-xs font-bold active:scale-95 transition-all shadow-md shrink-0"
                      href="tel:117"
                    >
                      <Phone className="w-3.5 h-3.5" />
                      <span>Dial 117</span>
                    </a>
                  </div>
                </div>
              </div>
            </div>
          </section>

          {/* ── Live Flood Inundation & Safe High Ground Banner ── */}
          <section className="w-full px-4 sm:px-8 py-6">
            <div className="max-w-[1360px] mx-auto rounded-2xl bg-[#0f172a] text-white p-6 sm:p-10 relative overflow-hidden shadow-2xl border border-slate-800">
              <div className="absolute -right-20 -bottom-20 w-96 h-96 rounded-full bg-[#b70011]/20 blur-3xl pointer-events-none"></div>

              <div className="relative z-10 grid grid-cols-1 lg:grid-cols-12 gap-8 items-center">
                <div className="lg:col-span-6 space-y-4">
                  <div className="inline-flex items-center gap-2 px-2.5 py-1 rounded-full bg-[#1e293b] text-[#fd651e] text-[11px] font-bold uppercase tracking-wider">
                    <span className="w-2 h-2 rounded-full bg-[#fd651e] animate-pulse"></span>
                    Real-Time Basin Simulation
                  </div>

                  <h2 className="text-2xl sm:text-3xl lg:text-4xl font-bold text-white tracking-tight font-heading">
                    Live Crisis Response Map &amp; Flood Inundation Monitor
                  </h2>

                  <p className="text-sm sm:text-base text-slate-300 leading-relaxed">
                    Multi-spectral hydrological sensors and satellite feeds tracking Kelani Ganga surge rates in Kaduwela, Wellampitiya, Kolonnawa, and Biyagama. Critical rescue boats and high-ground muster points are geolocated in real time.
                  </p>

                  <div className="flex flex-wrap items-center gap-4 pt-1">
                    <div className="flex items-center gap-2 text-xs text-slate-300">
                      <span className="w-3 h-3 rounded-full bg-[#dc2626]"></span>
                      <span>Severe Inundation (&gt;1.5m)</span>
                    </div>
                    <div className="flex items-center gap-2 text-xs text-slate-300">
                      <span className="w-3 h-3 rounded-full bg-[#ea580c]"></span>
                      <span>Surface Overflow</span>
                    </div>
                    <div className="flex items-center gap-2 text-xs text-slate-300">
                      <span className="w-3 h-3 rounded-full bg-[#059669]"></span>
                      <span>Safe Evacuation Route</span>
                    </div>
                  </div>

                  <div className="pt-2">
                    <Link
                      href="/dashboard"
                      className="inline-flex items-center gap-2 px-5 py-2.5 rounded-lg bg-white text-[#0f172a] hover:bg-[#eaedff] text-sm font-semibold transition-all shadow-md active:scale-95"
                    >
                      <span>Launch Interactive Hydrology Map</span>
                      <Map className="w-4 h-4" />
                    </Link>
                  </div>
                </div>

                <div className="lg:col-span-6">
                  <div className="relative rounded-xl overflow-hidden shadow-2xl bg-[#1e293b] border border-slate-700/60">
                    {/* Simulated Map Display */}
                    <div
                      className="w-full h-80 bg-cover bg-center rounded-xl relative"
                      data-location="Kelaniya, Sri Lanka"
                      style={{
                        backgroundImage: `url('https://lh3.googleusercontent.com/aida-public/AB6AXuDRa9PHTOcHVuI-am3OIuiw7KlaMVQbdOyMkP8wsV9zKSknyNb7IlDpWyPfjskpDxGMX3fWQGsITYZisQCjVi8YCHRKqqnIaGYsiib4WogfhBk_EBE9pBRakSAK5CsiorfuExjD86MmjwgVsX1Dvg37UQzh3bGz-9n4cwb3nhEEPno8iOdNTqr6b1-ov7H2khXiUFiQd6S2yHGmwG_AFs6r9eLUXikOjilgOODAyAf3')`,
                      }}
                    >
                      <div className="absolute inset-0 bg-gradient-to-t from-[#0f172a] via-[#0f172a]/40 to-transparent"></div>

                      {/* Floating Map Telemetry Pins */}
                      <div className="absolute top-6 left-6 bg-[#0f172a]/95 backdrop-blur-md px-3 py-2 rounded-lg shadow-xl flex items-center gap-2.5 border border-slate-700">
                        <AlertTriangle className="w-4 h-4 text-[#dc2626] animate-bounce shrink-0" />
                        <div>
                          <div className="text-xs font-bold text-white">Sedawatta Bridge</div>
                          <div className="text-[10px] font-bold text-[#fd651e]">
                            Water Level: 9.12m (+0.4m/hr)
                          </div>
                        </div>
                      </div>

                      <div className="absolute bottom-6 left-6 bg-[#0f172a]/95 backdrop-blur-md px-3 py-2 rounded-lg shadow-xl flex items-center gap-2.5 border border-slate-700">
                        <Anchor className="w-4 h-4 text-[#85f8c4] shrink-0" />
                        <div>
                          <div className="text-xs font-bold text-white">Navy Rescue Squadron 04</div>
                          <div className="text-[10px] font-bold text-[#059669]">
                            14 Citizens Evacuated
                          </div>
                        </div>
                      </div>

                      <div className="absolute top-1/2 right-6 -translate-y-1/2 bg-[#0f172a]/95 backdrop-blur-md px-3 py-2 rounded-lg shadow-xl flex items-center gap-2.5 border border-slate-700">
                        <Home className="w-4 h-4 text-[#fd651e] shrink-0" />
                        <div>
                          <div className="text-xs font-bold text-white">Kelaniya Raja Maha Viharaya</div>
                          <div className="text-[10px] text-slate-300">
                            Capacity: 412/600 Available
                          </div>
                        </div>
                      </div>
                    </div>
                  </div>
                </div>
              </div>
            </div>
          </section>

          {/* ── Interactive Role-Based Portals Section ── */}
          <section className="w-full px-4 sm:px-8 py-12 sm:py-16">
            <div className="max-w-[1360px] mx-auto space-y-8">
              {/* Section Header */}
              <div className="text-center max-w-2xl mx-auto space-y-2">
                <span className="text-[11px] font-bold uppercase tracking-widest text-[#b70011] block">
                  Role-Based Triage &amp; Command
                </span>
                <h2 className="text-2xl sm:text-3xl lg:text-4xl font-bold text-[#131b2e] dark:text-white tracking-tight font-heading">
                  Explore ReliefHub by User Role
                </h2>
                <p className="text-sm text-slate-600 dark:text-slate-400">
                  Switch between personas or click any role below to launch right into that specialized interface.
                </p>
              </div>

              {/* 3x2 Operational Cards Grid */}
              <div className="grid grid-cols-1 md:grid-cols-2 lg:grid-cols-3 gap-5">
                {quickRoles.map((roleItem) => {
                  const RoleIcon = roleItem.icon;
                  return (
                    <div
                      key={roleItem.role}
                      onClick={() => handleRoleSelect(roleItem.role, roleItem.href)}
                      className="group cursor-pointer flex flex-col justify-between p-5 rounded-2xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm hover:shadow-xl hover:-translate-y-1 transition-all duration-200"
                    >
                      <div className="space-y-3">
                        <div className="flex items-center justify-between">
                          <span
                            className={`inline-flex items-center gap-1.5 px-3 py-1 rounded-full text-xs font-bold ${roleItem.tagClass}`}
                          >
                            <RoleIcon className="w-3.5 h-3.5" />
                            {roleItem.label}
                          </span>
                          <ChevronRight className="w-4 h-4 text-slate-400 group-hover:translate-x-1 group-hover:text-[#b70011] transition-transform" />
                        </div>
                        <p className="text-xs sm:text-sm text-slate-600 dark:text-slate-400 leading-relaxed">
                          {roleItem.desc}
                        </p>
                      </div>

                      <div className="pt-4 flex items-center text-xs font-semibold text-[#b70011] dark:text-red-400 group-hover:underline">
                        <span>Open {roleItem.label} Screen</span>
                        <ArrowRight className="w-3.5 h-3.5 ml-1" />
                      </div>
                    </div>
                  );
                })}
              </div>
            </div>
          </section>

          {/* ── Technical Section: How Automated AI Triage Works ── */}
          <section className="w-full px-4 sm:px-8 py-12 bg-[#f2f3ff]/60 dark:bg-slate-900/40 border-y border-slate-200/60 dark:border-slate-800">
            <div className="max-w-[1360px] mx-auto space-y-8">
              <div className="flex flex-col md:flex-row md:items-end justify-between gap-4">
                <div>
                  <span className="text-[11px] font-bold uppercase tracking-widest text-[#a73a00] dark:text-orange-400 block">
                    System Intelligence
                  </span>
                  <h2 className="text-2xl sm:text-3xl font-bold text-[#131b2e] dark:text-white tracking-tight font-heading">
                    How Automated AI Triage Works
                  </h2>
                </div>
                <p className="text-xs sm:text-sm text-slate-600 dark:text-slate-400 max-w-md">
                  Sub-second emergency request routing built with strict human-in-the-loop oversight to save crucial minutes during flash flood surges.
                </p>
              </div>

              <div className="grid grid-cols-1 md:grid-cols-3 gap-6">
                {/* Step 1 */}
                <div className="p-6 rounded-2xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm space-y-3 relative">
                  <div className="w-12 h-12 rounded-xl bg-[#ffdad6] text-[#93000a] dark:bg-red-950/60 dark:text-red-300 flex items-center justify-center text-lg font-bold">
                    01
                  </div>
                  <h3 className="text-base font-bold text-[#131b2e] dark:text-white font-heading">
                    Omni-Channel Ingestion &amp; Geocoding
                  </h3>
                  <p className="text-xs text-slate-600 dark:text-slate-400 leading-relaxed">
                    Citizens submit SOS requests via web, SMS, WhatsApp, or hotline call center. High-precision GPS or Sinhala/Tamil landmark geocoding anchors coordinates.
                  </p>
                  <div className="pt-1 flex items-center gap-1.5 text-slate-500 dark:text-slate-400 text-xs font-medium">
                    <Check className="w-3.5 h-3.5 text-[#006646]" />
                    <span>SMS + WhatsApp Fallback</span>
                  </div>
                </div>

                {/* Step 2 */}
                <div className="p-6 rounded-2xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm space-y-3 relative">
                  <div className="w-12 h-12 rounded-xl bg-[#ffdbce] text-[#370e00] dark:bg-amber-950/60 dark:text-amber-300 flex items-center justify-center text-lg font-bold">
                    02
                  </div>
                  <h3 className="text-base font-bold text-[#131b2e] dark:text-white font-heading">
                    NLP &amp; Priority Scoring (P0 - P3)
                  </h3>
                  <p className="text-xs text-slate-600 dark:text-slate-400 leading-relaxed">
                    Multilingual models scan for life threats (infants, elderly, rising water, insulin dependency) assigning automated priority scores in under 1.8 seconds.
                  </p>
                  <div className="pt-1 flex items-center gap-1.5 text-slate-500 dark:text-slate-400 text-xs font-medium">
                    <Check className="w-3.5 h-3.5 text-[#006646]" />
                    <span>Sinhala &amp; Tamil Language Native</span>
                  </div>
                </div>

                {/* Step 3 */}
                <div className="p-6 rounded-2xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm space-y-3 relative">
                  <div className="w-12 h-12 rounded-xl bg-[#85f8c4] text-[#002114] dark:bg-emerald-950/60 dark:text-emerald-300 flex items-center justify-center text-lg font-bold">
                    03
                  </div>
                  <h3 className="text-base font-bold text-[#131b2e] dark:text-white font-heading">
                    Automated Unit Dispatch &amp; Depot Match
                  </h3>
                  <p className="text-xs text-slate-600 dark:text-slate-400 leading-relaxed">
                    Emergency orders route instantly to the nearest armed forces rescue boat or local volunteer hub with turn-by-turn flood-safe transit pathways.
                  </p>
                  <div className="pt-1 flex items-center gap-1.5 text-slate-500 dark:text-slate-400 text-xs font-medium">
                    <Check className="w-3.5 h-3.5 text-[#006646]" />
                    <span>Zero Dead-Zone Dispatch</span>
                  </div>
                </div>
              </div>
            </div>
          </section>

          {/* ── Verified Humanitarian Network Partners ── */}
          <section className="w-full px-4 sm:px-8 py-12">
            <div className="max-w-[1360px] mx-auto text-center space-y-6">
              <span className="text-[11px] font-bold uppercase tracking-widest text-slate-500 dark:text-slate-400 block">
                Coordinating in Association with National Disaster Responders
              </span>

              <div className="grid grid-cols-2 md:grid-cols-4 gap-4 items-center justify-center">
                <div className="p-4 rounded-xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm flex items-center justify-center gap-2.5">
                  <Shield className="w-6 h-6 text-[#b70011] shrink-0" />
                  <span className="text-xs font-bold text-[#131b2e] dark:text-white">
                    Disaster Management Centre
                  </span>
                </div>

                <div className="p-4 rounded-xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm flex items-center justify-center gap-2.5">
                  <Stethoscope className="w-6 h-6 text-[#dc2626] shrink-0" />
                  <span className="text-xs font-bold text-[#131b2e] dark:text-white">
                    Sri Lanka Red Cross
                  </span>
                </div>

                <div className="p-4 rounded-xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm flex items-center justify-center gap-2.5">
                  <Anchor className="w-6 h-6 text-[#a73a00] shrink-0" />
                  <span className="text-xs font-bold text-[#131b2e] dark:text-white">
                    Tri-Forces Flood Wing
                  </span>
                </div>

                <div className="p-4 rounded-xl bg-white dark:bg-slate-900 border border-slate-200/80 dark:border-slate-800 shadow-sm flex items-center justify-center gap-2.5">
                  <Users className="w-6 h-6 text-[#006646] dark:text-emerald-400 shrink-0" />
                  <span className="text-xs font-bold text-[#131b2e] dark:text-white">
                    Community Responders
                  </span>
                </div>
              </div>
            </div>
          </section>
        </div>
      </main>

      {/* ── Enhanced Operational Footer ── */}
      <footer className="w-full bg-[#0f172a] text-white pt-12 pb-8 border-t border-slate-800">
        <div className="max-w-[1360px] mx-auto px-4 sm:px-8">
          <div className="grid grid-cols-1 md:grid-cols-4 gap-8 pb-10 border-b border-slate-800">
            {/* Column 1: Brand & Mission */}
            <div className="space-y-3 md:col-span-1">
              <div className="flex items-center gap-2">
                <span className="text-xl font-bold tracking-tight text-white font-heading">
                  Relief<span className="text-[#fd651e]">Hub</span>
                </span>
              </div>
              <p className="text-xs text-slate-300 leading-relaxed">
                Rapid-response humanitarian coordination system facilitating real-time telemetry, victim triage, and resource mobilization during natural disasters.
              </p>
              <div className="flex items-center gap-2 pt-1">
                <span className="inline-block w-2.5 h-2.5 rounded-full bg-[#059669] animate-pulse"></span>
                <span className="text-xs font-medium text-white">
                  National Ops Room: Sri Lanka Active
                </span>
              </div>
            </div>

            {/* Column 2: Emergency Response */}
            <div className="space-y-2">
              <span className="text-[11px] font-bold uppercase tracking-wider text-slate-400 block">
                Emergency Response
              </span>
              <ul className="space-y-1.5 text-xs text-slate-300">
                <li className="flex items-center gap-1.5 text-[#fd651e] font-semibold">
                  <Phone className="w-3.5 h-3.5" /> Hotline 117 (24/7)
                </li>
                <li>
                  <Link href="/citizen" className="hover:text-white hover:underline transition-colors">
                    SOS Triage Submission
                  </Link>
                </li>
                <li>
                  <Link href="/shelters" className="hover:text-white hover:underline transition-colors">
                    Live Evacuation Zones
                  </Link>
                </li>
                <li>
                  <Link href="/dashboard" className="hover:text-white hover:underline transition-colors">
                    Flood Inundation Feeds
                  </Link>
                </li>
              </ul>
            </div>

            {/* Column 3: System & Verification */}
            <div className="space-y-2">
              <span className="text-[11px] font-bold uppercase tracking-wider text-slate-400 block">
                System &amp; Verification
              </span>
              <ul className="space-y-1.5 text-xs text-slate-300">
                <li>
                  <Link href="/ai-governance" className="hover:text-white hover:underline transition-colors">
                    AI Ethics &amp; Governance
                  </Link>
                </li>
                <li>
                  <Link href="/admin" className="hover:text-white hover:underline transition-colors">
                    System Health
                  </Link>
                </li>
                <li>
                  <Link href="/analytics" className="hover:text-white hover:underline transition-colors">
                    API Status &amp; Telemetry
                  </Link>
                </li>
                <li>
                  <Link href="/partners" className="hover:text-white hover:underline transition-colors">
                    Open Data Repository
                  </Link>
                </li>
              </ul>
            </div>

            {/* Column 4: Verification Hotline Card */}
            <div className="space-y-2">
              <span className="text-[11px] font-bold uppercase tracking-wider text-slate-400 block">
                Verification Hotline
              </span>
              <div className="p-4 rounded-xl bg-[#1e293b] border border-slate-700/60 space-y-1.5">
                <span className="text-xs text-slate-400 block">Disaster Management Center</span>
                <div className="text-lg font-bold text-white font-mono">+94 11 213 6136</div>
                <span className="text-xs text-slate-300 block">Toll-Free Emergency Dispatch: 117</span>
              </div>
            </div>
          </div>

          {/* Bottom Copyright & Legal Links */}
          <div className="pt-6 flex flex-col sm:flex-row items-center justify-between gap-3 text-xs text-slate-400">
            <p>© 2026 ReliefHub Humanitarian Platform. Open-source crisis management system.</p>
            <div className="flex items-center gap-4">
              <Link href="/ai-governance" className="hover:text-white hover:underline">
                Privacy &amp; Data Ethics
              </Link>
              <Link href="/ai-governance" className="hover:text-white hover:underline">
                Terms of Incident Reporting
              </Link>
            </div>
          </div>
        </div>
      </footer>
    </div>
  );
}
