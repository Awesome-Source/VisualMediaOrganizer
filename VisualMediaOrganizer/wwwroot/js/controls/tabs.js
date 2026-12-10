// Accessible tabs (ARIA tablist; arrow keys move between tabs).
import { el } from '../core/dom.js';

/** tabs: [{ key, label }]; onSelect(key). */
export function createTabs(tabs, onSelect, label) {
  const buttons = tabs.map((tab) => el('button', {
    type: 'button', role: 'tab', class: 'tab', id: `tab-${tab.key}`,
    onClick: () => select(tab.key, true),
  }, tab.label));

  const element = el('div', { class: 'tabs', role: 'tablist', 'aria-label': label }, buttons);
  element.addEventListener('keydown', (event) => {
    const index = buttons.indexOf(document.activeElement);
    if (index < 0) return;
    const offset = event.key === 'ArrowRight' ? 1 : event.key === 'ArrowLeft' ? -1 : 0;
    if (!offset) return;
    const nextIndex = (index + offset + buttons.length) % buttons.length;
    buttons[nextIndex].focus();
    select(tabs[nextIndex].key, true);
  });

  function select(key, notify) {
    tabs.forEach((tab, i) => {
      const selected = tab.key === key;
      buttons[i].setAttribute('aria-selected', String(selected));
      buttons[i].tabIndex = selected ? 0 : -1;
    });
    if (notify) onSelect(key);
  }

  return { element, select: (key) => select(key, false) };
}
