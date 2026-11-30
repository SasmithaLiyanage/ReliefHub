# Photo gallery

Humanitarian and disaster-relief photographs supplied by the project team
(uploaded 27 Nov 2026). They are used on the landing page sections and the
auth pages, and configured in `components/landing/gallery.ts`.

The landing **hero video is separate and unchanged**. See `public/videos/README.md`.

## ⚠️ Licensing: confirm before deploying publicly

The photographer and licence for these images were not supplied. Before the
site goes live, confirm you have permission to use them on the web. If credit is
required, add it via the `credit` field on the auth images. `AuthShowcase` shows
it in the panel footer. You can also add a credit line near the landing sections.

## Where each photo is used

| File(s) | Shows | Used on |
| --- | --- | --- |
| `auth-login-boat-rescue-*` | Rescuers pull a boat with residents through a flooded street | Login |
| `auth-register-community-help-*` | Neighbours wheel a man in a wheelchair through floodwater | Register |
| `auth-forgot-helping-hands-*` | Rescuers help an elderly woman into a disaster-management boat | Forgot password |
| `auth-reset-rescue-team-*` | Smiling rescuer in a boat beside a man cradling a baby | Reset password |
| `about-flooded-street-*` | Family on a balcony above a flooded street, soldiers in a boat | Landing → About (main) |
| `about-rescued-puppy-*` | Man carrying a rescued puppy in the rain | Landing → About (inset) |
| `crisis-flood-rescue-*` | Rescuer lifting a boy over a gate into a boat | Landing → Crises (Floods) |
| `crisis-landslide-*` | Soldiers clearing a landslide site | Landing → Crises (Landslides) |
| `crisis-drought-*` | Fishermen on cracked earth of a receded reservoir | Landing → Crises (Drought) |
| `recovery-{road,school,lane}-{flood,after}-*` | Same place during the flood / after recovery | Landing → From flood to recovery |

## Preparation

- Each photo was exported as WebP (quality ~76) at two widths for `srcset`, at
  27–160 KB per file. No photo was enlarged beyond its original size.
- The before/after images came as single composites with a white separator.
  Each was split into two photos. The "after" photo was then aligned to the
  "during" photo with a similarity transform (feature matching: scale, rotation
  and shift only) and both were cropped to 3:2, so the comparison slider lines up.
  Nothing in the photos was edited or retouched.

## Not used, and why

- Boy covering his face in floodwater: shows a distressed child, which is not suitable for marketing pages.
- Elderly woman wading alone: we used the rescue photographs instead.
- Shop street before/after: shows a business sign with phone numbers.
- Temple before/after: the two frames couldn't be aligned for the slider.
- Small aerial landslide photo (388 px): resolution too low for any slot.
- Aerial rowing-boat photo: its subject sits at the bottom of the frame, where the auth panel's heading would cover it.
- Two other drought photos (ruined house, man walking by ruins): kept out to avoid
  repetition. The fishermen photo represents drought.
