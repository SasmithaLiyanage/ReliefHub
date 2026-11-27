import { LandingNav } from '@/components/landing/landing-nav';
import { HeroSection } from '@/components/landing/hero-section';
import { AboutSection } from '@/components/landing/about-section';
import { HowItWorksSection } from '@/components/landing/how-it-works-section';
import { FeaturesSection } from '@/components/landing/features-section';
import { ImpactSection } from '@/components/landing/impact-section';
import { RolesSection } from '@/components/landing/roles-section';
import { CtaSection } from '@/components/landing/cta-section';
import { CrisesSection } from '@/components/landing/crises-section';
import { RecoverySection } from '@/components/landing/recovery-section';
import { LandingFooter } from '@/components/landing/landing-footer';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';

/**
 * Public ReliefHub landing page.
 * Sections live in `components/landing/*`; hero video paths are configured in
 * `components/landing/config.ts` (see `public/videos/README.md`).
 */
export default function LandingPage() {
  return (
    <RespectReducedMotion>
      <div className="relative w-full overflow-x-clip bg-white font-sans text-[var(--navy)] antialiased">
        <LandingNav />
        <main>
          <HeroSection />
          <AboutSection />
          <CrisesSection />
          <HowItWorksSection />
          <FeaturesSection />
          <ImpactSection />
          <RecoverySection />
          <RolesSection />
          <CtaSection />
        </main>
        <LandingFooter />
      </div>
    </RespectReducedMotion>
  );
}
