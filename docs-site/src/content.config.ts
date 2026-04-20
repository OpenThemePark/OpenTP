import { defineCollection } from 'astro:content';
import { glob } from 'astro/loaders';
import { z } from 'astro/zod';

const docs = defineCollection({
  loader: glob({
    base: '../docs',
    pattern: '**/*.md',
    generateId: ({ entry }) => {
      const normalized = entry.replace(/\\/g, '/').replace(/\.md$/, '');
      return normalized.endsWith('/index') ? normalized.slice(0, -('/index'.length)) || 'index' : normalized;
    },
  }),
  schema: z.object({
    title: z.string(),
    summary: z.string(),
    kind: z.enum(['index', 'reference', 'summary', 'concept', 'format', 'project', 'template']),
    status: z.string(),
    audience: z.string(),
    last_verified: z.coerce.date(),
    source_paths: z.array(z.string()),
    related: z.array(z.string()),
  }),
});

export const collections = { docs };
