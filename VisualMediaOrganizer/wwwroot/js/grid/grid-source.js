// The contract between the shared grid/viewer and a data context (library or pending import).
// Implementations: library-source.js and staging-source.js. "query" is the flat filter + sort object of the API.

/**
 * @typedef {object} GridSource
 * @property {'library'|'staging'} kind
 * @property {(query: object, cursor: string|null, pageSize: number) => Promise<{items: object[], nextCursor: string|null, totalCount: number}>} list
 * @property {(query: object) => Promise<number[]>} ids                   all matching ids ("select all matching")
 * @property {(query: object, fromId: number, toId: number) => Promise<number[]>} range   Shift+click ranges
 * @property {(query: object, ids: number[]) => Promise<{items: object[], totalCount: number}>} lookup   ids still matching
 * @property {(query: object, id: number) => Promise<{previousId: number|null, nextId: number|null}>} neighbors
 * @property {(id: number) => Promise<object>} detail
 * @property {(item: {id: number, sha256: string}, size?: 'small'|'large') => string} thumbUrl   list item or detail
 * @property {(id: number) => string} contentUrl
 * @property {(item: object) => HTMLElement} renderTile
 */

export const DEFAULT_PAGE_SIZE = 200;
