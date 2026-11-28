<!-- BEGIN:nextjs-agent-rules -->

## This is NOT the Next.js you know

This version has breaking changes — APIs, conventions, and file structure may all differ from your training data. Read the relevant guide in `node_modules/next/dist/docs/` (resolved from this file's directory; in monorepos the `next` package may not be visible from the repo root) before writing any code. Heed deprecation notices.

This block is written and re-added by `next dev` — verify at `node_modules/next/dist/server/lib/generate-agent-files.js`. Removing it from a diff only re-creates the uncommitted change; committing it with your work keeps the tree clean.

<!-- END:nextjs-agent-rules -->

## Modern Web Guidance

For frontend HTML, CSS, accessibility, animation, browser APIs and client-side JavaScript work, first read `.agents/skills/modern-web-guidance/SKILL.md` and follow its search/retrieve workflow before implementing platform choices. Adapt the retrieved guidance to Next.js and preserve its browser compatibility requirements and fallbacks.

The installed skill is scoped to this frontend. Its upstream source and revision are recorded in `skills-lock.json`. Keep the Next.js documentation requirements above; the skill complements them. Backend, scanner, infrastructure and tooling-only tasks do not require frontend guidance.
