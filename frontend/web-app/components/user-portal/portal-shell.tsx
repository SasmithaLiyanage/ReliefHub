'use client';

import Link from 'next/link';
import { usePathname, useRouter } from 'next/navigation';
import { AnimatePresence, motion } from 'motion/react';
import { useEffect, useRef, useState, useSyncExternalStore, type FormEvent, type ReactNode } from 'react';
import {
  ArrowLeftRight,
  BriefcaseBusiness,
  CalendarClock,
  ChevronsLeft,
  ClipboardList,
  Compass,
  Inbox,
  ListChecks,
  Trophy,
  ExternalLink,
  HandHeart,
  Home,
  LayoutDashboard,
  LifeBuoy,
  LogIn,
  LogOut,
  Menu,
  Phone,
  Search,
  UserCircle,
  UserPlus,
  X,
  type LucideIcon,
} from 'lucide-react';
import { useAuth } from '@/lib/auth';
import { cn } from '@/lib/utils';
import { BrandLogo } from '@/components/landing/brand-ui';
import { BRAND_LOGO_SRC } from '@/components/landing/config';
import { DISASTER_HOTLINE, EASE_OUT } from '@/components/landing/config';
import {
  DropdownMenu,
  DropdownMenuContent,
  DropdownMenuGroup,
  DropdownMenuItem,
  DropdownMenuSeparator,
  DropdownMenuTrigger,
} from '@/components/ui/dropdown-menu';
import { ApiError } from '@/lib/api/user-portal';
import { useMyRequests, useProfile, useRealSession, useVolunteerStatus } from './queries';
import { initials, isActiveRequest } from './status';

/* ─── Navigation (only features the API supports) ───────────────────────── */

type NavItem = {
  href: string;
  label: string;
  icon: LucideIcon;
  match: (p: string) => boolean;
  badge?: 'activeRequests' | 'invitations';
};

/** Which signed-in area the shell is rendering: the personal dashboard or the Volunteer Workplace. */
export type PortalArea = 'citizen' | 'volunteer';

export const PORTAL_NAV: NavItem[] = [
  { href: '/citizen', label: 'Overview', icon: LayoutDashboard, match: (p) => p === '/citizen' },
  {
    href: '/citizen/requests',
    label: 'My Requests',
    icon: ClipboardList,
    match: (p) => p.startsWith('/citizen/requests') && p !== '/citizen/requests/new',
    badge: 'activeRequests',
  },
  {
    href: '/citizen/requests/new',
    label: 'Request Assistance',
    icon: LifeBuoy,
    match: (p) => p === '/citizen/requests/new',
  },
  {
    href: '/citizen/volunteer',
    label: 'Volunteering',
    icon: HandHeart,
    match: (p) => p.startsWith('/citizen/volunteer'),
  },
  {
    href: '/volunteer/workplace',
    label: 'Volunteer Workplace',
    icon: BriefcaseBusiness,
    match: (p) => p.startsWith('/volunteer'),
  },
  { href: '/citizen/shelters', label: 'Find Shelters', icon: Home, match: (p) => p.startsWith('/citizen/shelters') },
  { href: '/citizen/profile', label: 'My Profile', icon: UserCircle, match: (p) => p.startsWith('/citizen/profile') },
];

const W = '/volunteer/workplace';

/** Volunteer Workplace navigation – only sections the API supports. */
export const WORKPLACE_NAV: NavItem[] = [
  { href: W, label: 'Overview', icon: LayoutDashboard, match: (p) => p === W },
  {
    href: `${W}/opportunities`,
    label: 'Available Opportunities',
    icon: Compass,
    match: (p) => p.startsWith(`${W}/opportunities`),
  },
  { href: `${W}/assignments`, label: 'My Assignments', icon: ListChecks, match: (p) => p.startsWith(`${W}/assignments`) },
  {
    href: `${W}/invitations`,
    label: 'Invitations',
    icon: Inbox,
    match: (p) => p.startsWith(`${W}/invitations`),
    badge: 'invitations',
  },
  { href: `${W}/contributions`, label: 'My Contributions', icon: Trophy, match: (p) => p.startsWith(`${W}/contributions`) },
  { href: `${W}/profile`, label: 'Volunteer Profile', icon: UserCircle, match: (p) => p.startsWith(`${W}/profile`) },
  {
    href: `${W}/availability`,
    label: 'Availability Settings',
    icon: CalendarClock,
    match: (p) => p.startsWith(`${W}/availability`),
  },
];

