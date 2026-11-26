'use client';

import { motion, useMotionValueEvent, useReducedMotion, useScroll, useSpring } from 'motion/react';
import { useRef, useState } from 'react';
import { HandHelping, Megaphone, Network, Truck } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from './config';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

const STEPS = [
  {
    title: 'Report a Crisis',
    body: 'An emerging flood, landslide or cyclone is logged with its location and severity, opening a live incident everyone can work from.',
    icon: Megaphone,
  },
  {
    title: 'Request Assistance',
    body: 'Affected people ask for food, water, shelter, medical or other support through the citizen portal, in a few simple steps.',
    icon: HandHelping,
  },
  {
    title: 'Coordinate Relief',
    body: 'AI triage ranks urgency, then case managers review, approve and assign the right resources, depots and volunteers.',
    icon: Network,
  },
  {
    title: 'Deliver Support',
    body: 'Field teams are dispatched, progress is tracked in real time and every request is followed through to resolution.',
    icon: Truck,
  },
] as const;

export function HowItWorksSection() {
  const ref = useRef<HTMLDivElement>(null);
  const reduce = useReducedMotion();
  const [active, setActive] = useState(reduce ? STEPS.length - 1 : -1);
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start 0.8', 'end 0.55'] });
  const progress = useSpring(scrollYProgress, { stiffness: 120, damping: 30, restDelta: 0.001 });

  useMotionValueEvent(scrollYProgress, 'change', (p) => {
    if (reduce) return;
    setActive(Math.min(STEPS.length - 1, Math.floor(p * STEPS.length + 0.15) - (p < 0.02 ? 1 : 0)));
  });

  return (
    <section
      id="how-it-works"
      className="relative scroll-mt-20 overflow-hidden bg-[#14152E] py-24 text-white sm:py-32 lg:py-40"
    >
      <div aria-hidden className="landing-grid pointer-events-none absolute inset-0 opacity-[0.07]" />
      <div aria-hidden className="pointer-events-none absolute left-1/2 top-0 h-px w-[80%] -translate-x-1/2 bg-gradient-to-r from-transparent via-[var(--brand-orange)]/50 to-transparent" />
      <div aria-hidden className="landing-aurora pointer-events-none absolute -top-40 left-1/3 size-[36rem] rounded-full bg-[var(--brand-red)]/15 blur-[120px]" />

      <div className="relative mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="flex flex-col justify-between gap-8 lg:flex-row lg:items-end">
          <div className="max-w-2xl">
            <Eyebrow tone="dark">How it works</Eyebrow>
            <h2 className="mt-6 font-heading text-[clamp(2.2rem,4.6vw,4rem)] font-semibold leading-[1.04] tracking-[-0.03em]">
              <SplitWords text="From first alert to" />{' '}
              <SplitWords text="delivered support." delay={0.2} wordClassName={() => 'landing-gradient-text'} />
            </h2>
          </div>
          <Reveal delay={0.2} className="max-w-sm text-base leading-relaxed text-white/60">
            Four connected stages keep every responder working from the same, always-current picture.
          </Reveal>
        </div>

        <div ref={ref} className="relative mt-16 lg:mt-24">
          {/* Desktop horizontal track */}
          <div aria-hidden className="absolute left-[12.5%] right-[12.5%] top-8 hidden h-px bg-white/10 lg:block">
            <motion.div style={{ scaleX: progress }} className="h-full origin-left brand-gradient" />
          </div>
          {/* Mobile vertical track */}
          <div aria-hidden className="absolute bottom-8 left-8 top-8 w-px bg-white/10 lg:hidden">
            <motion.div style={{ scaleY: progress }} className="h-full w-full origin-top brand-gradient" />
          </div>

          <ol className="relative grid gap-12 lg:grid-cols-4 lg:gap-8">
            {STEPS.map((step, i) => {
              const on = i <= active;
              return (
                <motion.li
                  key={step.title}
                  initial={{ opacity: 0, y: reduce ? 0 : 40 }}
                  whileInView={{ opacity: 1, y: 0 }}
                  viewport={{ once: true, amount: 0.4 }}
                  transition={{ duration: 0.9, ease: EASE_OUT, delay: i * 0.12 }}
                  className="group relative flex gap-6 lg:flex-col lg:items-center lg:text-center"
                >
                  <div className="relative shrink-0">
                    {on && !reduce && (
                      <motion.span
                        key={`pulse-${i}`}
                        initial={{ scale: 1, opacity: 0.6 }}
                        animate={{ scale: 1.9, opacity: 0 }}
                        transition={{ duration: 1.1, ease: 'easeOut' }}
                        className="absolute inset-0 rounded-full bg-[var(--brand-orange)]"
                      />
                    )}
                    <div
                      className={cn(
                        'relative grid size-16 place-items-center rounded-full border transition-all duration-700',
                        on
                          ? 'border-transparent brand-gradient shadow-[0_0_40px_-6px_rgba(226,98,14,0.8)]'
                          : 'border-white/15 bg-[#1A1B3A]'
                      )}
                    >
                      <step.icon
                        className={cn(
                          'size-6 transition-all duration-500 group-hover:scale-110',
                          on ? 'text-white' : 'text-white/45'
                        )}
                      />
                    </div>
                  </div>

                  <div className="pt-1 lg:pt-8">
                    <span
                      className={cn(
                        'font-heading text-xs font-semibold tabular-nums tracking-[0.25em] transition-colors duration-500',
                        on ? 'text-[var(--brand-orange)]' : 'text-white/35'
                      )}
                    >
                      STEP 0{i + 1}
                    </span>
                    <h3 className="mt-2 font-heading text-xl font-semibold tracking-tight sm:text-2xl">{step.title}</h3>
                    <p
                      className={cn(
                        'mt-3 text-sm leading-relaxed transition-colors duration-700 lg:mx-auto lg:max-w-[17rem]',
                        on ? 'text-white/70' : 'text-white/40'
                      )}
                    >
                      {step.body}
                    </p>
                  </div>
                </motion.li>
              );
            })}
          </ol>
        </div>
      </div>
    </section>
  );
}
