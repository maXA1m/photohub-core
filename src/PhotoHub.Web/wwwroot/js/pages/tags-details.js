import { createPhotoFeedApp } from '../composables/usePhotoFeed.js';
import { readJsonScript } from '../core/ui.js';

const mountEl = document.getElementById('photo-feed-app');
const tagId = mountEl?.dataset.tagId;
const currentUser = readJsonScript('current-user-data', null);

if (mountEl && tagId) {
  createPhotoFeedApp(mountEl, {
    currentUser,
    pageSize: 8,
    buildUrl: (page, pageSize) =>
      `/api/tags/by-id/${encodeURIComponent(tagId)}/photos?page=${page}&pageSize=${pageSize}`,
  });
}
