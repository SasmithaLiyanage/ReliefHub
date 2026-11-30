'use client';

import { AnimatePresence, motion } from 'motion/react';
import { useId, useRef, useState } from 'react';
import { ChevronsLeftRight } from 'lucide-react';
import { cn } from '@/lib/utils';
import { EASE_OUT } from './config';
import { RECOVERY_PAIRS } from './gallery';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

/**
 * "From flood to recovery" – the same places photographed during a flood and after it.
 * A before/after comparison: drag the handle, click anywhere, or use the arrow keys.
 */
export function RecoverySection() {
  const uid = useId();
  const [active, setActive] = useState(0);
  const [pos, setPos] = useState(50);
  const frame = useRef<HTMLDivElement>(null);
  const dragging = useRef(false);
  const pair = RECOVERY_PAIRS[active];

  const setFromClient = (clientX: number) => {
    const r = frame.current?.getBoundingClientRect();
    if (!r) return;
    setPos(Math.min(100, Math.max(0, ((clientX - r.left) / r.width) * 100)));
  };

  return (
    <section
      id="recovery"
      aria-labelledby={`${uid}-heading`}
      className="relative overflow-hidden bg-[var(--surface)] py-24 sm:py-32"
    >
      <div
        aria-hidden
        className="pointer-events-none absolute -left-40 top-20 size-[36rem] rounded-full bg-[var(--brand-orange)]/[0.06] blur-3xl"
      />
      <div className="relative mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="grid gap-6 lg:grid-cols-12 lg:items-end">
          <div className="lg:col-span-7">
            <Eyebrow>From flood to recovery</Eyebrow>
            <h2
              id={`${uid}-heading`}
              className="mt-6 font-heading text-[clamp(2.2rem,4.6vw,4rem)] font-semibold leading-[1.04] tracking-[-0.03em] text-[var(--navy)]"
            >
              <SplitWords text="Response is only" />{' '}
              <SplitWords text="the first step." delay={0.2} wordClassName={() => 'brand-gradient-text'} />
            </h2>
          </div>
          <Reveal delay={0.2} className="lg:col-span-5">
            <p className="text-base leading-relaxed text-[var(--muted-text)] sm:text-lg">
              The same streets, during the flood and after the water receded. ReliefHub follows every request through
              to resolution, so communities can get back to everyday life.
            </p>
          </Reveal>
        </div>

        <Reveal delay={0.1} className="mt-12 sm:mt-14">
          {/* place selector */}
          <div role="tablist" aria-label="Choose a location" className="mb-5 flex flex-wrap gap-2">
            {RECOVERY_PAIRS.map((p, i) => (
              <button
                key={p.id}
                type="button"
                role="tab"
                id={`${uid}-tab-${p.id}`}
                aria-selected={i === active}
                aria-controls={`${uid}-panel`}
                onClick={() => {
                  setActive(i);
                  setPos(50);
                }}
                className={cn(
                  'relative h-10 rounded-full px-4 text-sm font-semibold transition-colors focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/50',
                  i === active ? 'text-white' : 'bg-white text-[var(--navy)]/75 ring-1 ring-inset ring-[var(--border-brand)] hover:text-[var(--navy)]',
                )}
              >
                {i === active && (
                  <motion.span
                    layoutId={`${uid}-pill`}
                    className="absolute inset-0 rounded-full bg-[var(--navy)]"
                    transition={{ type: 'spring', stiffness: 420, damping: 36 }}
                  />
                )}
                <span className="relative">{p.label}</span>
              </button>
            ))}
          </div>

          <div id={`${uid}-panel`} role="tabpanel" aria-labelledby={`${uid}-tab-${pair.id}`}>
            <div
              ref={frame}
              className="relative aspect-[4/3] w-full touch-pan-y select-none overflow-hidden rounded-[28px] bg-[#14152E] shadow-[0_40px_80px_-40px_rgba(34,35,74,0.55)] sm:aspect-[3/2]"
              onPointerDown={(e) => {
                dragging.current = true;
                (e.currentTarget as HTMLElement).setPointerCapture(e.pointerId);
                setFromClient(e.clientX);
              }}
              onPointerMove={(e) => dragging.current && setFromClient(e.clientX)}
              onPointerUp={() => (dragging.current = false)}
              onPointerCancel={() => (dragging.current = false)}
            >
              <AnimatePresence initial={false}>
                <motion.div
                  key={pair.id}
                  initial={{ opacity: 0 }}
                  animate={{ opacity: 1 }}
                  exit={{ opacity: 0 }}
                  transition={{ duration: 0.6, ease: EASE_OUT }}
                  className="absolute inset-0"
                >
                  {/* after (base layer) */}
                  {/* eslint-disable-next-line @next/next/no-img-element -- pre-optimised WebP with srcset (public/images/gallery) */}
                  <img
                    src={pair.after.src}
                    srcSet={pair.after.srcSet}
                    sizes="(min-width: 1320px) 1260px, 94vw"
                    width={pair.after.width}
                    height={pair.after.height}
                    alt={pair.after.alt}
                    loading="lazy"
                    decoding="async"
                    draggable={false}
                    className="absolute inset-0 h-full w-full object-cover"
                  />
                  {/* during the flood (revealed from the left) */}
                  {/* eslint-disable-next-line @next/next/no-img-element -- pre-optimised WebP with srcset (public/images/gallery) */}
                  <img
                    src={pair.during.src}
                    srcSet={pair.during.srcSet}
                    sizes="(min-width: 1320px) 1260px, 94vw"
                    width={pair.during.width}
                    height={pair.during.height}
                    alt={pair.during.alt}
                    loading="lazy"
                    decoding="async"
                    draggable={false}
                    className="absolute inset-0 h-full w-full object-cover"
                    style={{ clipPath: `inset(0 ${100 - pos}% 0 0)` }}
                  />
                </motion.div>
              </AnimatePresence>

              {/* labels */}
              <span className="pointer-events-none absolute left-4 top-4 rounded-full bg-[#14152E]/60 px-3 py-1.5 text-xs font-semibold text-white backdrop-blur-md sm:left-6 sm:top-6">
                During the flood
              </span>
              <span className="pointer-events-none absolute right-4 top-4 rounded-full bg-white/85 px-3 py-1.5 text-xs font-semibold text-[var(--navy)] backdrop-blur-md sm:right-6 sm:top-6">
                After recovery
              </span>

              {/* divider + handle */}
              <div aria-hidden className="pointer-events-none absolute inset-y-0 w-0.5 -translate-x-1/2 bg-white shadow-[0_0_18px_rgba(0,0,0,0.35)]" style={{ left: `${pos}%` }}>
                <span className="absolute left-1/2 top-1/2 grid size-12 -translate-x-1/2 -translate-y-1/2 place-items-center rounded-full bg-white text-[var(--navy)] shadow-[0_10px_30px_-8px_rgba(20,21,46,0.6)] ring-4 ring-white/30">
                  <ChevronsLeftRight className="size-5" />
                </span>
              </div>

              {/* keyboard / screen-reader control */}
              <input
                type="range"
                min={0}
                max={100}
                value={Math.round(pos)}
                onChange={(e) => setPos(Number(e.target.value))}
                aria-label={`Compare ${pair.label.toLowerCase()} during the flood and after recovery`}
                aria-valuetext={`${Math.round(pos)}% showing during the flood`}
                className="peer absolute inset-0 h-full w-full cursor-ew-resize opacity-0"
              />
              <span
                aria-hidden
                className="pointer-events-none absolute inset-0 rounded-[28px] ring-0 ring-[var(--brand-orange)]/60 peer-focus-visible:ring-4"
              />
            </div>
            <p className="mt-4 text-sm text-[var(--muted-text)]" aria-live="polite">
              {pair.caption}
            </p>
          </div>
        </Reveal>
      </div>
    </section>
  );
}
