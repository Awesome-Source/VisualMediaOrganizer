// Tags page: tabs for labels, locations and people; a paginated table with search; create, inline rename (an existing
// name offers a merge), merge, delete with usage warning. Names open the filtered library.
import { api, qs } from '../core/api.js';
import { el, replace, setBlocked, debounce } from '../core/dom.js';
import { formatCount, formatDateTime } from '../core/format.js';
import { confirmDialog, openDialog } from '../core/dialog.js';
import { guards } from '../core/guards.js';
import { toast } from '../core/toast.js';
import { readQuery, writeQuery } from '../core/url-state.js';
import { initPage } from '../shell/page-shell.js';
import { jobState } from '../shell/job-state.js';
import { createTabs } from '../controls/tabs.js';
import { createPager } from '../controls/pager.js';
import { createTagInput } from '../controls/tag-input.js';

const KINDS = {
  labels: { label: 'Labels', singular: 'label', filter: 'labelId' },
  locations: { label: 'Locations', singular: 'location', filter: 'locationId' },
  people: { label: 'People', singular: 'person', filter: 'personId' },
};
const PAGE_SIZE = 50;

initPage('tags');

let kind = KINDS[readQuery().tab] ? readQuery().tab : 'labels';
let page = 1;
let search = '';

const tabsHost = document.getElementById('tabs');
const panel = document.getElementById('tag-panel');
const searchInput = el('input', { class: 'input input-small', type: 'search', placeholder: 'Search…', 'aria-label': 'Search tags' });
const createInput = el('input', { class: 'input input-small', type: 'text', required: true, 'aria-label': 'New tag name' });
const createButton = el('button', { class: 'button primary button-small', type: 'submit' }, 'Create');
const createForm = el('form', { class: 'inline-form-row' }, createInput, createButton);
const body = el('tbody');
const pager = createPager((p) => load(p));
const guardText = el('p', { class: 'guard-reason' });

const tabs = createTabs(Object.entries(KINDS).map(([key, k]) => ({ key, label: k.label })), (key) => {
  kind = key;
  writeQuery({ tab: key }, { push: false });
  searchInput.value = '';
  search = '';
  renderHeader();
  load(1);
}, 'Tag kinds');
tabsHost.append(tabs.element);
tabs.select(kind);

replace(panel,
  el('div', { class: 'toolbar' }, searchInput, createForm),
  guardText,
  el('div', { class: 'table-wrap' }, el('table', { class: 'table' },
    el('thead', {}, el('tr', {}, ['Name', 'Usage', 'Last used', ''].map((h) => el('th', { text: h })))),
    body)),
  pager.element);
panel.setAttribute('role', 'tabpanel');

const guard = () => guards.libraryAction(jobState.guardState, false);

function renderHeader() {
  createInput.placeholder = `New ${KINDS[kind].singular}…`;
  panel.setAttribute('aria-labelledby', `tab-${kind}`);
}

async function mergeInto(tag, targetId, targetName) {
  try {
    await api.post(`/api/${kind}/${tag.id}/merge-into/${targetId}`);
    toast.success(`“${tag.name}” was merged into “${targetName}”.`);
    load();
    return true;
  } catch (error) {
    toast.fromError(error);
    return false;
  }
}

async function chooseMergeTarget(tag) {
  let target = null;
  const chosen = el('p', { class: 'muted', text: 'No target chosen yet.' });
  const input = createTagInput({
    kind, label: `Target ${KINDS[kind].singular}`, allowCreate: false, showRecent: false,
    onPick: (picked) => {
      target = picked;
      chosen.textContent = `Merge into “${picked.name}”.`;
    },
  });
  const result = await openDialog({
    title: `Merge “${tag.name}”`,
    body: [el('p', { text: `All items with “${tag.name}” get the target instead; “${tag.name}” is deleted.` }), input.element, chosen],
    buttons: [{ label: 'Cancel', value: 'cancel' }, { label: 'Merge', value: 'ok', primary: true }],
    onSubmit: () => {
      if (!target || target.id === tag.id) {
        chosen.textContent = 'Choose another existing tag as the target.';
        return false;
      }
      return true;
    },
  });
  if (result === 'ok') await mergeInto(tag, target.id, target.name);
}

