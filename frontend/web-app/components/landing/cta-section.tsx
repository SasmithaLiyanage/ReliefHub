'use client';

import { motion, useScroll, useTransform } from 'motion/react';
import { useRef } from 'react';
import { HeartHandshake, LifeBuoy, Phone } from 'lucide-react';
import { CtaLink } from './brand-ui';
import { DISASTER_HOTLINE, ROUTES } from './config';
import { Magnetic, Reveal, SplitWords } from './motion-primitives';

const MARQUEE = ['Report', 'Request', 'Coordinate', 'Deliver', 'Recover'];

export function CtaSection() {
  const ref = useRef<HTMLElement>(null);
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start end', 'end start'] });
  const scale = useTransform(scrollYProgress, [0, 0.45], [0.92, 1]);
  const radius = useTransform(scrollYProgress, [0, 0.45], [64, 32]);

  return (
    <section ref={ref} id="get-involved" className="relative bg-white px-3 py-20 sm:px-5 sm:py-28">
      <motion.div
        style={{ scale, borderRadius: radius }}
        className="relative mx-auto max-w-[1400px] overflow-hidden bg-[#14152E] text-white motion-reduce:[transform:none!important]"
      >
        {/* animated brand mesh */}
        <div aria-hidden className="landing-mesh absolute inset-0 opacity-90" />
        <div aria-hidden className="landing-noise absolute inset-0 opacity-[0.07] mix-blend-overlay" />
        <div
          aria-hidden
          className="absolute inset-0 bg-gradient-to-b from-[#14152E]/10 via-transparent to-[#14152E]/60"
        />

        {/* marquee */}
        <div aria-hidden className="relative overflow-hidden border-b border-white/10 py-5">
          <div className="landing-marquee flex w-max gap-10 whitespace-nowrap font-heading text-sm font-medium uppercase tracking-[0.35em] text-white/50">
            {[...MARQUEE, ...MARQUEE, ...MARQUEE, ...MARQUEE].map((w, i) => (
              <span key={i} className="flex items-center gap-10">
                {w}
                <span className="size-1.5 rounded-full bg-[var(--brand-orange)]" />
              </span>
            ))}
          </div>
        </div>

        <div className="relative px-6 py-20 text-center sm:px-12 sm:py-28 lg:py-36">
          <h2 className="mx-auto max-w-5xl font-heading text-[clamp(2.6rem,7vw,6.5rem)] font-semibold leading-[0.98] tracking-[-0.04em]">
            <SplitWords text="Every hand" />{' '}
            <SplitWords
              text="makes a difference."
              delay={0.2}
              wordClassName={() => 'text-white/90 italic font-medium'}
            />
          </h2>
          <Reveal delay={0.25}>
            <p className="mx-auto mt-8 max-w-xl text-base leading-relaxed text-white/75 sm:text-lg">
              Whether you need support today or have time and skills to give, ReliefHub connects you with the response,
              right where it&apos;s needed.
            </p>
          </Reveal>
          <Reveal delay={0.4} className="mt-12 flex flex-col items-center justify-center gap-3 sm:flex-row">
            <Magnetic>
              <CtaLink href={ROUTES.getHelp} variant="light" icon={<LifeBuoy className="size-5" />}>
                Get Help
              </CtaLink>
            </Magnetic>
            <Magnetic>
              <CtaLink href={ROUTES.volunteer} variant="glass" icon={<HeartHandshake className="size-5" />}>
                Join as a Volunteer
              </CtaLink>
            </Magnetic>
          </Reveal>
          <Reveal delay={0.5}>
            <a
              href={`tel:${DISASTER_HOTLINE}`}
              className="mt-10 inline-flex items-center gap-2 text-sm text-white/70 transition-colors hover:text-white"
            >
              <Phone className="size-4" />
              In immediate danger? Call the disaster hotline <strong className="text-white">{DISASTER_HOTLINE}</strong>
            </a>
          </Reveal>
        </div>
      </motion.div>
    </section>
  );
}
