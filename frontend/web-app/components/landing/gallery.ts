/**
 * ReliefHub photo gallery – humanitarian / disaster-relief photographs used on the
 * landing page sections and the authentication pages.
 *
 * Files live in `public/images/gallery/` as optimised WebP at two widths each.
 * See `public/images/gallery/README.md` for the source of every file and the
 * licensing note. The landing hero keeps its own video (`HERO_MEDIA` in config.ts).
 */

export type GalleryImage = {
  /** Large file (desktop). */
  src: string;
  /** `srcset` with true pixel widths. */
  srcSet: string;
  width: number;
  height: number;
  /** Meaningful description; empty string when the image is decorative. */
  alt: string;
  /** CSS object-position for cropping. */
  position?: string;
};

const G = '/images/gallery';
const img = (
  name: string,
  sizes: [number, number][],
  alt: string,
  position?: string,
): GalleryImage => {
  const [w, h] = sizes[0];
  return {
    src: `${G}/${name}-${w}.webp`,
    srcSet: sizes.map(([sw]) => `${G}/${name}-${sw}.webp ${sw}w`).join(', '),
    width: w,
    height: h,
    alt,
    position,
  };
};

/* ─── Authentication pages – a different photograph on each page ───────── */

export const AUTH_IMAGES = {
  login: img(
    'auth-login-boat-rescue',
    [[1200, 1200], [720, 720]],
    'Rescue workers in helmets pull a boat carrying residents through a flooded street in heavy rain.',
    '32% 60%',
  ),
  register: img(
    'auth-register-community-help',
    [[1200, 1200], [720, 720]],
    'Neighbours carry a man in a wheelchair through floodwater while others help nearby.',
    '50% 40%',
  ),
  forgotPassword: img(
    'auth-forgot-helping-hands',
    [[1200, 1200], [720, 720]],
    'Rescuers help an elderly woman sheltering under an umbrella into a disaster management boat.',
    '40% 45%',
  ),
  resetPassword: img(
    'auth-reset-rescue-team',
    [[1200, 1200], [720, 720]],
    'A smiling rescue worker sits in a boat beside a man cradling a baby wrapped in a blanket.',
    '64% 40%',
  ),
} as const;

/* ─── Landing: about section ───────────────────────────────────────────── */

export const ABOUT_IMAGES = {
  main: img(
    'about-flooded-street',
    [[1200, 1200], [720, 720]],
    'A family waits on their balcony above a flooded street as soldiers approach by boat.',
    '55% 50%',
  ),
  inset: img(
    'about-rescued-puppy',
    [[640, 640]],
    'A man carries a rescued puppy away from a flooded road in the rain.',
    '50% 45%',
  ),
} as const;

/* ─── Landing: crises the platform is built for ───────────────────────── */

export const CRISIS_IMAGES = {
  flood: img(
    'crisis-flood-rescue',
    [[960, 960], [560, 560]],
    'A rescue worker lifts a young boy over a gate into a boat during a flood.',
    '45% 35%',
  ),
  landslide: img(
    'crisis-landslide',
    [[960, 640], [560, 373]],
    'Soldiers clear mud and debris at the site of a landslide.',
    '50% 50%',
  ),
  drought: img(
    'crisis-drought',
    [[960, 685], [560, 400]],
    'Fishermen stand on cracked, dried-up earth where a reservoir has receded.',
    '50% 55%',
  ),
} as const;

/* ─── Landing: before / after recovery comparisons (aligned pairs) ─────── */

export type RecoveryPair = {
  id: string;
  label: string;
  caption: string;
  during: GalleryImage;
  after: GalleryImage;
};

export const RECOVERY_PAIRS: readonly RecoveryPair[] = [
  {
    id: 'road',
    label: 'Main road',
    caption: 'Residents wade along a submerged road. Weeks later, the same road is open again.',
    during: img('recovery-road-flood', [[1280, 854], [720, 480]], 'People wading through a flooded road in the rain.'),
    after: img('recovery-road-after', [[1280, 854], [720, 480]], 'The same road, dry and open to people again.'),
  },
  {
    id: 'school',
    label: 'School grounds',
    caption: 'A school playing field under water, then green again once the flood receded.',
    during: img('recovery-school-flood', [[1280, 853], [720, 480]], 'A flooded school field with a person under an umbrella.'),
    after: img('recovery-school-after', [[1280, 853], [720, 480]], 'The same school field, dry and green after the flood.'),
  },
  {
    id: 'lane',
    label: 'Residential lane',
    caption: 'A man wades down a flooded lane between homes. The lane after the water drained away.',
    during: img('recovery-lane-flood', [[1239, 826], [720, 480]], 'A man wading through a flooded lane between houses.'),
    after: img('recovery-lane-after', [[1239, 826], [720, 480]], 'The same residential lane, dry after the flood.'),
  },
] as const;
