// Thumbnail URLs. They carry the SHA-256 of the content, so a URL always names one image: thumbnails are cached by
// the browser for a long time, and item ids alone are not unique over time (e.g. a new database starts at 1 again).
import { qs } from './api.js';

/**
 * @param {string} itemPath  e.g. /api/media/12
 * @param {string} sha256
 * @param {'small'|'large'} size
 */
export function thumbnailUrl(itemPath, sha256, size = 'small') {
  return `${itemPath}/thumbnail${qs({ size, v: sha256 })}`;
}
