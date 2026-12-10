// Header button that switches between the dark and the light theme.
import { el } from '../core/dom.js';
import { currentTheme, toggleTheme, DARK } from './theme.js';

/** Creates the toggle button; its icon and label always describe the theme a click switches to. */
export function createThemeToggle() {
  const button = el('button', { type: 'button', class: 'icon-button theme-toggle' });

  const render = () => {
    const isDark = currentTheme() === DARK;
    const label = isDark ? 'Switch to light mode' : 'Switch to dark mode';
    button.textContent = isDark ? '☀' : '☾';
    button.title = label;
    button.setAttribute('aria-label', label);
  };

  button.addEventListener('click', () => {
    toggleTheme();
    render();
  });
  render();
  return button;
}
