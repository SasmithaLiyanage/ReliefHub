'use client';

import { motion, useInView, useScroll, useTransform } from 'motion/react';
import { useRef } from 'react';
import { Building2, HandHeart, ShieldCheck, Sparkles, Users } from 'lucide-react';
import { EASE_OUT } from './config';
import { ABOUT_IMAGES } from './gallery';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

const GROUPS = [
  { label: 'Communities', sub: 'Request aid & find shelter', icon: Users },
  { label: 'Volunteers', sub: 'Matched to field tasks', icon: HandHeart },
  { label: 'Relief organisations', sub: 'Shared operational picture', icon: Building2 },
] as const;

/** Documentary photo composition: the people ReliefHub serves, with the three groups it connects. */
function AboutVisual() {
  const ref = useRef<HTMLDivElement>(null);
  const { scrollYProgress } = useScroll({ target: ref, offset: ['start end', 'end start'] });
  const photoY = useTransform(scrollYProgress, [0, 1], ['-6%', '6%']);
  const insetY = useTransform(scrollYProgress, [0, 1], [50, -50]);
  const chipY = useTransform(scrollYProgress, [0, 1], [60, -60]);
  const revealed = useInView(ref, { once: true, amount: 0.25 });
  const { main, inset } = ABOUT_IMAGES;

  return (
    <div ref={ref} className="relative pb-10 sm:pb-0">
      <motion.figure
        initial={{ clipPath: 'inset(100% 0% 0% 0%)' }}
        animate={revealed ? { clipPath: 'inset(0% 0% 0% 0%)' } : undefined}
        transition={{ duration: 1.4, ease: EASE_OUT }}
        className="relative aspect-[4/4.4] w-full overflow-hidden rounded-[32px] bg-[#14152E] motion-reduce:[clip-path:none!important]"
      >
        <motion.img
          src={main.src}
          srcSet={main.srcSet}
          sizes="(min-width: 1024px) 46vw, 92vw"
          width={main.width}
          height={main.height}
          alt={main.alt}
          loading="lazy"
          decoding="async"
          style={{ y: photoY, objectPosition: main.position }}
          className="absolute inset-x-0 -top-[8%] h-[116%] w-full object-cover motion-reduce:[transform:none!important]"
        />
        <div aria-hidden className="absolute inset-0 bg-gradient-to-t from-[#14152E]/90 via-[#14152E]/15 to-transparent" />

        {/* the three groups ReliefHub connects */}
        <ul className="absolute inset-x-3 bottom-3 grid grid-cols-3 gap-1.5 sm:inset-x-6 sm:bottom-6 sm:gap-2">
          {GROUPS.map((g, i) => (
            <motion.li
              key={g.label}
              initial={{ opacity: 0, y: 14 }}
              animate={revealed ? { opacity: 1, y: 0 } : undefined}
              transition={{ duration: 0.8, ease: EASE_OUT, delay: 0.9 + i * 0.12 }}
              className="flex items-center gap-2.5 rounded-xl border border-white/15 bg-[#14152E]/45 px-2.5 py-2 backdrop-blur-md sm:rounded-2xl sm:p-2 sm:pr-3"
            >
              <span className="hidden size-9 shrink-0 place-items-center rounded-xl bg-white/10 text-[var(--brand-orange)] lg:grid">
                <g.icon className="size-4.5" />
              </span>
              <span className="min-w-0">
                <span className="block text-[12px] font-semibold leading-tight text-white sm:text-[13px]">{g.label}</span>
                <span className="hidden text-[11px] leading-tight text-white/60 sm:block">{g.sub}</span>
              </span>
            </motion.li>
          ))}
        </ul>
      </motion.figure>

      {/* inset photograph */}
      <motion.div
        style={{ y: insetY }}
        className="absolute -left-3 -top-8 hidden w-[34%] overflow-hidden rounded-3xl border-[6px] border-[var(--surface)] shadow-[0_30px_60px_-25px_rgba(34,35,74,0.45)] motion-reduce:[transform:none!important] sm:block lg:-left-10"
      >
        {/* eslint-disable-next-line @next/next/no-img-element -- pre-optimised WebP with srcset (public/images/gallery) */}
        <img
          src={inset.src}
          width={inset.width}
          height={inset.height}
          alt={inset.alt}
          loading="lazy"
          decoding="async"
          className="aspect-square w-full object-cover"
          style={{ objectPosition: inset.position }}
        />
      </motion.div>

      {/* floating chip, offset parallax */}
      <motion.div
        style={{ y: chipY }}
        className="motion-reduce:[transform:none!important] absolute -top-6 right-4 hidden w-64 rounded-2xl border border-[var(--border-brand)] bg-white p-4 shadow-[0_30px_60px_-25px_rgba(34,35,74,0.35)] sm:block lg:-right-8"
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
          <AboutVisual />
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
