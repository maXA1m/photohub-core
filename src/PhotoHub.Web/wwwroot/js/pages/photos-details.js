import { createApp, nextTick, onMounted, ref } from 'vue';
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
import {
  closeDialog,
  isImeComposing,
  openDialog,
  readJsonScript,
  showToast,
  withLoading,
} from '../core/ui.js';

const mountEl = document.getElementById('photo-details-app');
const bootData = readJsonScript('photo-details-data', null);

if (mountEl && bootData?.photoId) {
  const currentUser = bootData.currentUser ?? null;
  const isAuthenticated = Boolean(currentUser?.userName);

  createApp({
    setup() {
      const post = ref(bootData.initialPhoto ?? null);
      const recommendations = ref([]);
      const isLoadingRecommendations = ref(false);
      const commentDraft = ref('');
      const isSubmittingComment = ref(false);
      const reportReason = ref('');
      const isSubmittingReport = ref(false);

      const likesDialogRef = ref(null);
      const metadataDialogRef = ref(null);
      const reportDialogRef = ref(null);
      const deleteDialogRef = ref(null);

      const canShare = typeof navigator.share === 'function';

      async function loadPhotoAndRecommendations() {
        try {
          if (!post.value) {
            post.value = await withLoading(() =>
              apiGet(`/api/photos/${encodeURIComponent(bootData.photoId)}`),
            );
          }
        } catch (error) {
          showToast(error?.message || 'Unable to load photo details.', 'danger');
          return;
        }

        const tags = Array.isArray(post.value?.tags) ? post.value.tags : [];
        if (tags.length === 0) {
          return;
        }

        isLoadingRecommendations.value = true;
        try {
          const collected = [];
          const seenIds = new Set([post.value.id]);

          for (const tag of tags.slice(0, 2)) {
            const pageData = await apiGet(
              `/api/tags/${encodeURIComponent(tag.name)}/photos?page=0&pageSize=12`,
            );
            const items = Array.isArray(pageData?.items) ? pageData.items : [];
            for (const candidate of items) {
              if (!seenIds.has(candidate.id)) {
                seenIds.add(candidate.id);
                collected.push(candidate);
              }
              if (collected.length >= 8) {
                break;
              }
            }
            if (collected.length >= 8) {
              break;
            }
          }

          recommendations.value = collected;
        } catch {
          // Non-critical recommendations failure
        } finally {
          isLoadingRecommendations.value = false;
        }
      }

      function requireAuth() {
        if (isAuthenticated) {
          return true;
        }
        showToast('Please sign in to interact with photos.', 'warning');
        return false;
      }

      async function toggleLike() {
        if (!requireAuth() || !post.value) {
          return;
        }

        const target = post.value;
        const wasLiked = Boolean(target.liked);
        const previousLikes = Array.isArray(target.likes) ? [...target.likes] : [];

        target.liked = !wasLiked;
        if (!wasLiked) {
          if (!target.likes.some((like) => like.owner?.userName === currentUser.userName)) {
            target.likes = [
              {
                id: -Date.now(),
                createdAtUtc: new Date().toISOString(),
                owner: {
                  id: currentUser.id ?? 0,
                  userName: currentUser.userName,
                  realName: currentUser.realName ?? null,
                  avatarUrl: currentUser.avatarUrl ?? '/images/defaults/def-male-logo.png',
                  isVerified: Boolean(currentUser.isVerified),
                },
              },
              ...target.likes,
            ];
          }
        } else {
          target.likes = target.likes.filter((like) => like.owner?.userName !== currentUser.userName);
        }

        try {
          if (wasLiked) {
            await apiDelete(`/api/photos/${target.id}/likes`);
          } else {
            await apiPost(`/api/photos/${target.id}/likes`);
          }
        } catch (error) {
          target.liked = wasLiked;
          target.likes = previousLikes;
          showToast(error?.message || 'Could not update like.', 'danger');
        }
      }

      async function toggleBookmark() {
        if (!requireAuth() || !post.value) {
          return;
        }

        const target = post.value;
        const wasBookmarked = Boolean(target.bookmarked);
        target.bookmarked = !wasBookmarked;

        try {
          if (wasBookmarked) {
            await apiDelete(`/api/photos/${target.id}/bookmark`);
            showToast('Removed from bookmarks.', 'info');
          } else {
            await apiPost(`/api/photos/${target.id}/bookmark`);
            showToast('Saved to bookmarks.', 'success');
          }
        } catch (error) {
          target.bookmarked = wasBookmarked;
          showToast(error?.message || 'Could not update bookmark.', 'danger');
        }
      }

      async function submitComment() {
        if (!requireAuth() || !post.value) {
          return;
        }

        const text = commentDraft.value.trim();
        if (!text || isSubmittingComment.value) {
          return;
        }

        isSubmittingComment.value = true;
        try {
          const created = await apiPost(`/api/photos/${post.value.id}/comments`, { text });
          if (created) {
            post.value.comments = [...(post.value.comments ?? []), created];
          }
          commentDraft.value = '';
        } catch (error) {
          showToast(error?.message || 'Could not post comment.', 'danger');
        } finally {
          isSubmittingComment.value = false;
        }
      }

      function onCommentKeydown(event) {
        if (event.key === 'Enter' && !event.shiftKey) {
          event.preventDefault();
          if (isImeComposing(event)) {
            return;
          }
          submitComment();
        }
      }

      function canDeleteComment(comment) {
        if (!isAuthenticated || !comment || !post.value) {
          return false;
        }

        if (currentUser.isAdmin) {
          return true;
        }

        return (
          comment.owner?.userName === currentUser.userName ||
          post.value.owner?.userName === currentUser.userName
        );
      }

      async function deleteComment(commentId) {
        if (!requireAuth() || !post.value) {
          return;
        }

        try {
          await apiDelete(`/api/comments/${commentId}`);
          post.value.comments = (post.value.comments ?? []).filter((item) => item.id !== commentId);
          showToast('Comment deleted.', 'info');
        } catch (error) {
          showToast(error?.message || 'Could not delete comment.', 'danger');
        }
      }

      async function openLikesModal() {
        await nextTick();
        openDialog(likesDialogRef.value);
      }

      function closeLikesModal() {
        closeDialog(likesDialogRef.value);
      }

      async function openMetadataModal() {
        await nextTick();
        openDialog(metadataDialogRef.value);
      }

      function closeMetadataModal() {
        closeDialog(metadataDialogRef.value);
      }

      async function openReportModal() {
        if (!requireAuth()) {
          return;
        }
        reportReason.value = '';
        await nextTick();
        openDialog(reportDialogRef.value);
      }

      function closeReportModal() {
        closeDialog(reportDialogRef.value);
      }

      async function submitReport() {
        if (!post.value || isSubmittingReport.value) {
          return;
        }

        const reason = reportReason.value.trim();
        if (!reason) {
          return;
        }

        isSubmittingReport.value = true;
        try {
          await apiPost(`/api/photos/${post.value.id}/reports`, { reason });
          closeReportModal();
          reportReason.value = '';
          showToast('Report submitted. Thank you.', 'success');
        } catch (error) {
          showToast(error?.message || 'Could not submit report.', 'danger');
        } finally {
          isSubmittingReport.value = false;
        }
      }

      async function openDeleteModal() {
        await nextTick();
        openDialog(deleteDialogRef.value);
      }

      function closeDeleteModal() {
        closeDialog(deleteDialogRef.value);
      }

      onMounted(() => {
        loadPhotoAndRecommendations();
      });

      return {
        post,
        recommendations,
        isLoadingRecommendations,
        isAuthenticated,
        currentUser,
        canShare,
        commentDraft,
        isSubmittingComment,
        reportReason,
        isSubmittingReport,
        likesDialogRef,
        metadataDialogRef,
        reportDialogRef,
        deleteDialogRef,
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
        openDeleteModal,
        closeDeleteModal,
        copyPhotoLink,
        sharePhoto,
        formatDate,
        formatExposure,
        formatAperture,
        formatFocalLength,
        formatIso,
        hasCameraMetadata,
      };
    },
  }).mount(mountEl);
}
