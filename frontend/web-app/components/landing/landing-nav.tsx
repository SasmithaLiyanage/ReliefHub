'use client';

import Link from 'next/link';
import { AnimatePresence, motion, useMotionValueEvent, useReducedMotion, useScroll } from 'motion/react';
import { useCallback, useEffect, useState } from 'react';
import { ArrowUpRight, Menu, Phone, X } from 'lucide-react';
import { cn } from '@/lib/utils';
import { BrandLogo, CtaLink } from './brand-ui';
import { DISASTER_HOTLINE, EASE_OUT, NAV_SECTIONS, ROUTES } from './config';

export function scrollToSection(id: string) {
  const el = document.getElementById(id);
  if (!el) return;
  const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  el.scrollIntoView({ behavior: reduce ? 'auto' : 'smooth', block: 'start' });
  history.replaceState(null, '', id === 'home' ? window.location.pathname : `#${id}`);
}

function useActiveSection() {
  const [active, setActive] = useState<string>('home');
  useEffect(() => {
    // The active item is the last nav section whose top has passed 40% of the
    // viewport, so sections in between (features, roles…) keep a sensible state.
    let frame = 0;
    const update = () => {
      frame = 0;
      const line = window.innerHeight * 0.4;
      let current: string = NAV_SECTIONS[0].id;
      for (const s of NAV_SECTIONS) {
        const el = document.getElementById(s.id);
        if (el && el.getBoundingClientRect().top <= line) current = s.id;
      }
      // Footer may never reach the line on tall screens – treat page bottom as Contact.
      if (window.innerHeight + window.scrollY >= document.documentElement.scrollHeight - 4) current = 'contact';
      setActive(current);
    };
    const onScroll = () => {
      if (!frame) frame = requestAnimationFrame(update);
    };
    update();
    window.addEventListener('scroll', onScroll, { passive: true });
    window.addEventListener('resize', onScroll);
    return () => {
      cancelAnimationFrame(frame);
      window.removeEventListener('scroll', onScroll);
      window.removeEventListener('resize', onScroll);
    };
  }, []);
  return active;
}

