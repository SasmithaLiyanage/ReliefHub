import type { Metadata } from 'next';
import { Inter, Poppins } from 'next/font/google';
import './globals.css';
import { cn } from '@/lib/utils';
import { Providers } from '@/components/providers';
import { Toaster } from 'sonner';

const inter = Inter({
  subsets: ['latin'],
  variable: '--font-sans',
  display: 'swap',
});

const poppins = Poppins({
  subsets: ['latin'],
  weight: ['400', '500', '600', '700'],
  variable: '--font-heading',
  display: 'swap',
});

export const metadata: Metadata = {
  title: 'ReliefHub',
  description:
    'Real-time crisis coordination, intelligent request triaging, resource allocation, and field response operations.',
  icons: {
    // app/favicon.ico is added automatically by Next.js; this adds the high-res PNG.
    icon: [{ url: '/brand/reliefhub-icon-192.png', type: 'image/png', sizes: '192x192' }],
    apple: { url: '/brand/apple-touch-icon.png', sizes: '180x180' },
  },
};

export default function RootLayout({
  children,
}: {
  children: React.ReactNode;
}) {
  return (
    <html
      lang="en"
      className={cn('h-full antialiased', inter.variable, poppins.variable)}
      suppressHydrationWarning
    >
      <body className="min-h-full flex flex-col font-sans bg-background text-foreground selection:bg-[var(--brand-orange)]/20 selection:text-[var(--brand-orange)]">
        <Providers>
          {children}
          <Toaster richColors position="top-right" closeButton />
        </Providers>
      </body>
    </html>
  );
}
