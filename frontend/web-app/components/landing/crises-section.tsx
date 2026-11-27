'use client';

import { motion } from 'motion/react';
import { CloudRain, Mountain, Sun, type LucideIcon } from 'lucide-react';
import { EASE_OUT } from './config';
import { CRISIS_IMAGES, type GalleryImage } from './gallery';
import { Eyebrow, Reveal, SplitWords } from './motion-primitives';

const CRISES: { title: string; body: string; icon: LucideIcon; image: GalleryImage }[] = [
  {
    title: 'Floods',
    body: 'Rising water cuts off homes and roads. Requests for evacuation, shelter, food and water are triaged and tracked to delivery.',
    icon: CloudRain,
    image: CRISIS_IMAGES.flood,
  },
  {
    title: 'Landslides',
    body: 'Hillsides can give way without warning. Incidents are logged in minutes and volunteers are mobilised to support field teams.',
    icon: Mountain,
    image: CRISIS_IMAGES.landslide,
  },
  {
    title: 'Drought',
    body: 'Long dry spells empty reservoirs and threaten livelihoods. Water and food assistance is prioritised by need.',
    icon: Sun,
    image: CRISIS_IMAGES.drought,
  },
];

/** Photographic band showing the kinds of emergencies ReliefHub is built to coordinate. */
export function CrisesSection() {
  return (
    <section id="crises" aria-labelledby="crises-heading" className="relative bg-white py-24 sm:py-32">
      <div className="mx-auto max-w-[1320px] px-5 sm:px-8">
        <div className="grid gap-6 lg:grid-cols-12 lg:items-end">
          <div className="lg:col-span-7">
            <Eyebrow>Where help is needed</Eyebrow>
            <h2
              id="crises-heading"
              className="mt-6 font-heading text-[clamp(2.2rem,4.6vw,4rem)] font-semibold leading-[1.04] tracking-[-0.03em] text-[var(--navy)]"
            >
              <SplitWords text="Ready for every" />{' '}
              <SplitWords text="kind of crisis." delay={0.2} wordClassName={() => 'brand-gradient-text'} />
            </h2>
          </div>
          <Reveal delay={0.2} className="lg:col-span-5">
            <p className="text-base leading-relaxed text-[var(--muted-text)] sm:text-lg">
              Sudden floods, landslides and slow-building droughts each need a different response. ReliefHub gives
              communities, volunteers and responders one place to coordinate all of them.
            </p>
          </Reveal>
        </div>

        <ul className="mt-14 grid gap-4 sm:mt-16 md:grid-cols-3 md:gap-5">
          {CRISES.map((c, i) => (
            <motion.li
              key={c.title}
              initial={{ opacity: 0, y: 40 }}
              whileInView={{ opacity: 1, y: 0 }}
              viewport={{ once: true, amount: 0.3 }}
              transition={{ duration: 0.9, ease: EASE_OUT, delay: i * 0.12 }}
              className="group relative isolate flex aspect-[4/5] flex-col justify-end overflow-hidden rounded-[28px] bg-[#14152E] p-6 text-white sm:aspect-[16/11] md:aspect-[3/4] lg:p-8"
            >
              {/* eslint-disable-next-line @next/next/no-img-element -- pre-optimised WebP with srcset (public/images/gallery) */}
              <img
                src={c.image.src}
                srcSet={c.image.srcSet}
                sizes="(min-width: 768px) 32vw, 92vw"
                width={c.image.width}
                height={c.image.height}
                alt={c.image.alt}
                loading="lazy"
                decoding="async"
                className="absolute inset-0 -z-20 h-full w-full object-cover transition-transform duration-[1.4s] ease-[cubic-bezier(0.22,1,0.36,1)] group-hover:scale-[1.06] motion-reduce:transition-none"
                style={{ objectPosition: c.image.position }}
              />
              <div
                aria-hidden
                className="absolute inset-0 -z-10 bg-gradient-to-t from-[#14152E] via-[#14152E]/55 to-[#14152E]/0 transition-opacity duration-700"
              />
              <span className="mb-auto grid size-11 place-items-center rounded-2xl border border-white/20 bg-white/10 backdrop-blur-md">
                <c.icon className="size-5 text-[var(--brand-orange)]" aria-hidden />
              </span>
              <h3 className="font-heading text-2xl font-semibold tracking-tight">{c.title}</h3>
              <p className="mt-2 max-w-sm text-sm leading-relaxed text-white/80">{c.body}</p>
              <span
                aria-hidden
                className="mt-5 block h-0.5 w-10 rounded-full brand-gradient transition-all duration-700 group-hover:w-20"
              />
            </motion.li>
          ))}
        </ul>
      </div>
    </section>
  );
}
