// Filter bar of the staging grid: year, kind, decision, has warning and file name. Sort comes from the grid toolbar.
import { el, replace, debounce } from '../../core/dom.js';

function select(label, options, onChange) {
  const node = el('select', { class: 'input input-small', 'aria-label': label },
    options.map(([value, text]) => el('option', { value }, text)));
  node.addEventListener('change', () => onChange(node.value));
  return node;
}

/** onChange(changes) receives the changed query fields. */
export function createStagingFilterBar(host, { onChange }) {
  const year = select('Year', [['', 'All years']], (value) => onChange({ year: value ? Number(value) : null }));
  const kind = select('Kind', [['', 'Needing a decision'], ['new', 'New'], ['knownIrrelevant', 'Known irrelevant']],
    (value) => onChange({ kind: value || null, needsDecision: value ? null : true }));
  const decision = select('Decision', [['', 'Any decision'], ['undecided', 'Undecided'], ['collection', 'Collection'], ['irrelevant', 'Irrelevant']],
    (value) => onChange({ decision: value || null }));
  const warning = select('Has warning', [['', 'Warnings: any'], ['true', 'With warning'], ['false', 'Without warning']],
    (value) => onChange({ hasWarning: value || null }));
  const search = el('input', { class: 'input input-small', type: 'search', placeholder: 'File name…', 'aria-label': 'Search file name' });
  search.addEventListener('input', debounce(() => onChange({ q: search.value.trim() || null }), 300));

  host.append(el('div', { class: 'filter-bar' }, year, kind, decision, warning, search));

  return {
    set(query) {
      year.value = query.year ? String(query.year) : '';
      kind.value = query.kind || '';
      decision.value = query.decision || '';
      warning.value = query.hasWarning ?? '';
      search.value = query.q || '';
    },
    /** The years offered by the year filter (the years of the import); keeps the current choice if still offered. */
    setYears(years) {
      const current = year.value;
      replace(year, el('option', { value: '' }, 'All years'),
        [...years].sort((a, b) => b - a).map((y) => el('option', { value: String(y) }, String(y))));
      year.value = years.some((y) => String(y) === current) ? current : '';
    },
  };
}
