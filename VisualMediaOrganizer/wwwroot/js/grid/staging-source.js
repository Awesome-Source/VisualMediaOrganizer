// GridSource for the pending import (StagedItem table): /api/imports/pending/items.
import { api, qs } from '../core/api.js';
import { thumbnailUrl } from '../core/thumbnail-url.js';
import { renderStagingTile } from './tiles.js';

const base = '/api/imports/pending/items';
const thumbUrl = (item, size = 'small') => thumbnailUrl(`${base}/${item.id}`, item.sha256, size);

/** @returns {import('./grid-source.js').GridSource} */
export function createStagingSource() {
  return {
    kind: 'staging',
    list: (query, cursor, pageSize) => api.get(`${base}${qs({ ...query, cursor, pageSize })}`),
    ids: (query) => api.get(`${base}/ids${qs(query)}`),
    range: (query, fromId, toId) => api.get(`${base}/ids/range${qs({ ...query, fromId, toId })}`),
    lookup: (query, ids) => api.post(`${base}/lookup${qs(query)}`, { ids }),
    neighbors: (query, id) => api.get(`${base}/${id}/neighbors${qs(query)}`),
    detail: (id) => api.get(`${base}/${id}`),
    thumbUrl,
    contentUrl: (id) => `${base}/${id}/content`,
    renderTile: (item) => renderStagingTile(item, thumbUrl),
  };
}
