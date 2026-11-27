'use client';

import Link from 'next/link';
import { motion } from 'motion/react';
import { ArrowLeft, Building2, HandHeart, Phone, Users, type LucideIcon } from 'lucide-react';
import { BrandLogo } from '@/components/landing/brand-ui';
import { DISASTER_HOTLINE, EASE_OUT } from '@/components/landing/config';
import { AUTH_IMAGES, type GalleryImage } from '@/components/landing/gallery';
import { SplitWords } from '@/components/landing/motion-primitives';

type Pillar = { icon: LucideIcon; label: string };

const PILLARS: readonly Pillar[] = [
  { icon: Users, label: 'Communities' },
  { icon: HandHeart, label: 'Volunteers' },
  { icon: Building2, label: 'Relief organisations' },
] as const;

export type AuthShowcaseProps = {
  eyebrow: string;
  /** Plain first part of the heading. */
  headingLead: string;
  /** Last part of the heading, shown in the brand gradient. */
  headingAccent: string;
  description: string;
  pillars?: readonly Pillar[];
  /** Photograph for the panel – use a different gallery image on each auth page. */
  image: GalleryImage & { credit?: string | null };
};

/** Content of the login page panel (unchanged from the original login design). */
export const LOGIN_SHOWCASE: AuthShowcaseProps = {
  eyebrow: 'Humanitarian crisis coordination',
  headingLead: 'Together, We Make',
  headingAccent: 'a Difference.',
  description:
    'Connect with communities, coordinate relief efforts, and help deliver assistance where it matters most.',
  pillars: PILLARS,
  image: AUTH_IMAGES.login,
};

export function LoginShowcase() {
  return <AuthShowcase {...LOGIN_SHOWCASE} />;
}

/**
 * Left-hand brand panel shared by the auth pages: a documentary still with the
 * landing hero's navy/orange treatment and a humanitarian message.
 */
