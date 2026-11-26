'use client';

import { MotionConfig } from 'motion/react';
import type { ReactNode } from 'react';

/**
 * Lets Motion honour `prefers-reduced-motion` itself: transform and layout
 * animations are skipped (elements appear in place, opacity still fades).
 * Server and client then render identical markup – no hydration mismatch.
 */
export function RespectReducedMotion({ children }: { children: ReactNode }) {
  return <MotionConfig reducedMotion="user">{children}</MotionConfig>;
}
