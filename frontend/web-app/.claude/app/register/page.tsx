'use client';

import { ClipboardList, LifeBuoy, MapPin } from 'lucide-react';
import { AuthShowcase } from '@/components/auth/login-showcase';
import { RespectReducedMotion } from '@/components/landing/reduced-motion';
import { RegisterForm } from '@/components/auth/register-form';

/**
 * Public sign-up. Creates a Citizen account through the ReliefHub API
 * (`POST /api/auth/register` via `useAuth().signUp`) and signs the user in.
 * Layout and panel are shared with /login.
 */
export default function RegisterPage() {
  return (
    <RespectReducedMotion>
      <div className="grid min-h-svh w-full bg-white lg:grid-cols-[minmax(0,1.05fr)_minmax(0,1fr)]">
        <AuthShowcase
          eyebrow="Join the response network"
          headingLead="Be Part of"
          headingAccent="Something Bigger."
          description="Join ReliefHub and become part of a connected community working together to support people affected by disasters."
          pillars={[
            { icon: LifeBuoy, label: 'Request assistance' },
            { icon: ClipboardList, label: 'Track your requests' },
            { icon: MapPin, label: 'Find nearby shelters' },
          ]}
          image={{
            src: '/videos/register-still.jpg',
            mobileSrc: '/videos/register-still-mobile.jpg',
            position: '50% 55%',
            credit: 'Image: The Independent',
          }}
        />
        <main className="relative flex items-start justify-center px-5 py-10 sm:px-10 sm:py-14 lg:items-center lg:py-16">
          <div
            aria-hidden
            className="pointer-events-none absolute right-0 top-0 size-80 rounded-full bg-[var(--brand-orange)]/[0.05] blur-3xl"
          />
          <div className="relative flex w-full justify-center">
            <RegisterForm />
          </div>
        </main>
      </div>
    </RespectReducedMotion>
  );
}
