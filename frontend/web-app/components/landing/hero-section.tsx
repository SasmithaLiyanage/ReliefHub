'use client';

import { AnimatePresence, motion, useInView, useReducedMotion, useScroll, useTransform } from 'motion/react';
import { useEffect, useRef, useState, useSyncExternalStore } from 'react';
import { HeartHandshake, LifeBuoy, Pause, Play } from 'lucide-react';
import { cn } from '@/lib/utils';
import { CtaLink } from './brand-ui';
import { EASE_OUT, HERO_MEDIA, HERO_ROTATING_WORDS, ROUTES } from './config';
import { Magnetic, SplitWords } from './motion-primitives';
import { scrollToSection } from './landing-nav';

/* ─── Environment snapshots (SSR-safe) ───────────────────────────────────── */

function subscribeMedia(cb: () => void) {
  const queries = ['(prefers-reduced-motion: reduce)', '(max-width: 767px)'].map((q) => window.matchMedia(q));
  queries.forEach((mq) => mq.addEventListener('change', cb));
  return () => queries.forEach((mq) => mq.removeEventListener('change', cb));
}
/** Video is skipped for Save-Data users and reduced-motion preferences. */
function videoAllowedSnapshot() {
  const saveData = (navigator as Navigator & { connection?: { saveData?: boolean } }).connection?.saveData;
  return !saveData && !window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}
function smallScreenSnapshot() {
  return window.matchMedia('(max-width: 767px)').matches;
}

/* ─── Background video ───────────────────────────────────────────────────── */

/**
 * Fades in once playable, pauses when off-screen or when the visitor pauses
 * motion, picks the 960p file on small screens, and reports failure so the
 * graded poster frame stays in place as the fallback.
 */
function HeroVideo({ playing, onAvailable }: { playing: boolean; onAvailable: (ok: boolean) => void }) {
  const ref = useRef<HTMLVideoElement>(null);
  const [ready, setReady] = useState(false);
  const [failed, setFailed] = useState(false);
  const allowed = useSyncExternalStore(subscribeMedia, videoAllowedSnapshot, () => false);
  const small = useSyncExternalStore(subscribeMedia, smallScreenSnapshot, () => false);

  useEffect(() => {
    const v = ref.current;
    if (!v) return;
    const io = new IntersectionObserver(
      ([e]) => {
        if (e.isIntersecting && playing) v.play().catch(() => {});
        else v.pause();
      },
      { threshold: 0.05 },
    );
    io.observe(v);
    return () => io.disconnect();
  }, [playing, allowed, failed, small]);

  if (!allowed || failed) return null;

  const fail = () => {
    setFailed(true);
    onAvailable(false);
  };

  return (
    <motion.video
      key={small ? 'sm' : 'lg'}
      ref={ref}
      className="absolute inset-0 h-full w-full object-cover object-[50%_60%]"
      autoPlay
      muted
      loop
      playsInline
      preload="metadata"
      poster={small ? HERO_MEDIA.posterMobile : HERO_MEDIA.poster}
      aria-hidden
      tabIndex={-1}
      initial={{ opacity: 0, scale: 1.06 }}
      animate={ready ? { opacity: 1, scale: 1 } : { opacity: 0, scale: 1.06 }}
      transition={{ duration: 2.2, ease: EASE_OUT }}
      onPlaying={() => {
        setReady(true);
        onAvailable(true);
      }}
      onError={fail}
    >
      {HERO_MEDIA.webm && <source src={HERO_MEDIA.webm} type="video/webm" />}
      {/* error on the last <source> means nothing could be loaded */}
      <source src={small ? HERO_MEDIA.mp4Mobile : HERO_MEDIA.mp4} type="video/mp4" onError={fail} />
    </motion.video>
  );
}

/** Graded poster frame + brand glow – always underneath, and the fallback when video can't play. */
function HeroBackdrop() {
  return (
    <div aria-hidden className="absolute inset-0 overflow-hidden bg-[#14152E]">
      <picture>
        <source media="(max-width: 767px)" srcSet={HERO_MEDIA.posterMobile} />
        <img
          src={HERO_MEDIA.poster}
          alt=""
          fetchPriority="high"
          className="absolute inset-0 h-full w-full object-cover object-[50%_60%]"
        />
      </picture>
    </div>
  );
}

/* ─── Rotating last word ─────────────────────────────────────────────────── */

const WORD_INTERVAL = 3200;

/**
 * Only the final word changes. Every word is rendered invisibly in the same
 * grid cell so the line keeps the width/height of the longest word – no
 * layout shift while words swap.
 */
