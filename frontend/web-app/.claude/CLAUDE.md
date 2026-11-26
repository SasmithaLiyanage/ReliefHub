# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Development Commands
- Develop: `npm run dev`
- Build: `npm run build`
- Start: `npm run start`
- Lint: `npm run lint`

## Architecture
- **Framework**: Next.js 16 (App Router)
- **Language**: TypeScript
- **Styling**: Tailwind CSS 4
- **UI Components**: shadcn/ui, Base UI, Lucide React
- **Animations**: Motion (framer-motion)

### Structure
- `app/`: Contains the Next.js App Router pages, layouts, and global styles.
- `components/ui/`: Atomic UI components (shadcn/ui).
- `public/`: Static assets.

## Important Notes
- This project uses a specific version of Next.js with potentially breaking changes compared to standard training data. Refer to `node_modules/next/dist/docs/` if API behavior seems inconsistent with standard Next.js documentation.
- Adhere to the Tailwind CSS 4 configuration and the `motion` library for animations.