export function AuthShowcase({
  eyebrow,
  headingLead,
  headingAccent,
  description,
  pillars = PILLARS,
  image,
}: AuthShowcaseProps) {
  return (
    <motion.aside
      initial={{ clipPath: 'inset(0 100% 0 0)' }}
      animate={{ clipPath: 'inset(0 0% 0 0)' }}
      transition={{ duration: 1.2, ease: EASE_OUT }}
      className="relative isolate flex min-h-[340px] motion-reduce:[clip-path:none!important] flex-col justify-between overflow-hidden bg-[#14152E] p-6 text-white sm:min-h-[400px] sm:p-10 lg:sticky lg:top-0 lg:h-svh lg:min-h-0 lg:p-12 xl:p-14"
    >
      {/* Documentary photograph with a slow drift */}
      <div className="absolute inset-0 -z-20">
        {/* eslint-disable-next-line @next/next/no-img-element -- pre-optimised WebP with srcset (public/images/gallery) */}
        <img
          src={image.src}
          srcSet={image.srcSet}
          sizes="(min-width: 1024px) 52vw, 100vw"
          width={image.width}
          height={image.height}
          alt={image.alt}
          fetchPriority="high"
          decoding="async"
          className="login-drift absolute inset-0 h-full w-full object-cover"
          style={{ objectPosition: image.position ?? '50% 50%' }}
        />
      </div>

      {/* Brand overlay – keeps the photo visible while protecting text contrast */}
      <div aria-hidden className="pointer-events-none absolute inset-0 -z-10">
        <div className="absolute inset-x-0 top-0 h-40 bg-gradient-to-b from-[#14152E]/75 to-transparent" />
        <div className="absolute inset-0 bg-gradient-to-t from-[#14152E]/95 via-[#14152E]/55 to-[#14152E]/10 lg:from-[#14152E] lg:via-[#14152E]/45 lg:to-[#14152E]/5" />
        <div className="absolute inset-0 bg-gradient-to-r from-[#14152E]/55 via-[#14152E]/10 to-transparent" />
        <div className="landing-aurora absolute -bottom-40 -left-32 size-[34rem] rounded-full bg-[var(--brand-red)]/20 blur-[130px]" />
        <div className="landing-noise absolute inset-0 opacity-[0.05] mix-blend-overlay" />
      </div>

      {/* Top bar */}
      <motion.div
        initial={{ opacity: 0 }}
        animate={{ opacity: 1 }}
        transition={{ duration: 0.8, delay: 0.5 }}
        className="flex items-center justify-between gap-4"
      >
        <Link
          href="/"
          aria-label="ReliefHub home"
          className="rounded-lg focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]"
        >
          <BrandLogo />
        </Link>
        <Link
          href="/"
          className="group inline-flex items-center gap-2 rounded-full px-3 py-2 text-xs font-medium text-white/70 ring-1 ring-inset ring-white/15 backdrop-blur-md transition hover:bg-white/10 hover:text-white"
        >
          <ArrowLeft className="size-3.5 transition-transform duration-300 group-hover:-translate-x-0.5" />
          Back to home
        </Link>
      </motion.div>

      {/* Message */}
      <div className="mt-16 lg:mt-0">
        <motion.span
          initial={{ opacity: 0, y: 10 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: 0.8, ease: EASE_OUT, delay: 0.6 }}
          className="mb-5 inline-flex items-center gap-2.5 rounded-full border border-white/15 bg-white/[0.06] py-1.5 pl-2 pr-3.5 text-[11px] font-medium text-white/80 backdrop-blur-md"
        >
          <span className="relative flex size-4 items-center justify-center">
            <span className="absolute inline-flex size-full animate-ping rounded-full bg-[var(--brand-orange)]/40 motion-reduce:animate-none" />
            <span className="relative size-1.5 rounded-full bg-[var(--brand-orange)]" />
          </span>
          {eyebrow}
        </motion.span>

        <h1 className="max-w-[17ch] font-heading text-[clamp(2.1rem,4.4vw,4rem)] font-semibold leading-[1.02] tracking-[-0.03em]">
          <span className="sm:block">
            <SplitWords text={headingLead} immediate delay={0.7} />
          </span>{' '}
          <SplitWords
            text={headingAccent}
            immediate
            delay={0.95}
            wordClassName={() => 'landing-gradient-text pb-[0.12em] -mb-[0.12em]'}
          />
        </h1>

        <motion.p
          initial={{ opacity: 0, y: 16 }}
          animate={{ opacity: 1, y: 0 }}
          transition={{ duration: 0.9, ease: EASE_OUT, delay: 1.2 }}
          className="mt-5 max-w-md text-[15px] leading-relaxed text-white/75 sm:text-base"
        >
          {description}
        </motion.p>

        <ul className="mt-8 hidden flex-wrap gap-2.5 sm:flex">
          {pillars.map((p, i) => (
            <motion.li
              key={p.label}
              initial={{ opacity: 0, y: 12 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: 0.7, ease: EASE_OUT, delay: 1.4 + i * 0.1 }}
              className="inline-flex items-center gap-2 rounded-full border border-white/12 bg-white/[0.05] px-3.5 py-2 text-xs font-medium text-white/80 backdrop-blur-md"
            >
              <p.icon className="size-3.5 text-[var(--brand-orange)]" />
              {p.label}
            </motion.li>
          ))}
        </ul>

        <motion.div
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          transition={{ duration: 0.8, delay: 1.8 }}
          className="mt-10 hidden items-center justify-between gap-4 border-t border-white/10 pt-6 text-xs text-white/55 lg:flex"
        >
          <a
            href={`tel:${DISASTER_HOTLINE}`}
            className="inline-flex items-center gap-2 transition-colors hover:text-white"
          >
            <Phone className="size-3.5 text-[var(--brand-orange)]" />
            In an emergency, call <strong className="text-white">{DISASTER_HOTLINE}</strong>
          </a>
          {image.credit && <span className="text-[10px] text-white/40">{image.credit}</span>}
        </motion.div>
      </div>
    </motion.aside>
  );
}
