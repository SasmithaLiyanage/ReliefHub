'use client';

import { motion, useMotionTemplate, useMotionValue } from 'motion/react';
import { Info } from 'lucide-react';
import { EASE_OUT } from './config';
import { CountUp, Eyebrow, Reveal, SplitWords } from './motion-primitives';

/**
 * IMPORTANT – no invented statistics.
 * The project ships with demo data only, so these figures describe what the
 * platform covers today and are derived directly from the codebase:
 *  - 9 roles            → lib/auth/roles.ts (ROLE_CONFIGS)
 *  - 10 categories      → types/index.ts (RequestCategory)
 *  - 4 priority tiers   → types/index.ts (Priority)
 *  - 12 modules         → app/* operational routes
 * Replace or extend with verified operational impact data when it exists.
 */
const FACTS = [
  { value: 9, label: 'Role-based workspaces', body: 'From citizens to coordinators, donors and partner officers.' },
  { value: 10, label: 'Assistance categories', body: 'Food, water, shelter, medical, psychosocial support and more.' },
  { value: 4, label: 'Priority tiers', body: 'Critical, high, medium and low, set by AI urgency scoring.' },
  {
    value: 12,
    label: 'Operational modules',
    body: 'Command, cases, logistics, shelters, volunteers, analytics and more.',
  },
] as const;

function FactCell({ fact, index }: { fact: (typeof FACTS)[number]; index: number }) {
  const mx = useMotionValue(-200);
  const my = useMotionValue(-200);
  const spotlight = useMotionTemplate`radial-gradient(320px circle at ${mx}px ${my}px, rgba(226,98,14,0.18), transparent 70%)`;

  return (
    <motion.div
      initial={{ opacity: 0, y: 30 }}
      whileInView={{ opacity: 1, y: 0 }}
      viewport={{ once: true, amount: 0.4 }}
      transition={{ duration: 0.9, ease: EASE_OUT, delay: index * 0.1 }}
      onPointerMove={(e) => {
        const r = e.currentTarget.getBoundingClientRect();
        mx.set(e.clientX - r.left);
        my.set(e.clientY - r.top);
      }}
      onPointerLeave={() => {
        mx.set(-200);
        my.set(-200);
      }}
      className="group relative overflow-hidden bg-[#14152E] p-8 sm:p-10"
    >
      <motion.div aria-hidden style={{ background: spotlight }} className="pointer-events-none absolute inset-0" />
      <div className="relative">
        <div className="flex items-baseline font-heading text-[clamp(4rem,8vw,7rem)] font-semibold leading-none tracking-[-0.05em]">
          <CountUp value={fact.value} className="landing-gradient-text" />
        </div>
        <div className="mt-6 h-px w-12 bg-white/20 transition-all duration-700 group-hover:w-24 group-hover:bg-[var(--brand-orange)]" />
        <h3 className="mt-6 font-heading text-lg font-semibold text-white">{fact.label}</h3>
        <p className="mt-2 max-w-[16rem] text-sm leading-relaxed text-white/55">{fact.body}</p>
      </div>
    </motion.div>
  );
}

export function ImpactSection() {
  return (
    <section
      id="impact"
      className="relative scroll-mt-20 overflow-hidden bg-[#0F1026] py-24 text-white sm:py-32 lg:py-40"
    >
      <div
        aria-hidden
        className="landing-aurora-alt pointer-events-none absolute -left-40 bottom-0 size-[40rem] rounded-full bg-[var(--brand-red)]/15 blur-[140px]"
      />
      <div
        aria-hidden
        className="landing-aurora pointer-events-none absolute -right-40 top-0 size-[36rem] rounded-full bg-[var(--brand-orange)]/15 blur-[140px]"
      />

      <div className="relative mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="grid gap-8 lg:grid-cols-12 lg:items-end">
          <div className="lg:col-span-7">
            <Eyebrow tone="dark">Our impact</Eyebrow>
            <h2 className="mt-6 font-heading text-[clamp(2.2rem,4.6vw,4rem)] font-semibold leading-[1.04] tracking-[-0.03em]">
              <SplitWords text="Built to cover the" />{' '}
              <SplitWords text="whole response chain." delay={0.2} wordClassName={() => 'landing-gradient-text'} />
            </h2>
          </div>
          <Reveal delay={0.2} className="lg:col-span-5">
            <p className="text-base leading-relaxed text-white/60">
              Impact starts with reach. ReliefHub is designed so every person involved in a response has a place to act,
              from the first request for help to the final delivery.
            </p>
          </Reveal>
        </div>

        <div className="mt-16 grid gap-px overflow-hidden rounded-[28px] border border-white/10 bg-white/10 sm:grid-cols-2 lg:mt-20 lg:grid-cols-4">
          {FACTS.map((f, i) => (
            <FactCell key={f.label} fact={f} index={i} />
          ))}
        </div>

        <Reveal delay={0.3} className="mt-8 flex items-start gap-2.5 text-xs leading-relaxed text-white/45">
          <Info className="mt-0.5 size-3.5 shrink-0" />
          <span>
            Figures describe the platform&apos;s current capabilities. Verified field impact figures will be published
            here once live response data is available.
          </span>
        </Reveal>
      </div>
    </section>
  );
}
