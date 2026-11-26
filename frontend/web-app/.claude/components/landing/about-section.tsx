'use client';

import { motion, useInView, useScroll, useTransform } from 'motion/react';
import { useRef } from 'react';
import { Building2, HandHeart, ShieldCheck, Sparkles, Users } from 'lucide-react';
import { EASE_OUT } from './config';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

const NODES = [
  { label: 'Communities', sub: 'Request aid & find shelter', icon: Users, x: 26, y: 17 },
  { label: 'Volunteers', sub: 'Matched to field tasks', icon: HandHeart, x: 74, y: 33 },
  { label: 'Relief organisations', sub: 'Shared operational picture', icon: Building2, x: 34, y: 84 },
] as const;

/** Layered "network" composition: ReliefHub at the centre linking the three groups it serves. */
function NetworkVisual() {
  const ref = useRef<HTMLDivElement>(null);
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start end', 'end start'] });
  const innerY = useTransform(scrollYProgress, [0, 1], [-40, 40]);
  const innerScale = useTransform(scrollYProgress, [0, 0.5, 1], [1.08, 1, 1.04]);
  const chipY = useTransform(scrollYProgress, [0, 1], [60, -60]);
  const revealed = useInView(ref, { once: true, amount: 0.25 });

  return (
    <div ref={ref} className="relative">
      <motion.div
        initial={{ clipPath: 'inset(100% 0% 0% 0%)' }}
        animate={revealed ? { clipPath: 'inset(0% 0% 0% 0%)' } : undefined}
        transition={{ duration: 1.4, ease: EASE_OUT }}
        className="relative aspect-[4/4.4] w-full overflow-hidden rounded-[32px] bg-[#14152E] motion-reduce:[clip-path:none!important]"
      >
        <motion.div
          style={{ y: innerY, scale: innerScale }}
          className="absolute -inset-10 motion-reduce:[transform:none!important]"
        >
          <div className="landing-grid absolute inset-0 opacity-[0.14]" />
          <div className="absolute left-1/2 top-1/2 size-[70%] -translate-x-1/2 -translate-y-1/2 rounded-full bg-[radial-gradient(circle,rgba(226,98,14,0.35),transparent_65%)] blur-2xl" />
        </motion.div>

        {/* connection lines */}
        <svg viewBox="0 0 100 100" preserveAspectRatio="none" className="absolute inset-0 h-full w-full" aria-hidden>
          <defs>
            <linearGradient id="about-line" x1="0" x2="1" y1="0" y2="1">
              <stop offset="0%" stopColor="#E52020" />
              <stop offset="100%" stopColor="#E2620E" />
            </linearGradient>
          </defs>
          {NODES.map((n, i) => (
            <g key={n.label}>
              <motion.line
                x1={50}
                y1={52}
                x2={n.x}
                y2={n.y}
                stroke="rgba(255,255,255,0.14)"
                strokeWidth={0.35}
                vectorEffect="non-scaling-stroke"
                initial={{ pathLength: 0 }}
                animate={revealed ? { pathLength: 1 } : undefined}
                transition={{ duration: 1.2, ease: EASE_OUT, delay: 0.7 + i * 0.15 }}
              />
              <line
                x1={50}
                y1={52}
                x2={n.x}
                y2={n.y}
                stroke="url(#about-line)"
                strokeWidth={1.5}
                vectorEffect="non-scaling-stroke"
                strokeDasharray="4 10"
                className="landing-dash"
                style={{ animationDelay: `${i * -0.6}s` }}
              />
            </g>
          ))}
        </svg>

        {/* hub */}
        <div className="absolute left-1/2 top-[52%] -translate-x-1/2 -translate-y-1/2">
          <span className="landing-ripple absolute inset-0 rounded-full border border-[var(--brand-orange)]/50" />
          <span
            className="landing-ripple absolute inset-0 rounded-full border border-[var(--brand-orange)]/50"
            style={{ animationDelay: '1.2s' }}
          />
          <motion.div
            initial={{ scale: 0.6, opacity: 0 }}
            animate={revealed ? { scale: 1, opacity: 1 } : undefined}
            transition={{ duration: 0.9, ease: EASE_OUT, delay: 0.5 }}
            className="relative grid size-24 place-items-center rounded-full brand-gradient shadow-[0_0_60px_-5px_rgba(226,98,14,0.7)] sm:size-28"
          >
            <span className="font-heading text-sm font-bold text-white sm:text-base">ReliefHub</span>
          </motion.div>
        </div>

        {/* nodes */}
        {NODES.map((n, i) => (
          <motion.div
            key={n.label}
            initial={{ opacity: 0, scale: 0.85 }}
            animate={revealed ? { opacity: 1, scale: 1 } : undefined}
            transition={{ duration: 0.8, ease: EASE_OUT, delay: 1 + i * 0.15 }}
            className="absolute -translate-x-1/2 -translate-y-1/2"
            style={{ left: `${n.x}%`, top: `${n.y}%` }}
          >
            <div
              className="landing-float flex items-center gap-2.5 rounded-2xl border border-white/10 bg-white/[0.07] p-2 pr-3.5 backdrop-blur-md"
              style={{ animationDelay: `${i * -2}s` }}
            >
              <span className="grid size-9 place-items-center rounded-xl bg-white/10 text-[var(--brand-orange)]">
                <n.icon className="size-4.5" />
              </span>
              <span className="whitespace-nowrap">
                <span className="block text-[13px] font-semibold text-white">{n.label}</span>
                <span className="hidden text-[11px] text-white/55 sm:block">{n.sub}</span>
              </span>
            </div>
          </motion.div>
        ))}
      </motion.div>

      {/* floating chip, offset parallax */}
      <motion.div
        style={{ y: chipY }}
        className="motion-reduce:[transform:none!important] absolute -bottom-8 right-4 hidden w-64 rounded-2xl border border-[var(--border-brand)] bg-white p-4 shadow-[0_30px_60px_-25px_rgba(34,35,74,0.35)] sm:block lg:-right-8"
      >
        <div className="flex items-center gap-2 text-xs font-semibold text-[var(--navy)]">
          <ShieldCheck className="size-4 text-[var(--priority-low)]" />
          Human-reviewed decisions
        </div>
        <p className="mt-1.5 text-xs leading-relaxed text-[var(--muted-text)]">
          AI suggests priorities and matches. Coordinators always approve the final call.
        </p>
      </motion.div>
    </div>
  );
}

