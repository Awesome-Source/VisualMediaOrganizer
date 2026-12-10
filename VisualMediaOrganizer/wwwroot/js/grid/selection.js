// Selection model of a grid: a set of ids (may include items not loaded, e.g. "select all matching") and the
// anchor of Shift+click ranges.

export class Selection {
  constructor() {
    this.ids = new Set();
    this.anchor = null;
    this.listeners = new Set();
  }

  onChange(listener) {
    this.listeners.add(listener);
    return () => this.listeners.delete(listener);
  }

  get size() {
    return this.ids.size;
  }

  has(id) {
    return this.ids.has(id);
  }

  toArray() {
    return [...this.ids];
  }

  /** Selects only this id and makes it the anchor. */
  selectOnly(id) {
    this.ids = new Set([id]);
    this.anchor = id;
    this.emit();
  }

  toggle(id) {
    if (this.ids.has(id)) this.ids.delete(id);
    else this.ids.add(id);
    this.anchor = id;
    this.emit();
  }

  /** Replaces the selection (the anchor stays unless given). */
  set(ids, anchor = this.anchor) {
    this.ids = new Set(ids);
    this.anchor = anchor;
    this.emit();
  }

  add(ids) {
    for (const id of ids) this.ids.add(id);
    this.emit();
  }

  remove(ids) {
    let changed = false;
    for (const id of ids) changed = this.ids.delete(id) || changed;
    if (this.anchor !== null && !this.ids.has(this.anchor) && ids.includes(this.anchor)) this.anchor = null;
    if (changed) this.emit();
  }

  clear() {
    if (this.ids.size === 0 && this.anchor === null) return;
    this.ids = new Set();
    this.anchor = null;
    this.emit();
  }

  emit() {
    for (const listener of this.listeners) listener(this);
  }
}
