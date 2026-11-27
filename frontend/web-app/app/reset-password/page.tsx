import type { Metadata } from 'next';
import ResetPasswordView from './view';

export const metadata: Metadata = {
  title: 'Reset Password | ReliefHub',
  // The URL carries a one-time token; never send it to other sites in the Referer header.
  referrer: 'no-referrer',
  robots: { index: false, follow: false },
};

export default function ResetPasswordPage() {
  return <ResetPasswordView />;
}
