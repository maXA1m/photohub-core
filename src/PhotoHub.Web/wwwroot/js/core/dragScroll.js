/**
 * Pointer-events horizontal drag-to-scroll helper for .is-filters-picker
 * (replaces Vue 2-only vue-dragscroll).
 */

const DRAG_THRESHOLD_PX = 5;

export function enableDragScroll(element) {
  if (!element) {
    return () => {};
  }

  let pointerDown = false;
  let dragged = false;
  let startX = 0;
  let startScrollLeft = 0;
  let activePointerId = null;

  const onPointerDown = (event) => {
    if (event.pointerType === 'mouse' && event.button !== 0) {
      return;
    }

    pointerDown = true;
    dragged = false;
    startX = event.clientX;
    startScrollLeft = element.scrollLeft;
    activePointerId = event.pointerId;
  };

  const onPointerMove = (event) => {
    if (!pointerDown || event.pointerId !== activePointerId) {
      return;
    }

    const deltaX = event.clientX - startX;
    if (!dragged && Math.abs(deltaX) > DRAG_THRESHOLD_PX) {
      dragged = true;
      element.classList.add('is-dragging');
      if (typeof element.setPointerCapture === 'function') {
        try {
          element.setPointerCapture(event.pointerId);
        } catch {
          // Ignore if pointer cannot be captured
        }
      }
    }

    if (dragged) {
      element.scrollLeft = startScrollLeft - deltaX;
    }
  };

  const endDrag = (event) => {
    if (!pointerDown || (activePointerId !== null && event.pointerId !== activePointerId)) {
      return;
    }

    pointerDown = false;
    element.classList.remove('is-dragging');
    activePointerId = null;
  };

  const onClickCapture = (event) => {
    if (dragged) {
      dragged = false;
      event.preventDefault();
      event.stopPropagation();
    }
  };

  element.addEventListener('pointerdown', onPointerDown);
  element.addEventListener('pointermove', onPointerMove);
  element.addEventListener('pointerup', endDrag);
  element.addEventListener('pointercancel', endDrag);
  element.addEventListener('pointerleave', endDrag);
  element.addEventListener('click', onClickCapture, true);

  return () => {
    element.removeEventListener('pointerdown', onPointerDown);
    element.removeEventListener('pointermove', onPointerMove);
    element.removeEventListener('pointerup', endDrag);
    element.removeEventListener('pointercancel', endDrag);
    element.removeEventListener('pointerleave', endDrag);
    element.removeEventListener('click', onClickCapture, true);
  };
}
