// Metadata of the current viewer item: file data, dimensions (read in the browser), SHA-256 (copyable), and the
// library (collection, store path/status) or staging (kind, decision, sources, warnings) specifics.
import { el, replace } from '../core/dom.js';
import { enumLabel, formatDateTime, formatSize } from '../core/format.js';
import { toast } from '../core/toast.js';

function row(label, ...value) {
  return [el('dt', { text: label }), el('dd', {}, ...value)];
}

function decisionText(detail) {
  if (detail.kind === 'alreadyInLibrary') return 'Already in library (no decision needed)';
  if (detail.decision === 'collection') return detail.collectionName;
  return enumLabel(detail.decision);
}

export function createMetadataPanel(kind) {
  const list = el('dl', { class: 'metadata' });
  const dimensions = el('span', { text: '–' });
  const element = el('section', { class: 'viewer-metadata', 'aria-label': 'Metadata' }, el('h3', { class: 'panel-title', text: 'Details' }), list);

  const copyButton = (text) => el('button', {
    class: 'button button-small', type: 'button',
    onClick: async () => {
      try {
        await navigator.clipboard.writeText(text);
        toast.success('SHA-256 copied.');
      } catch {
        toast.error('Copying is not possible in this browser.');
      }
    },
  }, 'Copy');

  return {
    element,
    show(detail) {
      dimensions.textContent = '–';
      const common = [
        row('File name', el('span', { class: 'break', text: detail.fileName })),
        row('Size', formatSize(detail.fileSize)),
        row('Dimensions', dimensions),
        row('File created', formatDateTime(detail.fileCreatedAtUtc, true)),
        row('File modified', formatDateTime(detail.fileModifiedAtUtc, true)),
        row('Year', String(detail.year)),
        row('SHA-256', el('code', { class: 'hash', text: detail.sha256 }), ' ', copyButton(detail.sha256)),
      ];
      const specific = kind === 'library'
        ? [
          row('Collection', detail.collectionName),
          row('Store path', el('span', { class: 'break', text: detail.storedPath })),
        ]
        : [
          row('Kind', el('span', { class: detail.kind === 'knownIrrelevant' ? 'error-text' : null, text: enumLabel(detail.kind) })),
          row('Decision', decisionText(detail)),
          detail.detectedCollectionName ? row('Detected', `${detail.detectedCollectionName} (${detail.detectedYear})`) : null,
          detail.importError ? row('Import error', el('span', { class: 'error-text', text: detail.importError })) : null,
          row('Sources', el('ul', { class: 'plain-list' }, detail.sources.map((s) => el('li', { class: s.available ? null : 'muted' },
            el('span', { class: 'break', text: s.path }), s.available ? '' : ' (unavailable)')))),
          detail.warnings.length ? row('Warnings', el('ul', { class: 'plain-list' }, detail.warnings.map((w) => el('li', { text: w.message })))) : null,
        ];
      replace(list, common, specific);
    },
    setDimensions(width, height) {
      dimensions.textContent = width && height ? `${width} × ${height} px` : '–';
    },
  };
}
