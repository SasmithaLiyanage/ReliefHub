'use client';

import Link from 'next/link';
import { useCallback, useState, type ReactNode } from 'react';
import { ArrowUpRight } from 'lucide-react';
import { cn } from '@/lib/utils';
import { BRAND_LOGO_SRC } from './config';

/* ─── Brand logo: existing asset + the ReliefHub wordmark ───────────────── */

export function BrandLogo({ tone = 'light', className }: { tone?: 'light' | 'dark'; className?: string }) {
  const [imgOk, setImgOk] = useState(true);
  // The image can fail before hydration (onError missed) – check on mount too.
  const checkImg = useCallback((img: HTMLImageElement | null) => {
    if (img && img.complete && img.naturalWidth === 0) setImgOk(false);
  }, []);
  return (
    <span className={cn('group/logo inline-flex items-center gap-2.5', className)}>
      {imgOk ? (
        // eslint-disable-next-line @next/next/no-img-element
        <img
          ref={checkImg}
          src={BRAND_LOGO_SRC}
          alt=""
          aria-hidden
          width={32}
          height={32}
          className="size-8 rounded-[9px] object-contain shadow-[0_6px_18px_-8px_rgba(229,32,32,0.65)]"
          onError={() => setImgOk(false)}
        />
      ) : (
        <span
          aria-hidden
          className="relative grid size-8 place-items-center overflow-hidden rounded-[10px] brand-gradient shadow-[0_6px_20px_-6px_rgba(229,32,32,0.6)]"
        >
          <svg
            viewBox="0 0 24 24"
            className="size-4.5 text-white"
            fill="none"
            stroke="currentColor"
            strokeWidth={2.4}
            strokeLinecap="round"
          >
            <path d="M12 5v14M5 12h14" />
          </svg>
        </span>
      )}
      <span
        className={cn(
          'font-heading text-xl font-bold tracking-tight',
          tone === 'light' ? 'text-white' : 'text-[var(--navy)]',
        )}
      >
        Relief<span className="text-[var(--brand-orange)]">Hub</span>
      </span>
    </span>
  );
}

/* ─── CTA link: gradient / glass / outline variants with shine + arrow ─── */

type CtaVariant = 'primary' | 'glass' | 'navy' | 'outline' | 'light';

const variants: Record<CtaVariant, string> = {
  primary:
    'brand-gradient text-white shadow-[0_14px_40px_-12px_rgba(229,32,32,0.65)] hover:shadow-[0_18px_50px_-10px_rgba(226,98,14,0.75)]',
  glass: 'bg-white/8 text-white ring-1 ring-inset ring-white/25 backdrop-blur-md hover:bg-white/14 hover:ring-white/45',
  light: 'bg-white text-[var(--navy)] shadow-[0_14px_40px_-14px_rgba(0,0,0,0.45)] hover:bg-[#FFF4EC]',
  navy: 'bg-[var(--navy)] text-white hover:bg-[#2c2d5c] shadow-[0_14px_36px_-14px_rgba(34,35,74,0.7)]',
  outline:
    'bg-transparent text-[var(--navy)] ring-1 ring-inset ring-[var(--navy)]/20 hover:ring-[var(--navy)]/50 hover:bg-[var(--navy)]/[0.03]',
};

export function CtaLink({
  href,
  children,
  variant = 'primary',
  icon,
  size = 'lg',
  className,
}: {
  href: string;
  children: ReactNode;
  variant?: CtaVariant;
  icon?: ReactNode;
  size?: 'md' | 'lg';
  className?: string;
}) {
  return (
    <Link
      href={href}
      className={cn(
        'group/cta relative isolate inline-flex items-center justify-center gap-2.5 overflow-hidden rounded-full font-semibold tracking-[-0.01em]',
        'transition-[transform,box-shadow,background-color] duration-300 ease-out hover:-translate-y-0.5 active:translate-y-0 active:scale-[0.97]',
        'focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)] focus-visible:ring-offset-2 focus-visible:ring-offset-transparent',
        size === 'lg' ? 'h-14 px-7 text-[15px]' : 'h-11 px-5 text-sm',
        variants[variant],
        className,
      )}
    >
      {/* light sweep */}
      <span
        aria-hidden
        className="pointer-events-none absolute inset-y-0 -left-1/2 -z-0 w-1/3 -skew-x-12 bg-gradient-to-r from-transparent via-white/35 to-transparent opacity-0 transition-all duration-700 group-hover/cta:left-[120%] group-hover/cta:opacity-100"
      />
      {icon && (
        <span className="relative z-10 transition-transform duration-300 group-hover/cta:scale-110">{icon}</span>
      )}
      <span className="relative z-10">{children}</span>
      <span className="relative z-10 grid size-6 place-items-center overflow-hidden rounded-full bg-current/15">
        <ArrowUpRight className="size-3.5 transition-transform duration-300 group-hover/cta:-translate-y-[120%] group-hover/cta:translate-x-[120%]" />
        <ArrowUpRight className="absolute size-3.5 -translate-x-[120%] translate-y-[120%] transition-transform duration-300 group-hover/cta:translate-x-0 group-hover/cta:translate-y-0" />
      </span>
    </Link>
  );
}