const AREA = {
  citizen: { nav: PORTAL_NAV, section: 'My ReliefHub', switchTo: { href: W, label: 'Volunteer Workplace' } },
  volunteer: { nav: WORKPLACE_NAV, section: 'Volunteer Workplace', switchTo: { href: '/citizen', label: 'My Dashboard' } },
} as const;

type Badges = { activeRequests?: number; invitations?: number };

/* ─── Collapsed-sidebar preference (per browser) ────────────────────────── */

const COLLAPSE_KEY = 'rh_portal_sidebar_collapsed';
const collapseListeners = new Set<() => void>();
const collapseStore = {
  get: () => {
    try {
      return localStorage.getItem(COLLAPSE_KEY) === '1';
    } catch {
      return false;
    }
  },
  set: (v: boolean) => {
    try {
      localStorage.setItem(COLLAPSE_KEY, v ? '1' : '0');
    } catch {
      /* storage unavailable */
    }
    collapseListeners.forEach((l) => l());
  },
  subscribe: (l: () => void) => {
    collapseListeners.add(l);
    return () => collapseListeners.delete(l);
  },
};

/* ─── Sidebar ───────────────────────────────────────────────────────────── */

function NavLinks({
  collapsed,
  onNavigate,
  badges,
  area,
}: {
  collapsed: boolean;
  onNavigate?: () => void;
  badges: Badges;
  area: PortalArea;
}) {
  const pathname = usePathname();
  return (
    <ul className="space-y-1">
      {AREA[area].nav.map((item) => {
        const active = item.match(pathname);
        const count = item.badge ? badges[item.badge] : undefined;
        return (
          <li key={item.href}>
            <Link
              href={item.href}
              onClick={onNavigate}
              aria-current={active ? 'page' : undefined}
              title={collapsed ? item.label : undefined}
              className={cn(
                'group relative flex h-11 items-center gap-3 rounded-xl px-3 text-sm font-medium outline-none transition-colors duration-200',
                'focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/60',
                active ? 'text-white' : 'text-white/60 hover:bg-white/[0.06] hover:text-white',
                collapsed && 'justify-center px-0',
              )}
            >
              {active && (
                <motion.span
                  layoutId="portal-nav-active"
                  className="absolute inset-0 rounded-xl brand-gradient shadow-[0_10px_24px_-12px_rgba(229,32,32,0.8)]"
                  transition={{ type: 'spring', stiffness: 420, damping: 36 }}
                />
              )}
              <item.icon
                className={cn(
                  'relative size-[18px] shrink-0 transition-transform duration-300',
                  !active && 'group-hover:scale-110',
                )}
              />
              {!collapsed && <span className="relative truncate">{item.label}</span>}
              {!!count && (
                <span
                  className={cn(
                    'relative grid min-w-5 place-items-center rounded-full px-1.5 text-[11px] font-semibold tabular-nums',
                    active ? 'bg-white/25 text-white' : 'bg-[var(--brand-orange)] text-white',
                    collapsed ? 'absolute right-1.5 top-1.5 h-4 min-w-4 px-1 text-[9px]' : 'ml-auto h-5',
                  )}
                  aria-label={item.badge === 'invitations' ? `${count} pending` : `${count} active`}
                >
                  {count}
                </span>
              )}
            </Link>
          </li>
        );
      })}
    </ul>
  );
}

/** Jump between the personal dashboard and the Volunteer Workplace (same account). */
function AreaSwitch({ area, collapsed, onNavigate }: { area: PortalArea; collapsed: boolean; onNavigate?: () => void }) {
  const to = AREA[area].switchTo;
  return (
    <Link
      href={to.href}
      onClick={onNavigate}
      title={collapsed ? `Switch to ${to.label}` : undefined}
      className={cn(
        'flex h-11 items-center gap-3 rounded-xl border border-white/10 px-3 text-sm font-medium text-white/70 transition-colors hover:bg-white/[0.06] hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/60',
        collapsed && 'justify-center px-0',
      )}
    >
      <ArrowLeftRight className="size-[18px] shrink-0 text-[var(--brand-orange)]" />
      {!collapsed && (
        <span className="truncate">
          <span className="sr-only">Switch to </span>
          {to.label}
        </span>
      )}
    </Link>
  );
}

