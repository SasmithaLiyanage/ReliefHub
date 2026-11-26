'use client';

import { useState } from 'react';
import Link from 'next/link';
import { Mail, ArrowLeft, CheckCircle2 } from 'lucide-react';
import { Button } from '@/components/ui/button';
import { Input } from '@/components/ui/input';
import { toast } from 'sonner';

export default function ForgotPasswordPage() {
  const [email, setEmail] = useState('');
  const [sent, setSent] = useState(false);

  const handleSubmit = (e: React.FormEvent) => {
    e.preventDefault();
    if (!email) {
      toast.error('Please enter your email');
      return;
    }
    setSent(true);
    toast.success('Password reset link sent to your email!');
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
              Reset Password
            </h2>
            <p className="text-[11px] text-muted-foreground">ReliefHub Account Recovery</p>
          </div>
        </div>

        {!sent ? (
          <form onSubmit={handleSubmit} className="space-y-4 pt-2">
            <p className="text-xs text-muted-foreground leading-relaxed">
              Enter your registered agency or citizen email address. We will send an emergency verification link to securely reset your credentials.
            </p>

            <div>
              <label className="text-xs font-semibold text-foreground">Email Address</label>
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

            <Button type="submit" className="w-full brand-gradient text-white font-semibold h-10 shadow-sm">
              Send Reset Link
            </Button>
          </form>
        ) : (
          <div className="text-center py-4 space-y-3 animate-in fade-in">
            <div className="inline-flex size-12 items-center justify-center rounded-full bg-emerald-500/10 text-emerald-600">
              <CheckCircle2 className="size-6" />
            </div>
            <h3 className="font-bold text-foreground text-sm">Check Your Inbox</h3>
            <p className="text-xs text-muted-foreground leading-relaxed">
              We have dispatched a reset link to <strong className="text-foreground">{email}</strong>. Please click the link within 15 minutes.
            </p>
          </div>
        )}

        <div className="border-t border-border pt-4 text-center text-xs">
          <Link href="/login" className="inline-flex items-center gap-1.5 font-semibold text-primary hover:underline">
            <ArrowLeft className="size-3.5" />
            Return to Sign In
          </Link>
        </div>
      </div>
    </div>
  );
}
