/**
 * Shared UI utilities: ref-counted top preloader bar, accessible textContent-only
 * toast notifications, native <dialog> helpers with light-dismiss fallback,
 * and IME-safe Enter detection.
 */

let activeLoadingCount = 0;
let toastTimerId = null;
const lightDismissWired = new WeakSet();

const TOAST_CLASSES = ['is-info', 'is-success', 'is-warning', 'is-danger'];

function updatePreloaderState() {
  const preloader = document.getElementById('preloader');
  if (!preloader) {
    return;
  }

  const isLoading = activeLoadingCount > 0;
  preloader.classList.toggle('is-active', isLoading);
  preloader.dataset.loading = isLoading ? 'true' : 'false';

  if (isLoading) {
    preloader.removeAttribute('data-hidden');
  } else {
    preloader.setAttribute('data-hidden', '');
  }
}

export async function withLoading(fn) {
  activeLoadingCount += 1;
  updatePreloaderState();

  try {
    return await fn();
  } finally {
    activeLoadingCount = Math.max(0, activeLoadingCount - 1);
    updatePreloaderState();
  }
}

export function showToast(text, type = 'info', durationMs = 3600) {
  const toastEl = document.getElementById('message');
  if (!toastEl) {
    return;
  }

  if (toastTimerId !== null) {
    window.clearTimeout(toastTimerId);
    toastTimerId = null;
  }

  toastEl.classList.remove(...TOAST_CLASSES);
  const typeClass = TOAST_CLASSES.includes(`is-${type}`) ? `is-${type}` : 'is-info';
  toastEl.classList.add(typeClass);

  // Never use innerHTML for toast content.
  toastEl.textContent = String(text ?? '');
  toastEl.hidden = false;

  if (durationMs > 0) {
    toastTimerId = window.setTimeout(() => {
      toastEl.hidden = true;
      toastEl.textContent = '';
      toastTimerId = null;
    }, durationMs);
  }
}

export function wireDialogLightDismiss(dialogEl) {
  if (!dialogEl || lightDismissWired.has(dialogEl)) {
    return;
  }

  lightDismissWired.add(dialogEl);

  // Fallback for browsers without native <dialog closedby="any"> support (e.g. Safari).
  if (!('closedBy' in HTMLDialogElement.prototype)) {
    dialogEl.addEventListener('click', (event) => {
      if (event.target !== dialogEl) {
        return;
      }

      const rect = dialogEl.getBoundingClientRect();
      const insideContent =
        rect.top <= event.clientY &&
        event.clientY <= rect.top + rect.height &&
        rect.left <= event.clientX &&
        event.clientX <= rect.left + rect.width;

      if (!insideContent) {
        dialogEl.close();
      }
    });
  }
}

export function openDialog(dialogEl) {
  if (!dialogEl) {
    return;
  }

  wireDialogLightDismiss(dialogEl);

  if (!dialogEl.open) {
    dialogEl.showModal();
  }
}

export function closeDialog(dialogEl) {
  if (dialogEl?.open) {
    dialogEl.close();
  }
}

/**
 * Guards custom Enter-to-submit handlers against premature submission while
 * an Input Method Editor (IME) is composing text (including Safari's keyCode 229).
 */
export function isImeComposing(event) {
  return Boolean(event?.isComposing || event?.keyCode === 229);
}

/**
 * Safely parses JSON embedded in a <script type="application/json"> tag.
 */
export function readJsonScript(elementId, fallback = null) {
  const el = document.getElementById(elementId);
  if (!el?.textContent) {
    return fallback;
  }

  try {
    return JSON.parse(el.textContent);
  } catch {
    return fallback;
  }
}
