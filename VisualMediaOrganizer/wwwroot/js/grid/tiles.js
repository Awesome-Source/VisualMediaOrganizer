// Tile rendering for the library grid and the staging grid.
import { el } from '../core/dom.js';
import { formatDateTime, formatSize } from '../core/format.js';

function thumbnail(url) {
  return el('img', { class: 'tile-image', src: url, alt: '', loading: 'lazy', decoding: 'async', draggable: 'false' });
}

function badge(text, cls, title) {
  return el('span', { class: `badge ${cls}`, title, 'aria-label': title, text });
}

function caption(item) {
  return `${item.fileName}\n${formatDateTime(item.fileTimestampUtc)} · ${formatSize(item.fileSize)}`;
}

/** Library tile: thumbnail, video badge and L/O/P state badges. */
export function renderLibraryTile(item, thumbUrl) {
  const flags = el('div', { class: 'tile-flags' },
    badge('L', item.isLabeled ? 'flag done' : 'flag', item.isLabeled ? 'Labeled' : 'Missing labels'),
    badge('O', item.isLocated ? 'flag done' : 'flag', item.isLocated ? 'Located' : 'Missing location'),
    badge('P', item.isPeopleTagged ? 'flag done' : 'flag', item.isPeopleTagged ? 'People tagged' : 'Missing people'));

  return el('div', { class: `tile${item.isFullyProcessed ? ' processed' : ''}`, title: caption(item) },
    thumbnail(thumbUrl(item)),
    item.mediaType === 'video' ? badge('▶', 'video', 'Video') : null,
    flags);
}

function decisionText(item) {
  if (item.kind === 'alreadyInLibrary') return 'In library';
  if (item.decision === 'irrelevant') return 'Irrelevant';
  if (item.decision === 'collection') return item.collectionName;
  return 'Undecided';
}

/** Staging tile: decision chip, red outline for known-irrelevant items, warning and error badges. */
export function renderStagingTile(item, thumbUrl) {
  const classes = ['tile', `decision-${item.decision}`];
  if (item.kind === 'knownIrrelevant') classes.push('known-irrelevant');
  if (item.importError) classes.push('has-error');

  const badges = el('div', { class: 'tile-badges' },
    item.hasWarning ? badge('⚠', 'warning', 'Has a warning') : null,
    item.hasYearConflict ? badge('Y', 'warning', `Year conflict: folder year ${item.year}`) : null,
    item.isBrowserUnsupported ? badge('U', 'neutral', 'The browser cannot display this format') : null,
    item.importError ? badge('!', 'status-failed', `Import failed: ${item.importError}`) : null);

  const title = `${caption(item)}\n${decisionText(item)}${item.kind === 'knownIrrelevant' ? ' · known irrelevant' : ''}`;
  return el('div', { class: classes.join(' '), title },
    thumbnail(thumbUrl(item)),
    item.mediaType === 'video' ? badge('▶', 'video', 'Video') : null,
    badges,
    el('span', { class: `tile-decision decision-chip-${item.decision}`, text: decisionText(item) }));
}
