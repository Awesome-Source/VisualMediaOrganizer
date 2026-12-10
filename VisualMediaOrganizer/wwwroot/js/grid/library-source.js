// GridSource for the library (MediaItem table): /api/media.
import { api, qs } from '../core/api.js';
import { thumbnailUrl } from '../core/thumbnail-url.js';
import { renderLibraryTile } from './tiles.js';

const thumbUrl = (item, size = 'small') => thumbnailUrl(`/api/media/${item.id}`, item.sha256, size);

/** @returns {import('./grid-source.js').GridSource} */
export function createLibrarySource() {
  return {
    kind: 'library',
    list: (query, cursor, pageSize) => api.get(`/api/media${qs({ ...query, cursor, pageSize })}`),
    ids: (query) => api.get(`/api/media/ids${qs(query)}`),
    range: (query, fromId, toId) => api.get(`/api/media/ids/range${qs({ ...query, fromId, toId })}`),
    lookup: (query, ids) => api.post(`/api/media/lookup${qs(query)}`, { ids }),
    neighbors: (query, id) => api.get(`/api/media/${id}/neighbors${qs(query)}`),
    detail: (id) => api.get(`/api/media/${id}`),
    thumbUrl,
    contentUrl: (id) => `/api/media/${id}/content`,
    renderTile: (item) => renderLibraryTile(item, thumbUrl),
  };
}
