/**
 * Reusable Vue 3 Composition API photo feed composable & mount helper.
 * Powers Explore, Home Feed, Tag Details, Bookmarks, User Details, and Photo Search.
 */

import { createApp, nextTick, onBeforeUnmount, onMounted, reactive, ref, watch } from 'vue';
import { apiDelete, apiGet, apiPost } from '../core/api.js';
import { copyPhotoLink, sharePhoto } from '../core/clipboard.js';
import {
  formatAperture,
  formatDate,
  formatExposure,
  formatFocalLength,
  formatIso,
  hasCameraMetadata,
} from '../core/format.js';
import { closeDialog, isImeComposing, openDialog, showToast, withLoading } from '../core/ui.js';

export function usePhotoFeed({
  buildUrl,
  pageSize = 8,
  currentUser = null,
  autoLoad = true,
  removeOnUnbookmark = false,
} = {}) {
  const posts = ref([]);
  const page = ref(0);
  const totalCount = ref(0);
  const hasMore = ref(true);
  const isLoading = ref(false);
  const hasLoadedOnce = ref(false);
  const loadError = ref('');

  const commentDrafts = reactive({});
  const submittingComments = reactive({});

  const sentinelRef = ref(null);
  const likesDialogRef = ref(null);
  const metadataDialogRef = ref(null);
  const reportDialogRef = ref(null);

  const activeLikesPhoto = ref(null);
  const activeMetadataPhoto = ref(null);
  const activeReportPhoto = ref(null);
  const reportReason = ref('');
  const isSubmittingReport = ref(false);

  const isAuthenticated = Boolean(currentUser?.userName);
  const canShare = typeof navigator.share === 'function';

  let observer = null;
  let scrollFrameId = null;

  function isSentinelNearViewport() {
    const el = sentinelRef.value;
    if (!el) {
      return false;
    }

    const rect = el.getBoundingClientRect();
    if (rect.width === 0 && rect.height === 0) {
      return false;
    }

    return rect.top <= window.innerHeight + 360;
  }

  function scheduleViewportCheck() {
    if (scrollFrameId !== null || !hasMore.value || isLoading.value) {
      return;
    }

    scrollFrameId = window.requestAnimationFrame(() => {
      scrollFrameId = null;
      if (hasMore.value && !isLoading.value && isSentinelNearViewport()) {
        loadNextPage();
      }
    });
  }

  async function loadNextPage() {
    if (isLoading.value || !hasMore.value) {
      return;
    }

    isLoading.value = true;
    loadError.value = '';

    let loadedNewItems = false;

    try {
      const url = buildUrl(page.value, pageSize);
      const result = await withLoading(() => apiGet(url));
      const incoming = Array.isArray(result?.items) ? result.items : [];

      const existingIds = new Set(posts.value.map((item) => item.id));
      for (const photo of incoming) {
        if (!existingIds.has(photo.id)) {
          posts.value.push(photo);
          existingIds.add(photo.id);
          loadedNewItems = true;
        }
      }

      totalCount.value = typeof result?.totalCount === 'number' ? result.totalCount : posts.value.length;
      hasMore.value = Boolean(result?.hasMore) && incoming.length > 0;
      page.value += 1;
      hasLoadedOnce.value = true;
    } catch (error) {
      loadError.value = error?.message || 'Unable to load photos.';
      showToast(loadError.value, 'danger');
    } finally {
      isLoading.value = false;
      if (loadedNewItems && hasMore.value) {
        await nextTick();
        if (isSentinelNearViewport()) {
          loadNextPage();
        }
      }
    }
  }

  async function resetAndLoad() {
    posts.value = [];
    page.value = 0;
    totalCount.value = 0;
    hasMore.value = true;
    hasLoadedOnce.value = false;
    loadError.value = '';
    await loadNextPage();
  }

  function requireAuth() {
    if (isAuthenticated) {
      return true;
    }

    showToast('Please sign in to interact with photos.', 'warning');
    return false;
  }

  async function toggleLike(post) {
    if (!requireAuth() || !post) {
      return;
    }

    const wasLiked = Boolean(post.liked);
    const previousLikes = Array.isArray(post.likes) ? [...post.likes] : [];

    post.liked = !wasLiked;
    if (!wasLiked) {
      const optimisticOwner = {
        id: currentUser.id ?? 0,
        userName: currentUser.userName,
        realName: currentUser.realName ?? null,
        avatarUrl: currentUser.avatarUrl ?? '/images/defaults/def-male-logo.png',
        isVerified: Boolean(currentUser.isVerified),
      };
      if (!post.likes.some((like) => like.owner?.userName === currentUser.userName)) {
        post.likes = [
          {
            id: -Date.now(),
            createdAtUtc: new Date().toISOString(),
            owner: optimisticOwner,
          },
          ...post.likes,
        ];
      }
    } else {
      post.likes = post.likes.filter((like) => like.owner?.userName !== currentUser.userName);
    }

    try {
      if (wasLiked) {
        await apiDelete(`/api/photos/${post.id}/likes`);
      } else {
        await apiPost(`/api/photos/${post.id}/likes`);
      }
    } catch (error) {
      post.liked = wasLiked;
      post.likes = previousLikes;
      showToast(error?.message || 'Could not update like status.', 'danger');
    }
  }

  async function toggleBookmark(post) {
    if (!requireAuth() || !post) {
      return;
    }

    const wasBookmarked = Boolean(post.bookmarked);
    post.bookmarked = !wasBookmarked;

    try {
      if (wasBookmarked) {
        await apiDelete(`/api/photos/${post.id}/bookmark`);
        showToast('Removed from bookmarks.', 'info');
        if (removeOnUnbookmark) {
          posts.value = posts.value.filter((item) => item.id !== post.id);
          totalCount.value = Math.max(0, totalCount.value - 1);
        }
      } else {
        await apiPost(`/api/photos/${post.id}/bookmark`);
        showToast('Saved to bookmarks.', 'success');
      }
    } catch (error) {
      post.bookmarked = wasBookmarked;
      showToast(error?.message || 'Could not update bookmark.', 'danger');
    }
  }

  async function submitComment(post) {
    if (!requireAuth() || !post) {
      return;
    }

    const draft = (commentDrafts[post.id] ?? '').trim();
    if (!draft || submittingComments[post.id]) {
      return;
    }

    submittingComments[post.id] = true;

    try {
      const created = await apiPost(`/api/photos/${post.id}/comments`, { text: draft });
      if (created) {
        post.comments = [...(post.comments ?? []), created];
      }
      commentDrafts[post.id] = '';
    } catch (error) {
      showToast(error?.message || 'Could not post comment.', 'danger');
    } finally {
      submittingComments[post.id] = false;
    }
  }

  function onCommentKeydown(event, post) {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      if (isImeComposing(event)) {
        return;
      }
      submitComment(post);
    }
  }

  function canDeleteComment(comment, post) {
    if (!isAuthenticated || !comment) {
      return false;
    }

    if (currentUser.isAdmin) {
      return true;
    }

    return (
      comment.owner?.userName === currentUser.userName ||
      post?.owner?.userName === currentUser.userName
    );
  }

  async function deleteComment(post, commentId) {
    if (!requireAuth() || !post) {
      return;
    }

    try {
      await apiDelete(`/api/comments/${commentId}`);
      post.comments = (post.comments ?? []).filter((comment) => comment.id !== commentId);
      showToast('Comment deleted.', 'info');
    } catch (error) {
      showToast(error?.message || 'Could not delete comment.', 'danger');
    }
  }

  async function openLikesModal(post) {
    activeLikesPhoto.value = post;
    await nextTick();
    openDialog(likesDialogRef.value);
  }

  function closeLikesModal() {
    closeDialog(likesDialogRef.value);
  }

  async function openMetadataModal(post) {
    activeMetadataPhoto.value = post;
    await nextTick();
    openDialog(metadataDialogRef.value);
  }

  function closeMetadataModal() {
    closeDialog(metadataDialogRef.value);
  }

  async function openReportModal(post) {
    if (!requireAuth() || !post) {
      return;
    }

    activeReportPhoto.value = post;
    reportReason.value = '';
    await nextTick();
    openDialog(reportDialogRef.value);
  }

  function closeReportModal() {
    closeDialog(reportDialogRef.value);
  }

  async function submitReport() {
    const target = activeReportPhoto.value;
    const reason = reportReason.value.trim();

    if (!target || !reason || isSubmittingReport.value) {
      return;
    }

    isSubmittingReport.value = true;

    try {
      await apiPost(`/api/photos/${target.id}/reports`, { reason });
      closeReportModal();
      reportReason.value = '';
      showToast('Report submitted. Thank you for helping keep PhotoHub safe.', 'success');
    } catch (error) {
      showToast(error?.message || 'Could not submit report.', 'danger');
    } finally {
      isSubmittingReport.value = false;
    }
  }

  function setupObserver() {
    if (observer) {
      observer.disconnect();
      observer = null;
    }

    if (!sentinelRef.value || typeof IntersectionObserver !== 'function') {
      return;
    }

    observer = new IntersectionObserver(
      (entries) => {
        if (entries.some((entry) => entry.isIntersecting) && hasMore.value && !isLoading.value) {
          loadNextPage();
        }
      },
      { rootMargin: '360px 0px' },
    );

    observer.observe(sentinelRef.value);
  }

  watch(sentinelRef, () => {
    setupObserver();
  });

  onMounted(() => {
    setupObserver();
    window.addEventListener('scroll', scheduleViewportCheck, { passive: true });
    window.addEventListener('resize', scheduleViewportCheck, { passive: true });
    if (autoLoad) {
      loadNextPage();
    }
  });

  onBeforeUnmount(() => {
    if (observer) {
      observer.disconnect();
      observer = null;
    }
    if (scrollFrameId !== null) {
      window.cancelAnimationFrame(scrollFrameId);
      scrollFrameId = null;
    }
    window.removeEventListener('scroll', scheduleViewportCheck);
    window.removeEventListener('resize', scheduleViewportCheck);
  });

  return {
    posts,
    page,
    totalCount,
    hasMore,
    isLoading,
    hasLoadedOnce,
    loadError,
    isAuthenticated,
    currentUser,
    canShare,
    commentDrafts,
    submittingComments,
    sentinelRef,
    likesDialogRef,
    metadataDialogRef,
    reportDialogRef,
    activeLikesPhoto,
    activeMetadataPhoto,
    activeReportPhoto,
    reportReason,
    isSubmittingReport,
    loadNextPage,
    resetAndLoad,
    toggleLike,
    toggleBookmark,
    submitComment,
    onCommentKeydown,
    canDeleteComment,
    deleteComment,
    openLikesModal,
    closeLikesModal,
    openMetadataModal,
    closeMetadataModal,
    openReportModal,
    closeReportModal,
    submitReport,
    copyPhotoLink,
    sharePhoto,
    formatDate,
    formatExposure,
    formatAperture,
    formatFocalLength,
    formatIso,
    hasCameraMetadata,
  };
}

export function createPhotoFeedApp(mountSelector, options) {
  const root = typeof mountSelector === 'string' ? document.querySelector(mountSelector) : mountSelector;
  if (!root) {
    return null;
  }

  const app = createApp({
    setup() {
      return usePhotoFeed(options);
    },
  });

  app.mount(root);
  return app;
}
