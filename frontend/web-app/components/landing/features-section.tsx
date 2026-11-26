'use client';

import Link from 'next/link';
import { AnimatePresence, motion, useReducedMotion } from 'motion/react';
import { useState } from 'react';
import {
  ArrowUpRight,
  BrainCircuit,
  Check,
  ClipboardList,
  HandHeart,
  Handshake,
  Siren,
  UserCheck,
  type LucideIcon,
} from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT, ROUTES } from './config';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

type Feature = {
  title: string;
  short: string;
  body: string;
  points: string[];
  icon: LucideIcon;
  href: string;
  module: string;
};

const FEATURES: Feature[] = [
  {
    title: 'Crisis Management',
    short: 'A live command view of every incident.',
    body: 'Emergency coordinators run operations from a real-time command centre with an interactive crisis map and a live incident queue.',
    points: ['Interactive crisis map', 'Live incident queue', 'Floods, landslides, cyclones & more'],
    icon: Siren,
    href: ROUTES.dashboard,
    module: 'Command Center',
  },
  {
    title: 'Emergency Assistance Requests',
    short: 'Ask for help in a few guided steps.',
    body: 'Citizens request food, water, shelter, medical, sanitation, transport and psychosocial support, then follow their request status.',
    points: ['Guided request wizard', 'Ten assistance categories', 'Nearest shelter lookup'],
    icon: ClipboardList,
    href: ROUTES.getHelp,
    module: 'Citizen Portal',
  },
  {
    title: 'AI-Powered Recommendations',
    short: 'Urgency scoring that surfaces the critical first.',
    body: 'Every request receives an urgency score and suggested priority, plus recommended resources, so teams know where to act first.',
    points: ['Urgency scoring', 'Critical / high / medium / low priority', 'Resource suggestions'],
    icon: BrainCircuit,
    href: ROUTES.cases,
    module: 'Case Management',
  },
  {
    title: 'Human-in-the-Loop Decision Making',
    short: 'AI advises. People decide.',
    body: 'Case managers review, approve or override every AI recommendation, and governance tooling keeps decisions transparent and auditable.',
    points: ['Approve or override', 'AI ethics & governance view', 'Role-based permissions'],
    icon: UserCheck,
    href: ROUTES.aiGovernance,
    module: 'AI Governance',
  },
  {
    title: 'Volunteer Coordination',
    short: 'The right skills in the right place.',
    body: 'Volunteer coordinators organise field rescue teams, match people by skill and assign and track tasks on the ground.',
    points: ['Skill matching', 'Team & task assignment', 'Field progress tracking'],
    icon: HandHeart,
    href: ROUTES.volunteers,
    module: 'Volunteer Ops',
  },
  {
    title: 'Relief Organisation Collaboration',
    short: 'Partners, donors and depots, in sync.',
    body: 'Partner organisations, donor officers and logistics depots share one picture of needs, stockpiles and funding to avoid gaps and duplication.',
    points: ['Partner workspaces', 'Stockpile & dispatch tracking', 'Donor transparency'],
    icon: Handshake,
    href: ROUTES.partners,
    module: 'Partners',
  },
];

function FeatureVisual({ feature }: { feature: Feature }) {
  const reduce = useReducedMotion();
  return (
    <div className="relative grid aspect-square w-full max-w-[220px] place-items-center">
      {[0, 1, 2].map((r) => (
        <motion.span
          key={r}
          className="absolute rounded-full border border-[var(--brand-orange)]/25"
          style={{ inset: `${r * 16}%` }}
          initial={{ opacity: 0, scale: 0.8 }}
          animate={{ opacity: 1, scale: 1 }}
          transition={{ duration: 0.8, ease: EASE_OUT, delay: 0.1 + r * 0.08 }}
        />
      ))}
      <motion.span
        aria-hidden
        className="absolute inset-[30%] rounded-full bg-[var(--brand-orange)]/30 blur-2xl"
        animate={reduce ? undefined : { scale: [1, 1.15, 1], opacity: [0.6, 1, 0.6] }}
        transition={{ duration: 4, repeat: Infinity, ease: 'easeInOut' }}
      />
      <motion.div
        initial={{ scale: 0.6, rotate: -12, opacity: 0 }}
        animate={{ scale: 1, rotate: 0, opacity: 1 }}
        transition={{ type: 'spring', stiffness: 200, damping: 18 }}
        className="relative grid size-20 place-items-center rounded-3xl brand-gradient shadow-[0_20px_50px_-15px_rgba(229,32,32,0.7)]"
      >
        <feature.icon className="size-9 text-white" strokeWidth={1.75} />
      </motion.div>
    </div>
  );
}

