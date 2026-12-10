// Shared frame of every page: top navigation, the background-jobs indicator, the theme toggle and the toast region.
import { el } from '../core/dom.js';
import { jobState } from './job-state.js';
import { mountJobIndicator } from './job-indicator.js';
import { createThemeToggle } from './theme-toggle.js';

const pages = [
  { key: 'dashboard', href: 'index.html', label: 'Dashboard' },
  { key: 'library', href: 'library.html', label: 'Library' },
  { key: 'import', href: 'import.html', label: 'Import' },
  { key: 'collections', href: 'collections.html', label: 'Collections' },
  { key: 'tags', href: 'tags.html', label: 'Tags' },
  { key: 'settings', href: 'settings.html', label: 'Settings' },
];

/** Fills the <header id="app-header"> of the page and connects the global job stream. */
export function initPage(activeKey) {
  const header = document.getElementById('app-header');
  const indicator = el('div', { class: 'job-indicator', 'aria-live': 'polite', 'aria-label': 'Background jobs' });
  const nav = el('nav', { class: 'main-nav', 'aria-label': 'Main' },
    el('ul', {}, pages.map((page) => el('li', {},
      el('a', { href: page.href, class: page.key === activeKey ? 'active' : null, 'aria-current': page.key === activeKey ? 'page' : null }, page.label)))));

  header.append(el('a', { class: 'brand', href: 'index.html' }, 'VisualMediaOrganizer'), nav, indicator, createThemeToggle());
  if (!document.getElementById('toasts')) {
    document.body.append(el('div', { id: 'toasts', class: 'toasts', role: 'status', 'aria-live': 'polite' }));
  }

  mountJobIndicator(indicator);
  jobState.start();
}
