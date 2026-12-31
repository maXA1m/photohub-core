import { createPhotoFeedApp } from '../composables/usePhotoFeed.js';
import { readJsonScript } from '../core/ui.js';

const currentUser = readJsonScript('current-user-data', null);

createPhotoFeedApp('#photo-feed-app', {
  currentUser,
  pageSize: 8,
  removeOnUnbookmark: true,
  buildUrl: (page, pageSize) => `/api/users/me/bookmarks?page=${page}&pageSize=${pageSize}`,
});