function RotatingWord({ paused }: { paused: boolean }) {
  const reduce = useReducedMotion();
  const [index, setIndex] = useState(0);

  useEffect(() => {
    if (paused) return;
    const id = window.setInterval(() => setIndex((i) => (i + 1) % HERO_ROTATING_WORDS.length), WORD_INTERVAL);
    return () => window.clearInterval(id);
  }, [paused]);

  const word = HERO_ROTATING_WORDS[index];
  const enter = reduce ? { opacity: 0 } : { opacity: 0, y: '62%', filter: 'blur(10px)' };
  const exit = reduce ? { opacity: 0 } : { opacity: 0, y: '-62%', filter: 'blur(10px)' };

  return (
    <span
      aria-hidden
      className="relative inline-grid justify-items-start overflow-hidden pb-[0.16em] -mb-[0.16em] align-bottom"
    >
      {HERO_ROTATING_WORDS.map((w) => (
        <span key={w} className="invisible col-start-1 row-start-1 whitespace-nowrap pr-[0.06em]">
          {w}.
        </span>
      ))}
      <AnimatePresence initial={false}>
        <motion.span
          key={word}
          initial={enter}
          animate={{ opacity: 1, y: '0%', filter: 'blur(0px)' }}
          exit={exit}
          transition={{ duration: reduce ? 0.4 : 0.85, ease: EASE_OUT }}
          className="landing-gradient-text col-start-1 row-start-1 whitespace-nowrap pb-[0.16em] -mb-[0.16em] pr-[0.06em] will-change-transform"
        >
          {word}.
        </motion.span>
      </AnimatePresence>
    </span>
  );
}

/* ─── Hero ───────────────────────────────────────────────────────────────── */

