'use client';

import Link from 'next/link';
import { motion } from 'motion/react';
import { ArrowUp, ArrowUpRight, LifeBuoy, LogIn, Phone, UserPlus } from 'lucide-react';
import { BrandLogo } from './brand-ui';
import { COPYRIGHT_YEAR, DISASTER_HOTLINE, EASE_OUT, NAV_SECTIONS, ROUTES } from './config';
import { scrollToSection } from './landing-nav';

const COLUMNS = [
  {
    title: 'Platform',
    links: [
      { label: 'Command Center', href: ROUTES.dashboard },
      { label: 'Request Aid', href: ROUTES.getHelp },
      { label: 'Find Shelters', href: ROUTES.shelters },
      { label: 'Logistics & Depots', href: ROUTES.resources },
      { label: 'Volunteer Ops', href: ROUTES.volunteers },
    ],
  },
  {
    title: 'Trust & Partners',
    links: [
      { label: 'AI Ethics & Governance', href: ROUTES.aiGovernance },
      { label: 'Partner Organisations', href: ROUTES.partners },
      { label: 'Donors & Transparency', href: ROUTES.donors },
      { label: 'Communications', href: ROUTES.communications },
      { label: 'Analytics', href: ROUTES.analytics },
    ],
  },
];

function FooterLink({ href, children }: { href: string; children: React.ReactNode }) {
  return (
    <Link
      href={href}
      className="group inline-flex items-center gap-1.5 text-sm text-white/60 transition-colors hover:text-white"
    >
      <span className="relative">
        {children}
        <span className="absolute -bottom-0.5 left-0 h-px w-full origin-right scale-x-0 bg-[var(--brand-orange)] transition-transform duration-500 group-hover:origin-left group-hover:scale-x-100" />
      </span>
      <ArrowUpRight className="size-3 -translate-x-1 opacity-0 transition-all duration-300 group-hover:translate-x-0 group-hover:opacity-100" />
    </Link>
  );
}