function SidebarFooter({ collapsed }: { collapsed: boolean }) {
  if (collapsed) {
    return (
      <a
        href={`tel:${DISASTER_HOTLINE}`}
        title={`Emergency hotline ${DISASTER_HOTLINE}`}
        className="mx-auto grid size-11 place-items-center rounded-xl bg-white/[0.06] text-[var(--brand-orange)] transition-colors hover:bg-white/10"
      >
        <Phone className="size-[18px]" />
      </a>
    );
  }
  return (
    <div className="relative overflow-hidden rounded-2xl border border-white/10 bg-white/[0.04] p-4">
      <div aria-hidden className="absolute -right-8 -top-8 size-24 rounded-full bg-[var(--brand-red)]/30 blur-2xl" />
      <p className="relative text-xs font-medium text-white/60">In immediate danger?</p>
      <a
        href={`tel:${DISASTER_HOTLINE}`}
        className="relative mt-1 inline-flex items-center gap-2 font-heading text-lg font-semibold text-white"
      >
        <Phone className="size-4 text-[var(--brand-orange)]" />
        Call {DISASTER_HOTLINE}
      </a>
      <p className="relative mt-0.5 text-[11px] text-white/45">Disaster Management Centre</p>
    </div>
  );
}

function DesktopSidebar({ badges, area }: { badges: Badges; area: PortalArea }) {
  const collapsed = useSyncExternalStore(collapseStore.subscribe, collapseStore.get, () => false);
  return (
    <motion.aside
      animate={{ width: collapsed ? 84 : 272 }}
      transition={{ duration: 0.35, ease: EASE_OUT }}
      className="sticky top-0 z-30 hidden h-svh shrink-0 flex-col overflow-hidden bg-[#14152E] lg:flex"
      aria-label="Dashboard navigation"
    >
      <div aria-hidden className="landing-grid pointer-events-none absolute inset-0 opacity-[0.05]" />
      <div
        aria-hidden
        className="pointer-events-none absolute -bottom-32 -left-24 size-72 rounded-full bg-[var(--brand-red)]/20 blur-[90px]"
      />

      <div className={cn('relative flex h-[72px] items-center', collapsed ? 'justify-center' : 'justify-between px-5')}>
        <Link
          href="/"
          aria-label="ReliefHub website"
          className="rounded-lg focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/60"
        >
          {collapsed ? (
            // eslint-disable-next-line @next/next/no-img-element
            <img
              src={BRAND_LOGO_SRC}
              alt="ReliefHub"
              width={40}
              height={40}
              className="size-10 rounded-xl shadow-[0_6px_18px_-8px_rgba(229,32,32,0.65)]"
            />
          ) : (
            <BrandLogo />
          )}
        </Link>
      </div>

      <nav className="relative flex-1 overflow-y-auto px-3 pt-4" aria-label="Main">
        {!collapsed && (
          <p className="mb-2 px-3 text-[10px] font-semibold uppercase tracking-[0.2em] text-white/35">
            {AREA[area].section}
          </p>
        )}
        <NavLinks collapsed={collapsed} badges={badges} area={area} />
      </nav>

      <div className="relative space-y-3 p-3">
        {area === 'volunteer' && <AreaSwitch area={area} collapsed={collapsed} />}
        <SidebarFooter collapsed={collapsed} />
        <button
          type="button"
          onClick={() => collapseStore.set(!collapsed)}
          aria-label={collapsed ? 'Expand sidebar' : 'Collapse sidebar'}
          aria-expanded={!collapsed}
          className={cn(
            'flex h-10 w-full items-center gap-2 rounded-xl px-3 text-xs font-medium text-white/50 transition-colors hover:bg-white/[0.06] hover:text-white focus-visible:outline-none focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/60',
            collapsed && 'justify-center px-0',
          )}
        >
          <ChevronsLeft className={cn('size-4 transition-transform duration-300', collapsed && 'rotate-180')} />
          {!collapsed && 'Collapse'}
        </button>
      </div>
    </motion.aside>
  );
}

