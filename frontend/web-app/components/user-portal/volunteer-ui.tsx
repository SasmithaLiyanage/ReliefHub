'use client';

// Form pieces shared by volunteer registration (/citizen/volunteer) and the Volunteer Workplace.

import { AlertCircle, Check } from 'lucide-react';
import { cn } from '@/lib/utils';

export const SKILL_PRESETS = [
  'First aid',
  'Search & rescue',
  'Swimming / boat handling',
  'Cooking',
  'Driving',
  'Logistics',
  'Nursing',
  'Counselling',
  'Teaching',
  'Translation',
  'Construction',
  'IT support',
];
export const LANGUAGES = ['Sinhala', 'Tamil', 'English'];

export const fieldCls =
  'w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] px-3.5 text-[15px] text-[var(--navy)] outline-none transition-[background-color,border-color,box-shadow] placeholder:text-[var(--muted-text)]/70 hover:border-[var(--navy)]/25 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12 aria-[invalid=true]:border-destructive';

export function Err({ id, msg }: { id: string; msg?: string }) {
  return msg ? (
    <p id={id} role="alert" className="mt-2 flex items-center gap-1.5 text-[13px] text-destructive">
      <AlertCircle className="size-3.5" />
      {msg}
    </p>
  ) : null;
}

export function Chip({ on, onToggle, children }: { on: boolean; onToggle: () => void; children: React.ReactNode }) {
  return (
    <label
      className={cn(
        'inline-flex cursor-pointer select-none items-center gap-1.5 rounded-full border px-3 py-1.5 text-[13px] font-medium transition-all duration-200 has-[:focus-visible]:ring-4 has-[:focus-visible]:ring-[var(--brand-orange)]/25',
        on
          ? 'border-[var(--brand-orange)] bg-[var(--brand-orange)]/10 text-[#B44C08]'
          : 'border-[var(--border-brand)] text-[var(--navy)]/70 hover:border-[var(--navy)]/25',
      )}
    >
      <input type="checkbox" checked={on} onChange={onToggle} className="sr-only" />
      {on && <Check className="size-3.5" strokeWidth={3} />}
      {children}
    </label>
  );
}