function FeaturePanel({ feature }: { feature: Feature }) {
  return (
    <motion.div
      key={feature.title}
      initial={{ opacity: 0, y: 24, filter: 'blur(6px)' }}
      animate={{ opacity: 1, y: 0, filter: 'blur(0px)' }}
      exit={{ opacity: 0, y: -16, filter: 'blur(6px)' }}
      transition={{ duration: 0.5, ease: EASE_OUT }}
      className="flex h-full flex-col"
    >
      <div className="flex items-start justify-between gap-6">
        <FeatureVisual feature={feature} />
        <span className="rounded-full border border-white/15 px-3 py-1 text-[11px] font-medium uppercase tracking-[0.2em] text-white/60">
          {feature.module}
        </span>
      </div>
      <h3 className="mt-6 font-heading text-2xl font-semibold tracking-tight text-white sm:text-3xl">{feature.title}</h3>
      <p className="mt-3 max-w-lg text-[15px] leading-relaxed text-white/65">{feature.body}</p>
      <ul className="mt-6 grid gap-2.5">
        {feature.points.map((p, i) => (
          <motion.li
            key={p}
            initial={{ opacity: 0, x: -10 }}
            animate={{ opacity: 1, x: 0 }}
            transition={{ duration: 0.5, ease: EASE_OUT, delay: 0.15 + i * 0.07 }}
            className="flex items-center gap-3 text-sm text-white/85"
          >
            <span className="grid size-5 place-items-center rounded-full bg-[var(--brand-orange)]/20">
              <Check className="size-3 text-[var(--brand-orange)]" strokeWidth={3} />
            </span>
            {p}
          </motion.li>
        ))}
      </ul>
      <Link
        href={feature.href}
        className="group/link mt-auto inline-flex items-center gap-2 self-start pt-8 text-sm font-semibold text-white"
      >
        <span className="relative">
          Open {feature.module}
          <span className="absolute -bottom-1 left-0 h-px w-full origin-left scale-x-0 bg-[var(--brand-orange)] transition-transform duration-500 group-hover/link:scale-x-100" />
        </span>
        <ArrowUpRight className="size-4 text-[var(--brand-orange)] transition-transform duration-300 group-hover/link:-translate-y-0.5 group-hover/link:translate-x-0.5" />
      </Link>
    </motion.div>
  );
}