function MobileDrawer({
  open,
  onClose,
  badges,
  area,
}: {
  open: boolean;
  onClose: () => void;
  badges: Badges;
  area: PortalArea;
}) {
  const panelRef = useRef<HTMLDivElement>(null);

  useEffect(() => {
    if (!open) return;
    const prev = document.body.style.overflow;
    document.body.style.overflow = 'hidden';
    const onKey = (e: KeyboardEvent) => e.key === 'Escape' && onClose();
    window.addEventListener('keydown', onKey);
    panelRef.current?.querySelector<HTMLElement>('a')?.focus();
    return () => {
      document.body.style.overflow = prev;
      window.removeEventListener('keydown', onKey);
    };
  }, [open, onClose]);

  return (
    <AnimatePresence>
      {open && (
        <div className="fixed inset-0 z-50 lg:hidden">
          <motion.div
            className="absolute inset-0 bg-[#0F1026]/60 backdrop-blur-sm"
            initial={{ opacity: 0 }}
            animate={{ opacity: 1 }}
            exit={{ opacity: 0 }}
            onClick={onClose}
          />
          <motion.div
            ref={panelRef}
            role="dialog"
            aria-modal="true"
            aria-label="Dashboard navigation"
            initial={{ x: '-100%' }}
            animate={{ x: 0 }}
            exit={{ x: '-100%' }}
            transition={{ duration: 0.4, ease: EASE_OUT }}
            className="absolute inset-y-0 left-0 flex w-[min(86vw,320px)] flex-col overflow-hidden bg-[#14152E] shadow-2xl"
          >
            <div aria-hidden className="landing-grid pointer-events-none absolute inset-0 opacity-[0.05]" />
            <div className="relative flex h-16 items-center justify-between px-5">
              <BrandLogo />
              <button
                type="button"
                onClick={onClose}
                aria-label="Close menu"
                className="grid size-10 place-items-center rounded-full text-white/70 ring-1 ring-inset ring-white/15 hover:bg-white/10 hover:text-white"
              >
                <X className="size-5" />
              </button>
            </div>
            <nav className="relative flex-1 overflow-y-auto px-3 pt-3" aria-label="Main">
              <NavLinks collapsed={false} onNavigate={onClose} badges={badges} area={area} />
            </nav>
            <div className="relative space-y-3 p-3">
              {area === 'volunteer' && <AreaSwitch area={area} collapsed={false} onNavigate={onClose} />}
              <SidebarFooter collapsed={false} />
            </div>
          </motion.div>
        </div>
      )}
    </AnimatePresence>
  );
}

/* ─── Top bar ───────────────────────────────────────────────────────────── */

