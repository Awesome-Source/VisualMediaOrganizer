// Fit / 100 % / wheel zoom and drag-to-pan for the viewer image.

const MAX_SCALE = 8;

/**
 * @param {HTMLElement} container  the clipping box (position: relative; overflow: hidden)
 * @param {HTMLImageElement} img   positioned at the center of the container
 * @returns {{ toggle: () => string, reset: () => void, mode: () => string }}
 */
export function attachImageZoom(container, img) {
  let scale = 1;
  let fit = true;
  let tx = 0;
  let ty = 0;

  const fitScale = () => {
    if (!img.naturalWidth) return 1;
    return Math.min(container.clientWidth / img.naturalWidth, container.clientHeight / img.naturalHeight, 1);
  };

  const apply = () => {
    if (fit) {
      scale = fitScale();
      tx = 0;
      ty = 0;
    }
    img.style.transform = `translate(-50%, -50%) translate(${tx}px, ${ty}px) scale(${scale})`;
    img.style.cursor = scale > fitScale() + 0.001 ? 'grab' : 'default';
  };

  img.addEventListener('load', () => {
    fit = true;
    apply();
  });
  const observer = new ResizeObserver(() => (container.isConnected ? apply() : observer.disconnect()));
  observer.observe(container);

  container.addEventListener('wheel', (event) => {
    if (!img.naturalWidth) return;
    event.preventDefault();
    const factor = Math.exp(-event.deltaY / 500);
    scale = Math.min(MAX_SCALE, Math.max(fitScale(), scale * factor));
    fit = scale <= fitScale() + 0.001;
    apply();
  }, { passive: false });

  let drag = null;
  img.addEventListener('pointerdown', (event) => {
    if (scale <= fitScale() + 0.001) return;
    event.preventDefault();
    drag = { x: event.clientX - tx, y: event.clientY - ty };
    img.setPointerCapture(event.pointerId);
    img.style.cursor = 'grabbing';
  });
  img.addEventListener('pointermove', (event) => {
    if (!drag) return;
    tx = event.clientX - drag.x;
    ty = event.clientY - drag.y;
    apply();
  });
  img.addEventListener('pointerup', () => {
    drag = null;
    apply();
  });

  return {
    /** Switches between fit and 100 %; returns the new mode. */
    toggle() {
      fit = !fit;
      if (!fit) {
        scale = 1;
        tx = 0;
        ty = 0;
      }
      apply();
      return fit ? 'fit' : 'actual';
    },
    reset() {
      fit = true;
      apply();
    },
    mode: () => (fit ? 'fit' : 'actual'),
  };
}
