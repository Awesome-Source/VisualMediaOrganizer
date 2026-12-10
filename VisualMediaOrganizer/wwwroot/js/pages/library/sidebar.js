// Library sidebar: the year → collection tree with item counts (GET /api/years, GET /api/collections). Owns the data
// and which years are expanded; the selected year is expanded automatically. Rendering is done by the tree.
import { api } from '../../core/api.js';
import { el, replace } from '../../core/dom.js';
import { toast } from '../../core/toast.js';
import { createYearCollectionTree } from './year-collection-tree.js';

/** Puts the collections (sorted by year and name) under the years that have items. */
function buildYears(years, collections) {
  return years.map((y) => ({
    year: y.year,
    total: y.total,
    collections: collections.filter((c) => c.year === y.year),
  }));
}

/** @param {{ onSelect: (changes: { year?: string|null, collectionId?: string|null }) => void }} options */
export function createSidebar(host, { onSelect }) {
  const treeHost = el('div');
  replace(host, el('h3', { class: 'panel-title', text: 'Years & collections' }), treeHost);

  const expanded = new Set();
  let years = [];
  let loaded = false;
  let query = {};

  const tree = createYearCollectionTree(treeHost, {
    onSelect,
    onToggle: (year) => {
      if (expanded.has(year)) expanded.delete(year);
      else expanded.add(year);
      render();
    },
  });

  function render() {
    tree.render(years, {
      year: query.year ? Number(query.year) : null,
      collectionId: query.collectionId ? Number(query.collectionId) : null,
      expanded,
    });
  }

  async function fetchData() {
    try {
      const [yearList, collections] = await Promise.all([api.get('/api/years'), api.get('/api/collections')]);
      years = buildYears(yearList, collections);
      loaded = true;
    } catch (error) {
      toast.fromError(error);
    }
  }

  return {
    async load(newQuery) {
      if (newQuery.year && newQuery.year !== query.year) expanded.add(Number(newQuery.year));
      query = newQuery;
      if (!loaded) await fetchData();
      render();
    },
    /** Reloads the counts (after actions). */
    async refresh() {
      await fetchData();
      render();
    },
  };
}