export function LandingNav() {
  const reduce = useReducedMotion();
  const { scrollY } = useScroll();
  const [scrolled, setScrolled] = useState(false);
  const [open, setOpen] = useState(false);
  const active = useActiveSection();

  // The bar stays fixed and still; only its background changes once scrolled.
  useMotionValueEvent(scrollY, 'change', (y) => setScrolled(y > 40));

  // Lock scroll + Escape to close for the mobile menu.
  useEffect(() => {
    if (!open) return;
    const prev = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && setOpen(false);
    window.addEventListener('keydown', onKey);
    return () => {
      document.body.style.overflow = prev;
      window.removeEventListener('keydown', onKey);
    };
  }, [open]);

  const go = useCallback((id: string) => {
    setOpen((wasOpen) => {
      // When the mobile menu is open, wait for it to release the scroll lock.
      window.setTimeout(() => scrollToSection(id), wasOpen ? 320 : 0);
      return false;
    });
  }, []);

  return (
    <>
      <header className="fixed inset-x-0 top-0 z-50 px-3 pt-3 sm:px-5 sm:pt-4">
        <nav
          aria-label="Primary"
          className={cn(
            'mx-auto flex h-16 max-w-[1320px] items-center justify-between rounded-2xl px-4 transition-[background-color,box-shadow,backdrop-filter,border-color] duration-500 sm:px-5',
            'border',
            scrolled || open
              ? 'border-white/10 bg-[#14152E]/72 shadow-[0_20px_50px_-20px_rgba(10,10,30,0.6)] backdrop-blur-xl backdrop-saturate-150'
              : 'border-transparent bg-transparent',
          )}
        >
          <Link
            href="/"
            aria-label="ReliefHub home"
            onClick={(e) => {
              e.preventDefault();
              go('home');
            }}
          >
            <BrandLogo />
          </Link>

          {/* Desktop links */}
          <ul className="hidden items-center gap-1 lg:flex">
            {NAV_SECTIONS.map((s) => {
              const isActive = active === s.id;
              return (
                <li key={s.id}>
                  <a
                    href={`#${s.id}`}
                    onClick={(e) => {
                      e.preventDefault();
                      go(s.id);
                    }}
                    aria-current={isActive ? 'true' : undefined}
                    className={cn(
                      'group relative block px-3.5 py-2 text-sm font-medium transition-colors duration-300',
                      isActive ? 'text-white' : 'text-white/65 hover:text-white',
                    )}
                  >
                    {s.label}
                    {/* hover underline */}
                    <span className="absolute inset-x-3.5 -bottom-0.5 h-px origin-right scale-x-0 bg-white/40 transition-transform duration-500 ease-out group-hover:origin-left group-hover:scale-x-100" />
                    {/* active underline (shared layout) */}
                    <span
                      className={cn(
                        'absolute inset-x-3.5 -bottom-0.5 h-[2px] rounded-full brand-gradient transition-opacity duration-300',
                        isActive ? 'opacity-100' : 'opacity-0',
                      )}
                    />
                  </a>
                </li>
              );
            })}
          </ul>

          <div className="flex items-center gap-2">
            <Link
              href={ROUTES.login}
              className="hidden rounded-full px-4 py-2 text-sm font-semibold text-white/80 transition-colors hover:bg-white/10 hover:text-white sm:inline-flex"
            >
              Login
            </Link>
            <CtaLink href={ROUTES.getStarted} size="md" className="hidden sm:inline-flex">
              Get Started
            </CtaLink>
            <button
              type="button"
              onClick={() => setOpen((v) => !v)}
              aria-expanded={open}
              aria-controls="mobile-menu"
              aria-label={open ? 'Close menu' : 'Open menu'}
              className="relative grid size-11 place-items-center rounded-full text-white ring-1 ring-inset ring-white/20 transition-colors hover:bg-white/10 lg:hidden"
            >
              <AnimatePresence initial={false} mode="wait">
                <motion.span
                  key={open ? 'x' : 'menu'}
                  initial={{ opacity: 0 }}
                  animate={{ opacity: 1 }}
                  exit={{ opacity: 0 }}
                  transition={{ duration: 0.2 }}
                >
                  {open ? <X className="size-5" /> : <Menu className="size-5" />}
                </motion.span>
              </AnimatePresence>
            </button>
          </div>
        </nav>
      </header>

      {/* Mobile menu */}
      <AnimatePresence>
        {open && (
          <motion.div
            id="mobile-menu"
            role="dialog"
            aria-modal="true"
            aria-label="Site menu"
            initial={{ clipPath: 'circle(0% at calc(100% - 44px) 44px)' }}
            animate={{ clipPath: 'circle(150% at calc(100% - 44px) 44px)' }}
            exit={{ clipPath: 'circle(0% at calc(100% - 44px) 44px)' }}
            transition={{ duration: reduce ? 0 : 0.7, ease: EASE_OUT }}
            className="fixed inset-0 z-40 flex flex-col overflow-y-auto bg-[#14152E] px-6 pb-10 pt-28 lg:hidden"
          >
            <div
              aria-hidden
              className="pointer-events-none absolute -right-24 top-1/3 size-80 rounded-full bg-[var(--brand-orange)]/25 blur-[100px]"
            />
            <ul className="relative flex flex-col">
              {NAV_SECTIONS.map((s, i) => (
                <motion.li
                  key={s.id}
                  initial={{ opacity: 0, y: 24 }}
                  animate={{ opacity: 1, y: 0 }}
                  exit={{ opacity: 0, y: 12, transition: { duration: 0.15 } }}
                  transition={{ duration: 0.6, ease: EASE_OUT, delay: 0.15 + i * 0.06 }}
                  className="border-b border-white/10"
                >
                  <a
                    href={`#${s.id}`}
                    onClick={(e) => {
                      e.preventDefault();
                      go(s.id);
                    }}
                    className="group flex items-center justify-between py-5 font-heading text-3xl font-semibold text-white"
                  >
                    <span className="flex items-baseline gap-4">
                      <span className="text-xs font-medium text-white/40 tabular-nums">0{i + 1}</span>
                      <span className={cn(active === s.id && 'brand-gradient-text')}>{s.label}</span>
                    </span>
                    <ArrowUpRight className="size-6 text-white/40 transition-all group-hover:rotate-45 group-hover:text-[var(--brand-orange)]" />
                  </a>
                </motion.li>
              ))}
            </ul>
            <motion.div
              initial={{ opacity: 0, y: 20 }}
              animate={{ opacity: 1, y: 0 }}
              exit={{ opacity: 0 }}
              transition={{ duration: 0.6, ease: EASE_OUT, delay: 0.5 }}
              className="relative mt-10 flex flex-col gap-3"
            >
              <CtaLink href={ROUTES.getStarted} className="w-full">
                Get Started
              </CtaLink>
              <CtaLink href={ROUTES.login} variant="glass" className="w-full">
                Login
              </CtaLink>
              <a href={`tel:${DISASTER_HOTLINE}`} className="mt-4 inline-flex items-center gap-2 text-sm text-white/60">
                <Phone className="size-4 text-[var(--brand-orange)]" />
                Disaster hotline <strong className="text-white">{DISASTER_HOTLINE}</strong>
              </a>
            </motion.div>
          </motion.div>
        )}
      </AnimatePresence>
    </>
  );
}
