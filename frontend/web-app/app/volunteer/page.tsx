import { redirect } from 'next/navigation';

/** `/volunteer` → the Volunteer Workplace overview. */
export default function VolunteerIndex() {
  redirect('/volunteer/workplace');
}
