/**
 * Live avatar preview with object URL lifecycle cleanup and client-side validation.
 */

import { showToast } from '../core/ui.js';

const MAX_AVATAR_BYTES = 2 * 1024 * 1024;
const ALLOWED_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp', 'image/gif']);

const input = document.getElementById('avatar-file-input');
const previewImg = document.getElementById('avatar-preview');
const fileNameLabel = document.getElementById('avatar-file-name');
const submitBtn = document.getElementById('avatar-submit-btn');

if (input && previewImg) {
  let activeUrl = null;

  const cleanup = () => {
    if (activeUrl) {
      URL.revokeObjectURL(activeUrl);
      activeUrl = null;
    }
  };

  input.addEventListener('change', () => {
    const file = input.files?.[0];
    if (!file) {
      if (submitBtn) {
        submitBtn.disabled = true;
      }
      return;
    }

    if (file.type && !ALLOWED_TYPES.has(file.type)) {
      showToast('Please select a JPEG, PNG, WebP, or GIF image for your avatar.', 'warning');
      input.value = '';
      if (submitBtn) {
        submitBtn.disabled = true;
      }
      return;
    }

    if (file.size > MAX_AVATAR_BYTES) {
      showToast('Avatar image must be 2 MB or smaller.', 'danger');
      input.value = '';
      if (submitBtn) {
        submitBtn.disabled = true;
      }
      return;
    }

    cleanup();
    activeUrl = URL.createObjectURL(file);
    previewImg.src = activeUrl;

    if (fileNameLabel) {
      fileNameLabel.textContent = file.name;
    }
    if (submitBtn) {
      submitBtn.disabled = false;
    }
  });

  window.addEventListener('pagehide', cleanup);
}