export function LandingFooter() {
  return (
    <footer id="contact" className="relative scroll-mt-20 overflow-hidden bg-[#0F1026] text-white">
      <div
        aria-hidden
        className="pointer-events-none absolute inset-x-0 top-0 h-px bg-gradient-to-r from-transparent via-white/15 to-transparent"
      />

      {/* Contact band */}
      <div className="mx-auto grid max-w-[1320px] gap-10 px-5 pb-16 pt-20 sm:px-8 lg:grid-cols-12 lg:pt-28">
        <div className="lg:col-span-5">
          <span className="text-[11px] font-semibold uppercase tracking-[0.28em] text-[#F5A26A]">Contact</span>
          <h2 className="mt-5 font-heading text-[clamp(2rem,4vw,3.25rem)] font-semibold leading-[1.05] tracking-[-0.03em]">
            Need help, or ready to help?
          </h2>
          <p className="mt-4 max-w-md text-sm leading-relaxed text-white/55">
            Reach the right place fast. In an emergency, always call the national disaster hotline first.
          </p>
        </div>
        <div className="grid gap-3 sm:grid-cols-2 lg:col-span-7">
          {[
            {
              icon: Phone,
              title: `Disaster hotline ${DISASTER_HOTLINE}`,
              sub: 'Immediate emergencies',
              href: `tel:${DISASTER_HOTLINE}`,
              external: true,
            },
            { icon: LifeBuoy, title: 'Request assistance', sub: 'Citizen portal', href: ROUTES.getHelp },
            { icon: UserPlus, title: 'Create an account', sub: 'Citizens & volunteers', href: ROUTES.getStarted },
            { icon: LogIn, title: 'Sign in', sub: 'Responders & partners', href: ROUTES.login },
          ].map((c, i) => {
            const inner = (
              <>
                <span className="grid size-11 shrink-0 place-items-center rounded-xl bg-white/[0.06] text-[var(--brand-orange)] transition-all duration-500 group-hover:bg-[var(--brand-orange)] group-hover:text-white">
                  <c.icon className="size-5" />
                </span>
                <span className="flex-1">
                  <span className="block font-heading text-[15px] font-semibold">{c.title}</span>
                  <span className="block text-xs text-white/50">{c.sub}</span>
                </span>
                <ArrowUpRight className="size-4 text-white/30 transition-all duration-300 group-hover:-translate-y-0.5 group-hover:translate-x-0.5 group-hover:text-white" />
              </>
            );
            const cls =
              'group flex items-center gap-4 rounded-2xl border border-white/10 bg-white/[0.02] p-4 transition-all duration-500 hover:-translate-y-0.5 hover:border-white/20 hover:bg-white/[0.05]';
            return (
              <motion.div
                key={c.title}
                initial={{ opacity: 0, y: 16 }}
                whileInView={{ opacity: 1, y: 0 }}
                viewport={{ once: true }}
                transition={{ duration: 0.7, ease: EASE_OUT, delay: i * 0.07 }}
              >
                {c.external ? (
                  <a href={c.href} className={cls}>
                    {inner}
                  </a>
                ) : (
                  <Link href={c.href} className={cls}>
                    {inner}
                  </Link>
                )}
              </motion.div>
            );
          })}
        </div>
      </div>

      {/* Link columns */}
      <div className="mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="grid gap-10 border-t border-white/10 py-14 sm:grid-cols-2 lg:grid-cols-12">
          <div className="lg:col-span-5">
            <BrandLogo />
            <p className="mt-4 max-w-sm text-sm leading-relaxed text-white/50">
              Real-time crisis coordination, intelligent request triage, resource allocation and field response
              operations.
            </p>
          </div>
          <nav aria-label="Sections" className="lg:col-span-2">
            <h3 className="text-xs font-semibold uppercase tracking-[0.2em] text-white/40">Explore</h3>
            <ul className="mt-5 grid gap-3">
              {NAV_SECTIONS.map((s) => (
                <li key={s.id}>
                  <a
                    href={`#${s.id}`}
                    onClick={(e) => {
                      e.preventDefault();
                      scrollToSection(s.id);
                    }}
                    className="group inline-flex text-sm text-white/60 transition-colors hover:text-white"
                  >
                    <span className="relative">
                      {s.label}
                      <span className="absolute -bottom-0.5 left-0 h-px w-full origin-right scale-x-0 bg-[var(--brand-orange)] transition-transform duration-500 group-hover:origin-left group-hover:scale-x-100" />
                    </span>
                  </a>
                </li>
              ))}
            </ul>
          </nav>
          {COLUMNS.map((col) => (
            <nav key={col.title} aria-label={col.title} className="lg:col-span-2 lg:last:col-span-3">
              <h3 className="text-xs font-semibold uppercase tracking-[0.2em] text-white/40">{col.title}</h3>
              <ul className="mt-5 grid gap-3">
                {col.links.map((l) => (
                  <li key={l.label}>
                    <FooterLink href={l.href}>{l.label}</FooterLink>
                  </li>
                ))}
              </ul>
            </nav>
          ))}
        </div>
      </div>

      {/* Giant wordmark */}
      <div aria-hidden className="relative mx-auto max-w-[1400px] select-none overflow-hidden px-3">
        <motion.div
          initial={{ y: '40%', opacity: 0 }}
          whileInView={{ y: '0%', opacity: 1 }}
          viewport={{ once: true }}
          transition={{ duration: 1.4, ease: EASE_OUT }}
          className="group text-center font-heading text-[clamp(4.5rem,21vw,20rem)] font-bold leading-[0.8] tracking-[-0.06em]"
        >
          <span className="landing-wordmark">Relief</span>
          <span className="landing-wordmark landing-wordmark-accent">Hub</span>
        </motion.div>
      </div>

      <div className="mx-auto flex max-w-[1320px] flex-col-reverse items-center justify-between gap-4 border-t border-white/10 px-5 py-6 text-xs text-white/40 sm:flex-row sm:px-8">
        <span>© {COPYRIGHT_YEAR} ReliefHub. Humanitarian crisis coordination.</span>
        <button
          type="button"
          onClick={() => scrollToSection('home')}
          className="group inline-flex items-center gap-2 text-white/60 transition-colors hover:text-white"
        >
          Back to top
          <span className="grid size-8 place-items-center rounded-full border border-white/15 transition-all duration-300 group-hover:-translate-y-0.5 group-hover:border-[var(--brand-orange)] group-hover:bg-[var(--brand-orange)]">
            <ArrowUp className="size-3.5" />
          </span>
        </button>
      </div>
    </footer>
  );
}