function startRename(tag, nameCell) {
  const input = el('input', { class: 'input input-small', type: 'text', value: tag.name, 'aria-label': `New name for ${tag.name}` });
  const save = el('button', { class: 'button button-small primary', type: 'submit' }, 'Save');
  const cancel = el('button', { class: 'button button-small', type: 'button', onClick: () => load() }, 'Cancel');
  const form = el('form', { class: 'inline-form-row' }, input, save, cancel);
  form.addEventListener('submit', async (event) => {
    event.preventDefault();
    const name = input.value.trim();
    try {
      await api.put(`/api/${kind}/${tag.id}`, { name });
      toast.success(`Renamed to “${name}”.`);
      load();
    } catch (error) {
      const existingId = error.extensions?.existingTagId;
      if (error.status === 409 && existingId) {
        const merge = await confirmDialog('Name already exists',
          `${error.message} Merge “${tag.name}” into the existing ${KINDS[kind].singular} instead?`, { confirmLabel: 'Merge' });
        if (merge) await mergeInto(tag, existingId, name);
      } else {
        toast.fromError(error);
      }
    }
  });
  replace(nameCell, form);
  input.focus();
  input.select();
}

async function remove(tag) {
  const usage = tag.usageCount > 0 ? ` It is used on ${formatCount(tag.usageCount)} item(s) and will be removed from them.` : '';
  const confirmed = await confirmDialog(`Delete ${KINDS[kind].singular}`, `Delete “${tag.name}”?${usage}`, { confirmLabel: 'Delete', danger: true });
  if (!confirmed) return;
  try {
    await api.del(`/api/${kind}/${tag.id}`);
    toast.success(`“${tag.name}” was deleted.`);
    load();
  } catch (error) {
    toast.fromError(error);
  }
}

function row(tag) {
  const blocked = guard();
  const nameCell = el('td', {},
    el('a', { href: `library.html?${KINDS[kind].filter}=${tag.id}` }, tag.name));
  const actions = el('td', {}, el('div', { class: 'button-row' },
    el('button', { class: 'button button-small', type: 'button', onClick: () => startRename(tag, nameCell) }, 'Rename'),
    el('button', { class: 'button button-small', type: 'button', onClick: () => chooseMergeTarget(tag) }, 'Merge…'),
    el('button', { class: 'button button-small danger', type: 'button', onClick: () => remove(tag) }, 'Delete')));
  for (const button of actions.querySelectorAll('button')) setBlocked(button, blocked);
  return el('tr', {}, nameCell, el('td', { text: formatCount(tag.usageCount) }), el('td', { text: formatDateTime(tag.lastUsedUtc) }), actions);
}

async function load(newPage = page) {
  page = newPage;
  try {
    const result = await api.get(`/api/${kind}${qs({ q: search, page, pageSize: PAGE_SIZE })}`);
    replace(body, result.items.length === 0
      ? el('tr', {}, el('td', { colspan: 4, class: 'muted', text: 'Nothing found.' }))
      : result.items.map(row));
    pager.update(result.page, result.pageSize, result.totalCount);
    const blocked = guard();
    setBlocked(createButton, blocked);
    guardText.textContent = blocked || '';
  } catch (error) {
    toast.fromError(error);
  }
}

searchInput.addEventListener('input', debounce(() => {
  search = searchInput.value.trim();
  load(1);
}, 300));

createForm.addEventListener('submit', async (event) => {
  event.preventDefault();
  const name = createInput.value.trim();
  try {
    await api.post(`/api/${kind}`, { name });
    toast.success(`“${name}” created.`);
    createInput.value = '';
    load();
  } catch (error) {
    toast.fromError(error);
  }
});

let lastGuard = guard();
jobState.subscribe(() => {
  if (guard() !== lastGuard) {
    lastGuard = guard();
    load();
  }
});

renderHeader();
load(1);
