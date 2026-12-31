import { createPhotoFeedApp } from '../composables/usePhotoFeed.js';
import { readJsonScript } from '../core/ui.js';

const currentUser = readJsonScript('current-user-data', null);

createPhotoFeedApp('#photo-feed-app', {
  currentUser,
  pageSize: 8,
  buildUrl: (page, pageSize) => `/api/photos/feed?page=${page}&pageSize=${pageSize}`,
});
