/**
 * Modern Clipboard API and Web Share API helpers (zero execCommand, zero hardcoded hostnames).
 */

import { showToast } from './ui.js';

export function buildPhotoUrl(photoId) {
  return new URL(`/photos/${encodeURIComponent(photoId)}`, window.location.origin).href;
}

export async function copyPhotoLink(photoId) {
  const url = buildPhotoUrl(photoId);

  if (!navigator.clipboard?.writeText) {
    showToast('Clipboard access is unavailable in this browser context.', 'warning');
    return false;
  }

  try {
    await navigator.clipboard.writeText(url);
    showToast('Photo link copied to clipboard.', 'success');
    return true;
  } catch {
    showToast('Could not copy the photo link.', 'danger');
    return false;
  }
}

export async function sharePhoto(photo) {
  if (!photo?.id) {
    return false;
  }

  const url = buildPhotoUrl(photo.id);
  const title = photo.owner?.userName
    ? `Photo by @${photo.owner.userName} on PhotoHub`
    : 'PhotoHub';
  const text = photo.description?.trim() || 'Check out this photo on PhotoHub';

  if (typeof navigator.share === 'function') {
    try {
      await navigator.share({ title, text, url });
      return true;
    } catch (error) {
      if (error?.name === 'AbortError') {
        return false;
      }
      return copyPhotoLink(photo.id);
    }
  }

  return copyPhotoLink(photo.id);
}
