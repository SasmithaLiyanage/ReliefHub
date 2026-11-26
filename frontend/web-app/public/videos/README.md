# Hero media

Used by `components/landing/hero-section.tsx` and the login page brand panel
(`components/auth/login-showcase.tsx`, poster still); paths and credits live in
`components/landing/config.ts` (`HERO_MEDIA`).

## ⚠️ Licensing – read before deploying publicly

All hero media are **third-party** and were supplied as downloads. Confirm
you hold a licence (or written permission) for web use before this page goes
live, and keep the on-screen credits while third-party media is used.

| File | Source | Notes |
| --- | --- | --- |
| `hero-relief.mp4`, `hero-relief-mobile.mp4`, `hero-poster*.jpg` | Video by **The Independent** ("Sri Lanka issues fresh landslide warnings as Cyclone Ditwah death toll crosses 600") | News publisher footage. Credited on screen ("Aerial footage: The Independent"). The clip itself does not identify the location of the aerial shots. |
| `../images/hero/shutterstock-2709031881-*.webp`, `shutterstock-2708284281-*.webp`, `shutterstock-2712305751-*.webp` | **Shutterstock** images 2709031881, 2708284281, 2712305751 | **Not currently displayed** – the hero photo card was removed. Kept in the repo as project assets; 600 px previews, license full-resolution files before any future use. |

**Not used:** the Getty Images clip *"Report on aftermath in village near
Kandy"* (clip 2251210268). The supplied file is a **watermarked comp/preview**
(a large central "gettyimages" mark and the clip ID burned in) at 768×432.
Watermarks must not be removed or hidden, and a watermarked preview can't be
used on a live site. If you license it, download the clean HD master and
add it here; it is genuine Sri Lankan landslide footage from the Kandy area and
would suit the hero well.

## How the hero video was prepared

From the Independent clip (1920×1080, 57 s):

- Trimmed to **0–52.3 s**, i.e. the two aerial shots only (cut at 25.7 s),
  ending before the publisher's closing logo slate so the loop is seamless.
  No on-frame watermark or logo was removed or covered.
- Light grade to sit under the brand overlay without looking artificial:
  `eq=contrast=1.06:saturation=0.92:gamma=0.97`.
- 0.8 s fade-in / 0.9 s fade-out at the loop point.
- Audio removed (the hero is always muted).

```bash
GRADE="eq=contrast=1.06:saturation=0.92:gamma=0.97,fade=t=in:st=0:d=0.8,fade=t=out:st=51.4:d=0.9"
# Desktop / tablet – 1920×1080, ~7 MB
ffmpeg -t 52.3 -i source.mp4 -an -vf "$GRADE,fps=25,format=yuv420p" \
  -c:v libx264 -preset veryfast -crf 30 -movflags +faststart hero-relief.mp4
# Mobile (≤ 767 px wide) – 960×540, ~2.7 MB
ffmpeg -t 52.3 -i source.mp4 -an -vf "$GRADE,scale=960:-2,fps=25,format=yuv420p" \
  -c:v libx264 -preset veryfast -crf 28 -movflags +faststart hero-relief-mobile.mp4
# Posters (frame at 4 s, same grade)
ffmpeg -ss 4 -i source.mp4 -frames:v 1 -vf "eq=contrast=1.06:saturation=0.92:gamma=0.97" -q:v 4 hero-poster.jpg
ffmpeg -ss 4 -i source.mp4 -frames:v 1 -vf "eq=contrast=1.06:saturation=0.92:gamma=0.97,scale=960:-2" -q:v 5 hero-poster-mobile.jpg
```

## Playback behaviour

- Autoplay, muted, loop, `playsInline`, `object-fit: cover`, `preload="metadata"`.
- 960p file on screens ≤ 767 px, 1080p elsewhere.
- Fades/zooms in only once it is actually playing; pauses when the hero is off-screen.
- Not loaded with *Save-Data* on or *prefers-reduced-motion* – the graded poster shows instead.
- If the file fails or autoplay is blocked, the poster stays in place.
- One pause/play button stops the video and the rotating headline word (WCAG 2.2.2).

`hero-poster.svg` is the earlier brand-colour placeholder; it's kept but no longer referenced.
