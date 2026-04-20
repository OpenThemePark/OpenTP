import type { CollectionEntry } from 'astro:content';

export type DocEntry = CollectionEntry<'docs'>;

type NavGroup = {
  label: string;
  entries: DocEntry[];
};

const KIND_ORDER = ['index', 'summary', 'reference', 'concept', 'format', 'project', 'template'] as const;

const KIND_LABELS: Record<string, string> = {
  index: 'Index',
  summary: 'Summaries',
  reference: 'Reference',
  concept: 'Concepts',
  format: 'Formats',
  project: 'Projects',
  template: 'Templates',
};

export function sortDocs(entries: DocEntry[]): DocEntry[] {
  return [...entries].sort((a, b) => {
    const kindDiff = KIND_ORDER.indexOf(a.data.kind) - KIND_ORDER.indexOf(b.data.kind);
    if (kindDiff !== 0) return kindDiff;
    return a.id.localeCompare(b.id);
  });
}

export function buildNav(entries: DocEntry[]): NavGroup[] {
  const grouped = new Map<string, DocEntry[]>();

  for (const entry of sortDocs(entries)) {
    if (entry.id === 'index') continue;
    const label = KIND_LABELS[entry.data.kind] ?? entry.data.kind;
    const bucket = grouped.get(label) ?? [];
    bucket.push(entry);
    grouped.set(label, bucket);
  }

  return [...grouped.entries()].map(([label, groupedEntries]) => ({
    label,
    entries: groupedEntries,
  }));
}

export function docHref(entry: DocEntry): string {
  return entry.id === 'index' ? '/' : `/${entry.id}/`;
}
