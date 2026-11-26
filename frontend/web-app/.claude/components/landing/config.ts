/**
 * ReliefHub landing page configuration.
 *
 * ─── HERO MEDIA ──────────────────────────────────────────────────────────────
 * Files live in `public/videos/` and `public/images/hero/`. See
 * `public/videos/README.md` for sources, licensing notes and encoding settings.
 * If a video can't play (missing file, Save-Data, reduced motion, autoplay
 * blocked) the hero falls back to the graded poster frame.
 */
export const HERO_MEDIA = {
  /** 1920×1080 H.264, ~7 MB – desktop & tablet. */
  mp4: '/videos/hero-relief.mp4',
  /** 960×540 H.264, ~2.7 MB – served to screens ≤ 767px wide. */
  mp4Mobile: '/videos/hero-relief-mobile.mp4',
  /** Optional WebM/VP9 source, tried first when set (e.g. '/videos/hero-relief.webm'). */
  webm: null as string | null,
  /** Graded still frames from the same clip. */
  poster: '/videos/hero-poster.jpg',
  posterMobile: '/videos/hero-poster-mobile.jpg',
  /** On-screen attribution for the footage (keep while using third-party media). */
  credit: 'Aerial footage: The Independent',
} as const;

/** Rotating last word of the hero headline: "Connecting ___." */
export const HERO_ROTATING_WORDS = ['Communities', 'Volunteers', 'Humanity', 'Hope'] as const;

/** Existing brand asset referenced across the app (login, sidebar, favicon). */
export const BRAND_LOGO_SRC = '/brand/Reliefhub_without_bg.png';

/** In-page sections used by the navigation (ids must match section ids). */
export const NAV_SECTIONS = [
  { id: 'home', label: 'Home' },
  { id: 'about', label: 'About' },
  { id: 'how-it-works', label: 'How It Works' },
  { id: 'impact', label: 'Our Impact' },
  { id: 'contact', label: 'Contact' },
] as const;

/** Existing application routes the landing CTAs connect to. */
export const ROUTES = {
  getHelp: '/citizen',
  volunteer: '/register',
  login: '/login',
  getStarted: '/register',
  shelters: '/shelters',
  dashboard: '/dashboard',
  cases: '/cases',
  volunteers: '/volunteers',
  partners: '/partners',
  donors: '/donors',
  resources: '/resources',
  aiGovernance: '/ai-governance',
  communications: '/communications',
  analytics: '/analytics',
} as const;

/** Sri Lanka Disaster Management Centre emergency hotline (from the existing landing page). */
export const DISASTER_HOTLINE = '117';

/** Shared easing curves – keep all motion on the same feel. */
export const EASE_OUT = [0.22, 1, 0.36, 1] as const;
export const EASE_IN_OUT = [0.65, 0, 0.35, 1] as const;

/** Footer copyright year (static so the page can be prerendered). */
export const COPYRIGHT_YEAR = 2026;
