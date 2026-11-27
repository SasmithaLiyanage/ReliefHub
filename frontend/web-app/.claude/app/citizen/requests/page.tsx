import MyRequestsView from './view';

/** Session-gated page (rendered client-side after sign-in), so opt out of instant-navigation validation. */
export const instant = false;

export default function Page() {
  return <MyRequestsView />;
}