function TopBar({
  onMenu,
  name,
  email,
  area,
}: {
  onMenu: () => void;
  name?: string;
  email?: string;
  area: PortalArea;
}) {
  const router = useRouter();
  const { logout } = useAuth();
  const [query, setQuery] = useState('');
  const first = name?.split(' ')[0];

  const onSearch = (e: FormEvent) => {
    e.preventDefault();
    const q = query.trim();
    router.push(q ? `/citizen/requests?q=${encodeURIComponent(q)}` : '/citizen/requests');
  };

  const signOut = () => {
    logout();
    router.push('/login');
  };

  return (
    <header className="sticky top-0 z-20 border-b border-[var(--border-brand)] bg-white/80 backdrop-blur-xl backdrop-saturate-150">
      <div className="mx-auto flex h-16 max-w-[1240px] items-center gap-3 px-4 sm:h-[72px] sm:px-6 lg:px-10">
        <button
          type="button"
          onClick={onMenu}
          aria-label="Open menu"
          className="grid size-10 shrink-0 place-items-center rounded-xl text-[var(--navy)] ring-1 ring-inset ring-[var(--border-brand)] transition-colors hover:bg-[var(--surface)] lg:hidden"
        >
          <Menu className="size-5" />
        </button>

        <div className="min-w-0 flex-1 lg:flex-none">
          <p className="truncate text-xs text-[var(--muted-text)]">Welcome back{first ? ',' : ''}</p>
          <p className="truncate font-heading text-sm font-semibold text-[var(--navy)] sm:text-base">
            {first ?? (
              <span className="inline-block h-4 w-20 animate-pulse rounded bg-[var(--navy)]/[0.07] align-middle" />
            )}
          </p>
        </div>

        {area === 'volunteer' && (
          <span className="ml-auto hidden items-center gap-2 rounded-full border border-[var(--border-brand)] bg-[var(--surface)] px-3 py-1.5 text-xs font-semibold text-[var(--navy)]/75 md:inline-flex">
            <BriefcaseBusiness className="size-3.5 text-[var(--brand-orange)]" />
            Volunteer Workplace
          </span>
        )}
        <form
          onSubmit={onSearch}
          role="search"
          className={cn('relative ml-auto hidden w-full max-w-sm', area === 'citizen' && 'md:block')}
        >
          <label htmlFor="portal-search" className="sr-only">
            Search your requests
          </label>
          <Search className="pointer-events-none absolute left-3.5 top-1/2 size-4 -translate-y-1/2 text-[var(--muted-text)]" />
          <input
            id="portal-search"
            type="search"
            value={query}
            onChange={(e) => setQuery(e.target.value)}
            placeholder="Search your requests…"
            className="h-10 w-full rounded-xl border border-[var(--border-brand)] bg-[var(--surface)] pl-10 pr-3 text-sm text-[var(--navy)] outline-none transition-[background-color,border-color,box-shadow] placeholder:text-[var(--muted-text)]/80 hover:border-[var(--navy)]/20 focus:border-[var(--brand-orange)] focus:bg-white focus:ring-4 focus:ring-[var(--brand-orange)]/12"
          />
        </form>

        <Link
          href="/citizen/requests/new"
          className="hidden h-10 shrink-0 items-center gap-2 rounded-xl brand-gradient px-4 text-sm font-semibold text-white shadow-[0_10px_24px_-14px_rgba(229,32,32,0.8)] transition-transform hover:-translate-y-0.5 sm:inline-flex md:ml-0"
        >
          <LifeBuoy className="size-4" />
          <span className="hidden xl:inline">Request help</span>
        </Link>

        <DropdownMenu>
          <DropdownMenuTrigger
            className="group flex shrink-0 items-center gap-2.5 rounded-full p-1 pr-1 outline-none transition-colors hover:bg-[var(--surface)] focus-visible:ring-2 focus-visible:ring-[var(--brand-orange)]/40 sm:pr-3"
            aria-label="Account menu"
          >
            <span className="grid size-9 place-items-center rounded-full brand-gradient font-heading text-[13px] font-semibold text-white ring-2 ring-white">
              {name ? initials(name) : ''}
            </span>
            <span className="hidden max-w-[140px] truncate text-sm font-medium text-[var(--navy)] sm:block">
              {name}
            </span>
          </DropdownMenuTrigger>
          <DropdownMenuContent align="end" sideOffset={8} className="w-64 rounded-xl p-1.5">
            <div className="px-2.5 py-2">
              <p className="truncate text-sm font-semibold text-[var(--navy)]">{name}</p>
              <p className="truncate text-xs text-[var(--muted-text)]">{email}</p>
            </div>
            <DropdownMenuSeparator />
            <DropdownMenuGroup>
              <DropdownMenuItem onClick={() => router.push('/citizen/profile')} className="h-9 rounded-lg">
                <UserCircle /> My profile
              </DropdownMenuItem>
              <DropdownMenuItem onClick={() => router.push('/citizen')} className="h-9 rounded-lg">
                <LayoutDashboard /> My dashboard
              </DropdownMenuItem>
              <DropdownMenuItem onClick={() => router.push('/volunteer/workplace')} className="h-9 rounded-lg">
                <BriefcaseBusiness /> Volunteer Workplace
              </DropdownMenuItem>
              <DropdownMenuItem onClick={() => router.push('/')} className="h-9 rounded-lg">
                <ExternalLink /> ReliefHub website
              </DropdownMenuItem>
            </DropdownMenuGroup>
            <DropdownMenuSeparator />
            <DropdownMenuItem variant="destructive" onClick={signOut} className="h-9 rounded-lg">
              <LogOut /> Log out
            </DropdownMenuItem>
          </DropdownMenuContent>
        </DropdownMenu>
      </div>
    </header>
  );
}

