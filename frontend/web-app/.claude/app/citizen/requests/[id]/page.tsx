import { Suspense } from 'react';
import RequestDetailView from './view';

/** Session-gated page (rendered client-side after sign-in), so opt out of instant-navigation validation. */
export const instant = false;

export default function Page() {
  // The request id is read on the client (useParams); Suspense lets the static shell prerender.
  return (
    <Suspense fallback={null}>
      <RequestDetailView />
    </Suspense>
  );
}
