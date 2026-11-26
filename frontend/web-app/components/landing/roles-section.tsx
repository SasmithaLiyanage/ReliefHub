'use client';

import { motion } from 'motion/react';
import { useRouter } from 'next/navigation';
import {
  ArrowRight,
  ClipboardCheck,
  HeartHandshake,
  Landmark,
  Package,
  Satellite,
  User,
  type LucideIcon,
} from 'lucide-react';
import { useAuth } from '@/lib/auth';
import type { UserRole } from '@/types';
import { EASE_OUT } from './config';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

/** Same role shortcuts as the previous landing page – uses the existing demo auth (`login(role)`). */
const ROLES: { role: UserRole; label: string; desc: string; href: string; icon: LucideIcon }[] = [
  {
    role: 'emergency_coordinator',
    label: 'Emergency Coordinator',
    desc: 'Real-time command centre with interactive map & live incident queue',
    href: '/dashboard',
    icon: Satellite,
  },
  {
    role: 'citizen',
    label: 'Citizen Portal',
    desc: 'Request emergency food, water, medical aid, or find the nearest shelter',
    href: '/citizen',
    icon: User,
  },
  {
    role: 'case_manager',
    label: 'Case Manager',
    desc: 'Review triage, approve AI recommendations and assign resources',
    href: '/cases',
    icon: ClipboardCheck,
  },
  {
    role: 'resource_manager',
    label: 'Logistics & Depots',
    desc: 'Manage stockpiles, dispatch tracking and prevent supply deficits',
    href: '/resources',
    icon: Package,
  },
  {
    role: 'volunteer_coordinator',
    label: 'Volunteer Ops',
    desc: 'Coordinate field rescue teams, skill matching and tasks',
    href: '/volunteers',
    icon: HeartHandshake,
  },
  {
    role: 'donor_officer',
    label: 'Donors & Transparency',
    desc: 'Track public aid campaigns, funding allocations and transparency',
    href: '/donors',
    icon: Landmark,
  },
];

export function RolesSection() {
  const router = useRouter();
  const { login } = useAuth();

  const open = (role: UserRole, href: string) => {
    login(role);
    router.push(href);
  };

  return (
    <section id="roles" className="relative scroll-mt-20 bg-[var(--surface)] py-24 sm:py-32">
      <div className="mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="flex flex-col justify-between gap-6 lg:flex-row lg:items-end">
          <div className="max-w-2xl">
            <Eyebrow>Explore by role</Eyebrow>
            <h2 className="mt-6 font-heading text-[clamp(2rem,4vw,3.5rem)] font-semibold leading-[1.05] tracking-[-0.03em] text-[var(--navy)]">
              <SplitWords text="Step into any workspace." />
            </h2>
          </div>
          <Reveal delay={0.15} className="max-w-sm text-base leading-relaxed text-[var(--muted-text)]">
            Choose a role to open its specialised interface with a demo account.
          </Reveal>
        </div>

        <ul className="mt-12 border-t border-[var(--navy)]/10">
          {ROLES.map((r, i) => (
            <motion.li
              key={r.role}
              initial={{ opacity: 0, y: 24 }}
              whileInView={{ opacity: 1, y: 0 }}
              viewport={{ once: true, amount: 0.5 }}
              transition={{ duration: 0.7, ease: EASE_OUT, delay: i * 0.06 }}
              className="border-b border-[var(--navy)]/10"
            >
              <button
                type="button"
                onClick={() => open(r.role, r.href)}
                className="group relative flex w-full items-center gap-5 overflow-hidden px-2 py-6 text-left sm:gap-8 sm:px-4 sm:py-7"
              >
                {/* sweep fill */}
                <span
                  aria-hidden
                  className="absolute inset-0 origin-bottom scale-y-0 bg-[var(--navy)] transition-transform duration-500 ease-[cubic-bezier(0.22,1,0.36,1)] group-hover:scale-y-100 group-focus-visible:scale-y-100"
                />
                <span className="relative font-heading text-xs tabular-nums text-[var(--muted-text)] transition-colors group-hover:text-white/40">
                  0{i + 1}
                </span>
                <span className="relative grid size-11 shrink-0 place-items-center rounded-full border border-[var(--navy)]/15 text-[var(--navy)] transition-all duration-500 group-hover:border-transparent group-hover:landing-brand-bg group-hover:text-white">
                  <r.icon className="size-5" />
                </span>
                <span className="relative flex-1">
                  <span className="block font-heading text-xl font-semibold tracking-tight text-[var(--navy)] transition-colors duration-300 group-hover:text-white sm:text-2xl lg:text-3xl">
                    {r.label}
                  </span>
                  <span className="mt-1 block text-sm text-[var(--muted-text)] transition-colors duration-300 group-hover:text-white/60">
                    {r.desc}
                  </span>
                </span>
                <span className="relative hidden size-12 shrink-0 place-items-center rounded-full bg-white text-[var(--navy)] shadow-sm transition-all duration-500 group-hover:bg-[var(--brand-orange)] group-hover:text-white sm:grid">
                  <ArrowRight className="size-5 transition-transform duration-500 group-hover:-rotate-45" />
                </span>
              </button>
            </motion.li>
          ))}
        </ul>
      </div>
    </section>
  );
}