/* ─── Sign-in gate (demo users / expired sessions) ──────────────────────── */

function SignInGate() {
  const pathname = usePathname();
  const redirect = encodeURIComponent(pathname);
  return (
    <div className="grid min-h-[70vh] place-items-center px-4 py-16">
      <motion.div
        initial={{ opacity: 0, y: 16 }}
        animate={{ opacity: 1, y: 0 }}
        transition={{ duration: 0.6, ease: EASE_OUT }}
        className="w-full max-w-md rounded-3xl border border-[var(--border-brand)] bg-white p-8 text-center shadow-[0_30px_60px_-30px_rgba(34,35,74,0.35)]"
      >
        <span className="mx-auto grid size-14 place-items-center rounded-2xl brand-gradient text-white shadow-[0_12px_28px_-12px_rgba(229,32,32,0.8)]">
          <LogIn className="size-6" />
        </span>
        <h1 className="mt-5 font-heading text-2xl font-semibold tracking-tight text-[var(--navy)]">
          Sign in to your dashboard
        </h1>
        <p className="mt-2 text-sm text-[var(--muted-text)]">
          Your requests, volunteering and profile are tied to your ReliefHub account. Sign in or create a free account
          to continue.
        </p>
        <div className="mt-7 flex flex-col gap-2.5 sm:flex-row sm:justify-center">
          <Link
            href={`/login?redirect=${redirect}`}
            className="inline-flex h-11 items-center justify-center gap-2 rounded-xl brand-gradient px-5 text-sm font-semibold text-white"
          >
            <LogIn className="size-4" /> Sign in
          </Link>
          <Link
            href="/register"
            className="inline-flex h-11 items-center justify-center gap-2 rounded-xl border border-[var(--border-brand)] px-5 text-sm font-semibold text-[var(--navy)] hover:bg-[var(--surface)]"
          >
            <UserPlus className="size-4" /> Create account
          </Link>
        </div>
        <p className="mt-6 text-xs text-[var(--muted-text)]">
          In an emergency, call{' '}
          <a href={`tel:${DISASTER_HOTLINE}`} className="font-semibold text-[var(--navy)]">
            {DISASTER_HOTLINE}
          </a>
          .
        </p>
      </motion.div>
    </div>
  );
}

/* ─── Shell ─────────────────────────────────────────────────────────────── */

export function PortalShell({ children, area = 'citizen' }: { children: ReactNode; area?: PortalArea }) {
  const session = useRealSession();
  const { user } = useAuth();
  const [menuOpen, setMenuOpen] = useState(false);
  const signedIn = session === true;
  const profile = useProfile(signedIn);
  const requests = useMyRequests(signedIn && area === 'citizen');
  const volunteerStatus = useVolunteerStatus(signedIn && area === 'volunteer');
  const expired = profile.error instanceof ApiError && profile.error.status === 401;
  const badges: Badges = signedIn
    ? {
        activeRequests: requests.data?.filter((r) => isActiveRequest(r.status)).length,
        invitations: volunteerStatus.data?.pendingInvitations,
      }
    : {};

  const name = profile.data?.fullName ?? (signedIn ? user?.name : undefined);
  const email = profile.data?.email ?? (signedIn ? user?.email : undefined);

  return (
    <div className="flex min-h-svh w-full bg-[var(--surface)] font-sans text-[var(--navy)] antialiased">
      <DesktopSidebar badges={badges} area={area} />
      <MobileDrawer open={menuOpen} onClose={() => setMenuOpen(false)} badges={badges} area={area} />
      <div className="flex min-w-0 flex-1 flex-col">
        <TopBar onMenu={() => setMenuOpen(true)} name={name} email={email} area={area} />
        <main id="main" className="flex-1">
          {session === null ? null : !signedIn || expired ? <SignInGate /> : children}
        </main>
      </div>
    </div>
  );
}
