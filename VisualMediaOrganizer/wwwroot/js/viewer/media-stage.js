// The media area of the viewer: the original image (with zoom/pan), the HTML5 video player, or the large thumbnail
// with a note for formats the browser cannot display, unplayable videos and unavailable staging sources.
import { el, replace } from '../core/dom.js';
import { attachImageZoom } from './image-zoom.js';

/** What the stage shows for an item (library detail or staged item detail). */
function plan(source, detail) {
  const displayable = source.kind === 'library' ? detail.browserCanDisplay : !detail.isBrowserUnsupported;
  if (source.kind === 'staging' && !detail.isSourceAvailable) {
    return { mode: 'still', note: 'Source unavailable: none of the source paths can be reached.' };
  }
  if (!displayable) {
    return { mode: 'still', note: 'This format cannot be displayed in the browser. A preview is shown instead.' };
  }
  return { mode: detail.mediaType === 'video' ? 'video' : 'image', note: null };
}

/**
 * @param {import('../grid/grid-source.js').GridSource} source
 * @param {{ onDimensions: (width: number|null, height: number|null) => void }} options
 */
export function createMediaStage(source, { onDimensions }) {
  const box = el('div', { class: 'stage-box' });
  const note = el('p', { class: 'stage-note', hidden: true });
  const zoomButton = el('button', { class: 'button button-small', type: 'button', hidden: true }, '100 %');
  const element = el('div', { class: 'viewer-stage' }, box, el('div', { class: 'stage-footer' }, note, zoomButton));
  let zoom = null;

  zoomButton.addEventListener('click', () => {
    if (zoom) zoomButton.textContent = zoom.toggle() === 'fit' ? '100 %' : 'Fit';
  });

  const showNote = (text) => {
    note.textContent = text || '';
    note.hidden = !text;
  };

  const showStill = (detail, text) => {
    const img = el('img', { class: 'stage-still', src: source.thumbUrl(detail, 'large'), alt: detail.fileName });
    replace(box, img);
    zoom = null;
    zoomButton.hidden = true;
    showNote(text);
    onDimensions(null, null);
  };

  const showImage = (detail) => {
    const img = el('img', { class: 'stage-image', src: source.contentUrl(detail.id), alt: detail.fileName, draggable: 'false' });
    img.addEventListener('load', () => onDimensions(img.naturalWidth, img.naturalHeight));
    img.addEventListener('error', () => showStill(detail, 'The image could not be loaded. A preview is shown instead.'));
    // A fresh frame per image, so zoom listeners never pile up on the reused box.
    const frame = el('div', { class: 'zoom-frame' }, img);
    replace(box, frame);
    zoom = attachImageZoom(frame, img);
    zoomButton.textContent = '100 %';
    zoomButton.hidden = false;
  };

  const showVideo = (detail) => {
    const video = el('video', {
      class: 'stage-video', controls: true, preload: 'metadata',
      poster: source.thumbUrl(detail, 'large'), src: source.contentUrl(detail.id),
    });
    video.addEventListener('loadedmetadata', () => onDimensions(video.videoWidth || null, video.videoHeight || null));
    video.addEventListener('error', () => showStill(detail, 'This video cannot be played in the browser.'));
    replace(box, video);
  };

  return {
    element,
    show(detail) {
      zoom = null;
      zoomButton.hidden = true;
      showNote(null);
      onDimensions(null, null);
      const { mode, note: text } = plan(source, detail);
      if (mode === 'image') showImage(detail);
      else if (mode === 'video') showVideo(detail);
      else showStill(detail, text);
    },
    /** Stops playback when the viewer closes or moves on. */
    clear() {
      replace(box);
    },
    /** True if the item would be shown as the original image (worth preloading). */
    isPreloadableImage(detail) {
      return plan(source, detail).mode === 'image';
    },
  };
}