export function AboutSection() {
  return (
    <section id="about" className="relative scroll-mt-20 overflow-hidden bg-[var(--surface)] py-24 sm:py-32 lg:py-40">
      <div
        aria-hidden
        className="pointer-events-none absolute -right-40 top-0 size-[40rem] rounded-full bg-[var(--brand-orange)]/[0.06] blur-3xl"
      />
      <div className="relative mx-auto grid max-w-[1320px] items-center gap-16 px-5 sm:px-8 lg:grid-cols-12 lg:gap-20">
        <div className="lg:col-span-6">
          <NetworkVisual />
        </div>

        <div className="lg:col-span-6">
          <Eyebrow>About ReliefHub</Eyebrow>
          <h2 className="mt-6 font-heading text-[clamp(2.2rem,4.6vw,4rem)] font-semibold leading-[1.04] tracking-[-0.03em] text-[var(--navy)]">
            <SplitWords text="One shared platform for" />{' '}
            <SplitWords text="every hand that helps." delay={0.25} wordClassName={() => 'brand-gradient-text'} />
          </h2>

          <Reveal delay={0.2}>
            <p className="mt-7 max-w-xl text-lg leading-relaxed text-[var(--muted-text)]">
              When disaster strikes, help is rarely missing. Coordination is. ReliefHub brings affected citizens,
              emergency coordinators, field volunteers, logistics depots and partner organisations into a single
              operational picture, so the right support reaches the right people sooner.
            </p>
          </Reveal>

          <div className="mt-10 grid gap-px overflow-hidden rounded-2xl border border-[var(--border-brand)] bg-[var(--border-brand)] sm:grid-cols-2">
            {[
              {
                icon: Sparkles,
                title: 'Intelligent triage',
                body: 'Requests are scored for urgency so critical needs surface first.',
              },
              {
                icon: ShieldCheck,
                title: 'Accountable by design',
                body: 'Role-based access and human approval on every AI recommendation.',
              },
            ].map((item, i) => (
              <Reveal
                key={item.title}
                delay={0.3 + i * 0.12}
                className="group bg-white p-6 transition-colors duration-500 hover:bg-[var(--navy)]"
              >
                <item.icon className="size-6 text-[var(--brand-orange)] transition-transform duration-500 group-hover:-translate-y-0.5 group-hover:scale-110" />
                <h3 className="mt-4 font-heading text-base font-semibold text-[var(--navy)] transition-colors duration-500 group-hover:text-white">
                  {item.title}
                </h3>
                <p className="mt-1.5 text-sm leading-relaxed text-[var(--muted-text)] transition-colors duration-500 group-hover:text-white/65">
                  {item.body}
                </p>
              </Reveal>
            ))}
          </div>
        </div>
      </div>
    </section>
  );
}
