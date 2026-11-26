'use client';

import { useState } from 'react';
import Link from 'next/link';
import { useRouter } from 'next/navigation';
import { useAuth } from '@/lib/auth';
import { registerVolunteer } from '@/lib/api/volunteers';
import {
  Lock, Mail, User, Phone, MapPin, ArrowRight, CheckCircle2,
  HeartHandshake, Users, Loader2
} from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { toast } from 'sonner';

export default function RegisterPage() {
  const router = useRouter();
  const { signIn } = useAuth();
  const [accountType, setAccountType] = useState<'citizen' | 'volunteer'>('citizen');
  const [name, setName] = useState('');
  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [phone, setPhone] = useState('');
  const [district, setDistrict] = useState('Colombo');
  const [isSubmitting, setIsSubmitting] = useState(false);

  const handleRegister = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!name.trim() || !email.trim() || !password) {
      toast.error('Please enter your name, email and a secure password');
      return;
    }
    if (password.length < 6) {
      toast.error('Password must be at least 6 characters');
      return;
    }

    setIsSubmitting(true);
    try {
      // 1. Register citizen user on backend via BFF proxy
      const registerRes = await fetch('/api/proxy/auth/register', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          fullName: name.trim(),
          email: email.trim(),
          password,
        }),
      });

      if (!registerRes.ok) {
        const errorData = await registerRes.json().catch(() => null);
        throw new Error(errorData?.detail || errorData?.title || 'Registration failed');
      }

      // 2. Automatically log in to get session cookies
      await signIn(email.trim(), password);

      // 3. If volunteer selected, create pending volunteer profile
      if (accountType === 'volunteer') {
        try {
          await registerVolunteer({
            phone: phone.trim() || '+94 77 000 0000',
            skills: ['General Relief', 'Community Logistics'],
            availability: [
              { dayOfWeek: 1, startTime: '08:00', endTime: '17:00' },
              { dayOfWeek: 2, startTime: '08:00', endTime: '17:00' },
              { dayOfWeek: 3, startTime: '08:00', endTime: '17:00' },
              { dayOfWeek: 4, startTime: '08:00', endTime: '17:00' },
              { dayOfWeek: 5, startTime: '08:00', endTime: '17:00' },
            ],
            location: {
              lat: 6.9271,
              lng: 79.8612,
              district,
            },
            languages: ['English', 'Sinhala', 'Tamil'],
          });
          toast.success('Registered as Citizen with pending Volunteer profile!');
        } catch {
          toast.info('Account created! Volunteer profile will be activated upon coordinator review.');
        }
      } else {
        toast.success(`Account registered! Welcome to ReliefHub, ${name.split(' ')[0]}.`);
      }

      router.push('/citizen');
    } catch (err: unknown) {
      const msg = err instanceof Error ? err.message : 'Registration failed. Please try again.';
      toast.error(msg);
    } finally {
      setIsSubmitting(false);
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
            onClick={() => setAccountType('citizen')}
            className={`flex items-center justify-center gap-1.5 rounded-xl border p-2.5 text-xs font-semibold transition-all ${
              accountType === 'citizen'
                ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                : 'border-border text-muted-foreground'
            }`}
          >
            <Users className="size-3.5" />
            Citizen
          </button>
          <button
            type="button"
            onClick={() => setAccountType('volunteer')}
            className={`flex items-center justify-center gap-1.5 rounded-xl border p-2.5 text-xs font-semibold transition-all ${
              accountType === 'volunteer'
                ? 'border-[var(--brand-orange)] bg-orange-500/10 text-[var(--brand-orange)]'
                : 'border-border text-muted-foreground'
            }`}
          >
            <HeartHandshake className="size-3.5" />
            Register as Volunteer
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
                required
                disabled={isSubmitting}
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
                required
                disabled={isSubmitting}
                className="pl-9 h-10 text-xs bg-[var(--surface)]"
              />
            </div>
          </div>

          <div>
            <label className="text-xs font-semibold text-foreground">Password *</label>
            <div className="relative mt-1">
              <Lock className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
              <Input
                type="password"
                placeholder="Create a strong password"
                value={password}
                onChange={(e) => setPassword(e.target.value)}
                required
                disabled={isSubmitting}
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
                disabled={isSubmitting}
                className="pl-9 h-10 text-xs bg-[var(--surface)]"
              />
            </div>
          </div>

          <div>
            <label className="text-xs font-semibold text-foreground">Primary District</label>
            <div className="relative mt-1">
              <MapPin className="pointer-events-none absolute left-3 top-1/2 size-4 -translate-y-1/2 text-muted-foreground" />
              <select
                value={district}
                onChange={(e) => setDistrict(e.target.value)}
                disabled={isSubmitting}
                className="h-10 w-full rounded-md border border-border bg-[var(--surface)] pl-9 pr-3 text-xs"
              >
                <option value="Colombo">Colombo</option>
                <option value="Gampaha">Gampaha</option>
                <option value="Kalutara">Kalutara</option>
                <option value="Ratnapura">Ratnapura</option>
                <option value="Kegalle">Kegalle</option>
                <option value="Badulla">Badulla</option>
                <option value="Batticaloa">Batticaloa</option>
              </select>
            </div>
          </div>

          <Button
            type="submit"
            disabled={isSubmitting}
            className="w-full brand-gradient text-white font-semibold h-10 shadow-sm mt-3"
          >
            {isSubmitting ? (
              <>
                <Loader2 className="size-4 mr-2 animate-spin" />
                Registering…
              </>
            ) : (
              <>
                Register & Continue
                <ArrowRight className="size-4 ml-1.5" />
              </>
            )}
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
