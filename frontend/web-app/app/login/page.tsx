'use client';

import { useState } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useAuth, DEMO_USERS } from '@/lib/auth';
import { UserRole } from '@/types';
import {
  Lock, Mail, ArrowRight, ShieldCheck, Flame, UserCheck,
  Building2, Heart, Sparkles, KeyRound
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { toast } from 'sonner';

export default function LoginPage() {
  const router = useRouter();
  const { login } = useAuth();
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');

  const handleCustomLogin = (e: React.FormEvent) => {
    e.preventDefault();
    if (!email) {
      toast.error('Please enter an email address');
      return;
    }
    login('emergency_coordinator');
    toast.success('Signed in successfully!');
    router.push('/dashboard');
  };

  const handleDemoLogin = (role: UserRole) => {
    login(role);
    const user = DEMO_USERS[role];
    toast.success(`Signed in as ${user.name} (${user.role.replace('_', ' ')})`);

    if (role === 'citizen') {
      router.push('/citizen');
    } else if (role === 'donor_officer') {
      router.push('/donors');
    } else {
      router.push('/dashboard');
    }
  };

  const rolePresets: { role: UserRole; title: string; badge: string; desc: string }[] = [
    {
      role: 'emergency_coordinator',
      title: 'Emergency Coordinator',
      badge: 'Command Center',
      desc: 'Full operational control, crisis map, live incident triage queue',
    },
    {
      role: 'citizen',
      title: 'Citizen',
      badge: 'Assistance Portal',
      desc: 'Submit emergency aid requests, track status, find shelters',
    },
    {
      role: 'case_manager',
      title: 'Case Manager',
      badge: 'Case Triage',
      desc: 'Review individual cases, verify evidence, approve AI advice',
    },
    {
      role: 'resource_manager',
      title: 'Logistics Manager',
      badge: 'Stockpile Depots',
      desc: 'Inventory allocations, warehouse quotas, dispatch tracking',
    },
    {
      role: 'volunteer_coordinator',
      title: 'Volunteer Coordinator',
      badge: 'Field Responders',
      desc: 'Field teams, skill matching, emergency mobilization alerts',
    },
    {
      role: 'system_admin',
      title: 'System Admin',
      badge: 'Full Root Access',
      desc: 'Microservice health, user permissions, crisis declarations',
    },
  ];

  return (
    <div className="min-h-screen flex flex-col justify-center items-center bg-[var(--surface)] p-4 sm:p-6 lg:p-8">
      <div className="w-full max-w-4xl grid md:grid-cols-12 gap-8 items-center">
        {/* Left Login Form Card */}
        <div className="md:col-span-5 rounded-2xl border border-border bg-card p-6 sm:p-8 shadow-xl space-y-5">
          <div className="flex items-center gap-3">
            <div className="flex size-10 items-center justify-center rounded-xl bg-white shadow-sm border border-slate-200">
              <img
                src="/brand/Reliefhub_without_bg.png"
                alt="ReliefHub"
                className="h-8 w-auto"
                onError={(e) => {
                  (e.target as HTMLImageElement).style.display = 'none';
                }}
              />
            </div>
            <div>
              <h2 className="font-heading text-lg font-bold text-foreground">
                Relief<span className="text-[var(--brand-orange)]">Hub</span>
              </h2>
              <p className="text-[11px] text-muted-foreground">Crisis Response Sign In</p>
            </div>
          </div>

          <form onSubmit={handleCustomLogin} className="space-y-3.5 pt-2">
            <div>
              <label className="text-xs font-semibold text-foreground">Work Email</label>
              <div className="relative mt-1">
                <Mail className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                <Input
                  type="email"
                  placeholder="name@reliefhub.org"
                  value={email}
                  onChange={(e) => setEmail(e.target.value)}
                  className="pl-9 h-10 text-xs bg-[var(--surface)]"
                />
              </div>
            </div>

            <div>
              <div className="flex items-center justify-between">
                <label className="text-xs font-semibold text-foreground">Password</label>
                <Link href="/forgot-password" className="text-[11px] text-primary hover:underline">
                  Forgot password?
                </Link>
              </div>
              <div className="relative mt-1">
                <Lock className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
                <Input
                  type="password"
                  placeholder="••••••••••••"
                  value={password}
                  onChange={(e) => setPassword(e.target.value)}
                  className="pl-9 h-10 text-xs bg-[var(--surface)]"
                />
              </div>
            </div>

            <Button type="submit" className="w-full brand-gradient text-white font-semibold h-10 shadow-sm mt-2">
              Sign In to Command Center
              <ArrowRight className="size-4 ml-1.5" />
            </Button>
          </form>

          <div className="border-t border-border pt-4 text-center text-xs text-muted-foreground">
            Don't have an account?{' '}
            <Link href="/register" className="font-semibold text-primary hover:underline">
              Register as Citizen or Volunteer
            </Link>
          </div>
        </div>

        {/* Right One-Click Persona Presets */}
        <div className="md:col-span-7 space-y-3">
          <div className="rounded-xl border border-violet-500/20 bg-violet-500/5 p-3.5 mb-2 flex items-center justify-between">
            <div className="flex items-center gap-2">
              <Sparkles className="size-4 text-violet-500" />
              <span className="text-xs font-bold text-violet-900 dark:text-violet-200">
                Instant Interactive Preview Presets
              </span>
            </div>
            <span className="text-[10px] text-muted-foreground">No password required</span>
          </div>

          <p className="text-xs text-muted-foreground">
            Select any operational role below to enter ReliefHub immediately with that role's permissions and view:
          </p>

          <div className="grid sm:grid-cols-2 gap-2.5">
            {rolePresets.map((preset) => (
              <div
                key={preset.role}
                onClick={() => handleDemoLogin(preset.role)}
                className="cursor-pointer rounded-xl border border-border bg-card p-3 shadow-xs hover:border-[var(--brand-orange)] hover:shadow-md transition-all space-y-1 group"
              >
                <div className="flex items-center justify-between">
                  <h4 className="font-bold text-xs text-foreground group-hover:text-[var(--brand-orange)] transition-colors">
                    {preset.title}
                  </h4>
                  <span className="rounded bg-[var(--surface)] px-1.5 py-0.5 text-[9px] font-mono font-bold text-muted-foreground">
                    {preset.badge}
                  </span>
                </div>
                <p className="text-[11px] text-muted-foreground line-clamp-2">
                  {preset.desc}
                </p>
                <span className="inline-block text-[10px] font-semibold text-[var(--brand-orange)] pt-1">
                  Launch as {preset.title} →
                </span>
              </div>
            ))}
          </div>
        </div>
      </div>
    </div>
  );
}