export function HeroSection() {
  const ref = useRef<HTMLElement>(null);
  const reduce = useReducedMotion();
  const [motionPaused, setMotionPaused] = useState(false);
  const [hasVideo, setHasVideo] = useState(false);
  const inView = useInView(ref, { amount: 0.2 });
  const paused = motionPaused || !inView;

  const { scrollYProgress } = useScroll({ target: ref, offset: ['start start', 'end start'] });
  const mediaY = useTransform(scrollYProgress, [0, 1], ['0%', reduce ? '0%' : '12%']);
  const contentY = useTransform(scrollYProgress, [0, 1], [0, reduce ? 0 : 120]);
  const contentOpacity = useTransform(scrollYProgress, [0, 0.65], [1, 0]);

  return (
    <section
      id="home"
      ref={ref}
      aria-label="Introduction"
      className="relative isolate flex min-h-[100svh] w-full items-end overflow-hidden bg-[#14152E] text-white"
    >
      {/* Media layer (subtle parallax) */}
      <motion.div style={{ y: mediaY }} className="absolute inset-0 -z-10 will-change-transform">
        <HeroBackdrop />
        <HeroVideo playing={!motionPaused} onAvailable={setHasVideo} />
      </motion.div>

      {/* Brand overlay – navy depth so text stays readable, warm brand glow */}
      <div aria-hidden className="pointer-events-none absolute inset-0 -z-10">
        <div className="absolute inset-0 bg-gradient-to-t from-[#14152E] via-[#14152E]/45 to-[#14152E]/10" />
        <div className="absolute inset-0 bg-gradient-to-r from-[#14152E]/80 via-[#14152E]/30 to-transparent" />
        <div className="absolute inset-x-0 top-0 h-44 bg-gradient-to-b from-[#14152E]/75 to-transparent" />
        <div className="landing-aurora absolute -bottom-48 -left-48 size-[40rem] rounded-full bg-[var(--brand-red)]/22 blur-[150px]" />
        <div className="landing-aurora-alt absolute -right-40 top-1/4 size-[30rem] rounded-full bg-[var(--brand-orange)]/12 blur-[140px]" />
        <div className="landing-noise absolute inset-0 opacity-[0.06] mix-blend-overlay" />
      </div>

      <motion.div
        style={{ y: contentY, opacity: contentOpacity }}
        className="mx-auto w-full max-w-[1320px] px-5 pb-24 pt-32 sm:px-8 sm:pb-28 lg:pb-32"
      >
        <div>
          {/* Tag */}
          <motion.div
            initial={{ opacity: 0, y: reduce ? 0 : 14 }}
            animate={{ opacity: 1, y: 0 }}
            transition={{ duration: 0.8, ease: EASE_OUT, delay: 0.45 }}
            className="mb-6 inline-flex items-center gap-3 rounded-full border border-white/15 bg-white/[0.06] py-1.5 pl-2 pr-4 text-xs font-medium text-white/80 backdrop-blur-md sm:mb-7"
          >
            <span className="relative flex size-5 items-center justify-center rounded-full bg-[var(--brand-orange)]/20">
              <span className="absolute inline-flex size-full animate-ping rounded-full bg-[var(--brand-orange)]/40 motion-reduce:animate-none" />
              <span className="relative size-2 rounded-full bg-[var(--brand-orange)]" />
            </span>
            Humanitarian crisis coordination platform
          </motion.div>

          {/* Headline: stable first part, rotating last word */}
          <h1 className="font-heading text-[clamp(2.75rem,8.6vw,7rem)] font-semibold leading-[0.98] tracking-[-0.035em]">
            <span className="sr-only">Connecting communities, volunteers, humanity and hope.</span>
            <span aria-hidden className="block">
              <SplitWords text="Connecting" immediate delay={0.6} />
            </span>
            <motion.span
              aria-hidden
              className="block"
              initial={{ opacity: 0, y: reduce ? 0 : 40 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: 1, ease: EASE_OUT, delay: 0.85 }}
            >
              <RotatingWord paused={paused} />
            </motion.span>
          </h1>

          <div className="mt-7 lg:mt-9">
            <motion.p
              initial={{ opacity: 0, y: reduce ? 0 : 22 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: 1, ease: EASE_OUT, delay: 1.2 }}
              className="max-w-xl text-base leading-relaxed text-white/80 sm:text-lg"
            >
              Bringing communities, volunteers, and relief organizations together to deliver faster, smarter, and more
              effective disaster response.
            </motion.p>

            <motion.div
              initial={{ opacity: 0, y: reduce ? 0 : 22 }}
              animate={{ opacity: 1, y: 0 }}
              transition={{ duration: 1, ease: EASE_OUT, delay: 1.4 }}
              className="mt-9 flex flex-col gap-3 sm:flex-row"
            >
              <Magnetic>
                <CtaLink href={ROUTES.getHelp} icon={<LifeBuoy className="size-5" />} className="w-full sm:w-auto">
                  Get Help
                </CtaLink>
              </Magnetic>
              <Magnetic>
                <CtaLink
                  href={ROUTES.volunteer}
                  variant="glass"
                  icon={<HeartHandshake className="size-5" />}
                  className="w-full sm:w-auto"
                >
                  Join as a Volunteer
                </CtaLink>
              </Magnetic>
            </motion.div>
          </div>
        </div>
      </motion.div>

      {/* Footage credit */}
      {hasVideo && (
        <motion.p
          initial={{ opacity: 0 }}
          animate={{ opacity: 1 }}
          transition={{ delay: 2 }}
          className="absolute bottom-6 left-5 text-[10px] text-white/45 sm:left-8"
        >
          {HERO_MEDIA.credit}
        </motion.p>
      )}

      {/* Scroll indicator */}
      <motion.button
        type="button"
        onClick={() => scrollToSection('about')}
        initial={{ opacity: 0 }}
        animate={{ opacity: 1 }}
        transition={{ duration: 1, delay: 1.9 }}
        className="group absolute bottom-6 left-1/2 hidden -translate-x-1/2 flex-col items-center gap-2.5 text-[10px] font-semibold uppercase tracking-[0.3em] text-white/55 transition-colors hover:text-white sm:flex"
        aria-label="Scroll to About section"
      >
        Scroll
        <span className="relative flex h-9 w-5.5 justify-center rounded-full border border-white/30 pt-1.5 transition-colors group-hover:border-white/60">
          <span className="landing-scroll-dot size-1 rounded-full bg-[var(--brand-orange)]" />
        </span>
      </motion.button>

      {/* Pause / play all hero motion (WCAG 2.2.2) */}
      <motion.button
        type="button"
        onClick={() => setMotionPaused((p) => !p)}
        initial={{ opacity: 0 }}
        animate={{ opacity: 1 }}
        transition={{ delay: 2 }}
        aria-pressed={motionPaused}
        aria-label={motionPaused ? 'Play hero video and animations' : 'Pause hero video and animations'}
        className={cn(
          'absolute bottom-5 right-5 grid size-10 place-items-center rounded-full bg-white/10 text-white/80 ring-1 ring-inset ring-white/20 backdrop-blur-md transition hover:bg-white/20 hover:text-white sm:right-8',
        )}
      >
        {motionPaused ? <Play className="size-4" /> : <Pause className="size-4" />}
      </motion.button>
    </section>
  );
}