export function FeaturesSection() {
  const [active, setActive] = useState(0);
  const reduce = useReducedMotion();
  const current = FEATURES[active];

  return (
    <section id="features" className="relative scroll-mt-20 bg-white py-24 sm:py-32 lg:py-40">
      <div className="mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="max-w-3xl">
          <Eyebrow>Platform features</Eyebrow>
          <h2 className="mt-6 font-heading text-[clamp(2.2rem,4.6vw,4rem)] font-semibold leading-[1.04] tracking-[-0.03em] text-[var(--navy)]">
            <SplitWords text="Built for the moments" />{' '}
            <SplitWords text="that matter most." delay={0.2} wordClassName={() => 'brand-gradient-text'} />
          </h2>
        </div>

        <div className="mt-14 grid gap-10 lg:mt-20 lg:grid-cols-12 lg:gap-12">
          {/* Feature list */}
          <div role="tablist" aria-label="ReliefHub features" aria-orientation="vertical" className="lg:col-span-6">
            {FEATURES.map((f, i) => {
              const on = i === active;
              return (
                <motion.div
                  key={f.title}
                  initial={{ opacity: 0, y: reduce ? 0 : 20 }}
                  whileInView={{ opacity: 1, y: 0 }}
                  viewport={{ once: true, amount: 0.5 }}
                  transition={{ duration: 0.7, ease: EASE_OUT, delay: i * 0.06 }}
                  className="border-b border-[var(--border-brand)] first:border-t"
                >
                  <button
                    type="button"
                    role="tab"
                    id={`feature-tab-${i}`}
                    aria-selected={on}
                    aria-controls="feature-panel"
                    onClick={() => setActive(i)}
                    onMouseEnter={() => setActive(i)}
                    onFocus={() => setActive(i)}
                    className="group relative flex w-full items-center gap-5 py-5 text-left outline-none sm:py-6"
                  >
                    {on && (
                      <motion.span
                        layoutId="feature-bar"
                        className="absolute -left-px bottom-[-1px] h-[2px] w-full origin-left brand-gradient"
                        transition={{ type: 'spring', stiffness: 300, damping: 34 }}
                      />
                    )}
                    <span
                      className={cn(
                        'grid size-11 shrink-0 place-items-center rounded-xl transition-all duration-500',
                        on
                          ? 'brand-gradient text-white shadow-[0_10px_30px_-10px_rgba(229,32,32,0.7)]'
                          : 'bg-[var(--surface)] text-[var(--navy)]/60 group-hover:text-[var(--brand-orange)]'
                      )}
                    >
                      <f.icon className={cn('size-5 transition-transform duration-500', on && 'scale-110')} />
                    </span>
                    <span className="flex-1">
                      <span
                        className={cn(
                          'block font-heading text-lg font-semibold tracking-tight transition-colors duration-300 sm:text-xl',
                          on ? 'text-[var(--navy)]' : 'text-[var(--navy)]/55 group-hover:text-[var(--navy)]'
                        )}
                      >
                        {f.title}
                      </span>
                      <span className="mt-0.5 block text-sm text-[var(--muted-text)]">{f.short}</span>
                    </span>
                    <span className="font-heading text-xs font-medium tabular-nums text-[var(--muted-text)]/70">0{i + 1}</span>
                  </button>

                  {/* Mobile inline panel */}
                  <AnimatePresence initial={false}>
                    {on && (
                      <motion.div
                        initial={{ height: 0, opacity: 0 }}
                        animate={{ height: 'auto', opacity: 1 }}
                        exit={{ height: 0, opacity: 0 }}
                        transition={{ duration: 0.45, ease: EASE_OUT }}
                        className="overflow-hidden lg:hidden"
                      >
                        <div className="mb-6 rounded-3xl bg-[#14152E] p-6">
                          <FeaturePanel feature={f} />
                        </div>
                      </motion.div>
                    )}
                  </AnimatePresence>
                </motion.div>
              );
            })}
          </div>

          {/* Desktop sticky panel */}
          <Reveal delay={0.2} className="hidden lg:col-span-6 lg:block">
            <div
              id="feature-panel"
              role="tabpanel"
              aria-labelledby={`feature-tab-${active}`}
              className="sticky top-28 min-h-[560px] overflow-hidden rounded-[32px] bg-[#14152E] p-10 shadow-[0_40px_80px_-40px_rgba(34,35,74,0.6)]"
            >
              <div aria-hidden className="landing-grid pointer-events-none absolute inset-0 opacity-[0.08]" />
              <div aria-hidden className="landing-aurora pointer-events-none absolute -right-32 -top-32 size-96 rounded-full bg-[var(--brand-orange)]/25 blur-[100px]" />
              <div className="relative h-full">
                <AnimatePresence mode="wait">
                  <FeaturePanel key={current.title} feature={current} />
                </AnimatePresence>
              </div>
            </div>
          </Reveal>
        </div>
      </div>
    </section>
  );
}
