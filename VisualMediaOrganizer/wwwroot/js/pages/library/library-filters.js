// The library filter as URL query parameters (bookmarkable; back/forward restore it). The keys are the API's.

export const FILTER_KEYS = [
  'year', 'collectionId', 'labeled', 'located', 'peopleTagged', 'fullyProcessed',
  'mediaType', 'labelId', 'locationId', 'personId', 'importJobId', 'q', 'sort', 'dir',
];

/** Keeps only known, non-empty filter keys (values stay strings, as in the URL). */
export function normalizeQuery(params) {
  const query = {};
  for (const key of FILTER_KEYS) {
    const value = params[key];
    if (value !== null && value !== undefined && value !== '') query[key] = String(value);
  }
  return query;
}

/** Changing the year resets the collection, which belongs to one year. */
export function withChanges(query, changes) {
  const next = { ...query, ...changes };
  if ('year' in changes && !('collectionId' in changes)) delete next.collectionId;
  return normalizeQuery(next);
}
