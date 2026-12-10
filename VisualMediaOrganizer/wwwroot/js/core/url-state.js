// The URL as page state: query parameters for filters (bookmarkable, back button works) and #item=<id> for the viewer.

export function readQuery() {
  return Object.fromEntries(new URLSearchParams(location.search));
}

/** Writes the query (null/empty values dropped). push=true adds a history entry. The hash is kept. */
export function writeQuery(params, { push = true } = {}) {
  const search = new URLSearchParams();
  for (const [key, value] of Object.entries(params)) {
    if (value === null || value === undefined || value === '') continue;
    search.set(key, String(value));
  }
  const text = search.toString();
  const url = `${location.pathname}${text ? `?${text}` : ''}${location.hash}`;
  if (url === `${location.pathname}${location.search}${location.hash}`) return;
  if (push) history.pushState(null, '', url);
  else history.replaceState(null, '', url);
}

export function onQueryChange(callback) {
  window.addEventListener('popstate', () => callback(readQuery()));
}

export function readItemHash() {
  const match = /^#item=(\d+)$/.exec(location.hash);
  return match ? Number(match[1]) : null;
}

export function writeItemHash(id) {
  const url = `${location.pathname}${location.search}${id ? `#item=${id}` : ''}`;
  history.replaceState(null, '', url);
}

export function onItemHashChange(callback) {
  window.addEventListener('hashchange', () => callback(readItemHash()));
}
