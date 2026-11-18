'use client';

import { useState } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useAuth } from '@/lib/auth';
import { UserRole } from '@/types';
import {
  Lock, Mail, User, Phone, MapPin, ArrowRight, CheckCircle2,
  HeartHandshake, Users
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { toast } from 'sonner';

export default function RegisterPage() {
  const router = useRouter();
  const { login } = useAuth();
  const [role, setRole] = useState<UserRole>('citizen');
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [phone, setPhone] = useState('');
  const [district, setDistrict] = useState('Colombo');

  const handleRegister = (e: React.FormEvent) => {
    e.preventDefault();
    if (!name || !email) {
      toast.error('Please enter your name and email');
      return;
    }
    login(role);
    toast.success(`Account registered! Logged in as ${name}.`);
    if (role === 'citizen') {
      router.push('/citizen');
    } else {
      router.push('/dashboard');
    }
  };

  return (
    <div className="min-h-screen flex flex-col justify-center items-center bg-[var(--surface)] p-4 sm:p-6 lg:p-8">
      <div className="w-full max-w-md rounded-2xl border border-border bg-card p-6 sm:p-8 shadow-xl space-y-5">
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
              Create ReliefHub Account
            </h2>
            <p className="text-[11px] text-muted-foreground">Join the Humanitarian Relief Network</p>
          </div>
        </div>

        {/* Role Type Selection */}
        <div className="grid grid-cols-2 gap-2 pt-1">
          <button
            type="button"
            onClick={() => setRole('citizen')}
            className={`flex items-center justify-center gap-1.5 rounded-xl border p-2.5 text-xs font-semibold transition-all ${
              role === 'citizen'
                ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                : 'border-border text-muted-foreground'
            }`}
          >
            <Users className="size-3.5" />
            Citizen
          </button>
          <button
            type="button"
            onClick={() => setRole('volunteer_coordinator')}
            className={`flex items-center justify-center gap-1.5 rounded-xl border p-2.5 text-xs font-semibold transition-all ${
              role === 'volunteer_coordinator'
                ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                : 'border-border text-muted-foreground'
            }`}
          >
            <HeartHandshake className="size-3.5" />
            Volunteer / Responder
          </button>
        </div>

        <form onSubmit={handleRegister} className="space-y-3.5">
          <div>
            <label className="text-xs font-semibold text-foreground">Full Name *</label>
            <div className="relative mt-1">
              <User className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                placeholder="e.g. Priyantha Dissanayake"
                value={name}
                onChange={(e) => setName(e.target.value)}
                className="pl-9 h-10 text-xs bg-[var(--surface)]"
              />
            </div>
          </div>

          <div>
            <label className="text-xs font-semibold text-foreground">Email Address *</label>
            <div className="relative mt-1">
              <Mail className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                type="email"
                placeholder="name@example.com"
                value={email}
                onChange={(e) => setEmail(e.target.value)}
                className="pl-9 h-10 text-xs bg-[var(--surface)]"
              />
            </div>
          </div>

          <div>
            <label className="text-xs font-semibold text-foreground">Mobile Phone</label>
            <div className="relative mt-1">
              <Phone className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                placeholder="+94 77 123 4567"
                value={phone}
                onChange={(e) => setPhone(e.target.value)}
                className="pl-9 h-10 text-xs bg-[var(--surface)]"
              />
            </div>
          </div>

          <div>
            <label className="text-xs font-semibold text-foreground">Primary District</label>
            <select
              value={district}
              onChange={(e) => setDistrict(e.target.value)}
              className="mt-1 h-10 w-full rounded-md border border-border bg-[var(--surface)] px-3 text-xs"
            >
              <option value="Colombo">Colombo</option>
              <option value="Gampaha">Gampaha</option>
              <option value="Kalutara">Kalutara</option>
              <option value="Ratnapura">Ratnapura</option>
              <option value="Kegalle">Kegalle</option>
              <option value="Batticaloa">Batticaloa</option>
            </select>
          </div>

          <Button type="submit" className="w-full brand-gradient text-white font-semibold h-10 shadow-sm mt-3">
            Register & Continue
            <ArrowRight className="size-4 ml-1.5" />
          </Button>
        </form>

        <div className="border-t border-border pt-4 text-center text-xs text-muted-foreground">
          Already registered?{' '}
          <Link href="/login" className="font-semibold text-primary hover:underline">
            Sign In here
          </Link>
        </div>
      </div>
    </div>
  );
}
