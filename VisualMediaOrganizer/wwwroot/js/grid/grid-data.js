// The loaded items of a grid: keyset paging (nextCursor), the total count, and in-place updates after actions.
// Loaded items are always a contiguous prefix of the list in sort order.
import { DEFAULT_PAGE_SIZE } from './grid-source.js';

export class GridData {
  /** @param {import('./grid-source.js').GridSource} source */
  constructor(source, pageSize = DEFAULT_PAGE_SIZE) {
    this.source = source;
    this.pageSize = pageSize;
    this.query = {};
    this.items = [];
    this.index = new Map();
    this.totalCount = 0;
    this.nextCursor = null;
    this.loading = false;
    this.started = false;
    this.error = null;
    this.generation = 0;
    this.listeners = new Set();
  }

  onChange(listener) {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  get hasMore() {
    return !this.started || this.nextCursor !== null;
  }

  has(id) {
    return this.index.has(id);
  }

  get(id) {
    const position = this.index.get(id);
    return position === undefined ? null : this.items[position];
  }

  /** Starts over with a new query and loads the first page. */
  async reset(query) {
    this.generation++;
    this.query = { ...query };
    this.items = [];
    this.index = new Map();
    this.totalCount = 0;
    this.nextCursor = null;
    this.started = false;
    this.loading = false;
    this.error = null;
    this.emit();
    await this.loadMore();
  }

  async loadMore() {
    if (this.loading || !this.hasMore) return;
    const generation = this.generation;
    this.loading = true;
    try {
      const page = await this.source.list(this.query, this.nextCursor, this.pageSize);
      if (generation !== this.generation) return;
      this.items.push(...page.items);
      this.nextCursor = page.nextCursor;
      this.totalCount = page.totalCount;
      this.started = true;
      this.reindex();
    } catch (error) {
      if (generation === this.generation) {
        this.error = error;
        this.started = true;
        this.nextCursor = null;
      }
      throw error;
    } finally {
      if (generation === this.generation) {
        this.loading = false;
        this.emit();
      }
    }
  }

  /**
   * Re-checks the given ids against the current filter: loaded items that no longer match are removed, the others
   * replaced with their current data. Returns the ids that were removed.
   */
  async applyLookup(ids) {
    const generation = this.generation;
    const loaded = ids.filter((id) => this.index.has(id));
    const result = await this.source.lookup(this.query, loaded);
    if (generation !== this.generation) return [];

    const fresh = new Map(result.items.map((item) => [item.id, item]));
    const removed = loaded.filter((id) => !fresh.has(id));
    const removedSet = new Set(removed);
    this.items = this.items.filter((item) => !removedSet.has(item.id)).map((item) => fresh.get(item.id) ?? item);
    this.totalCount = result.totalCount;
    this.reindex();
    this.emit();
    return removed;
  }

  /** Removes items that no longer exist in this context (e.g. marked irrelevant). */
  remove(ids) {
    const removed = new Set(ids.filter((id) => this.index.has(id)));
    if (removed.size === 0) return;
    this.items = this.items.filter((item) => !removed.has(item.id));
    this.totalCount = Math.max(0, this.totalCount - removed.size);
    this.reindex();
    this.emit();
  }

  reindex() {
    this.index = new Map(this.items.map((item, position) => [item.id, position]));
  }

  emit() {
    for (const listener of this.listeners) listener(this);
  }
}
