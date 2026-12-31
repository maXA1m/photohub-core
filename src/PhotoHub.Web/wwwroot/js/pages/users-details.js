import { computed, createApp, nextTick, onMounted, reactive, ref } from 'vue';
import { usePhotoFeed } from '../composables/usePhotoFeed.js';
import { apiDelete, apiGet, apiPost } from '../core/api.js';
import { closeDialog, openDialog, readJsonScript, showToast, withLoading } from '../core/ui.js';

const mountEl = document.getElementById('user-profile-app');
const bootData = readJsonScript('user-profile-data', null);

if (mountEl && bootData?.userName) {
  const currentUser = bootData.currentUser ?? null;
  const isAuthenticated = Boolean(currentUser?.userName);

  createApp({
    setup() {
      const profile = ref(bootData.initialProfile ?? null);
      const isActionBusy = ref(false);
      const relationBusy = reactive({});

      const relationsDialogRef = ref(null);
      const activeRelationTab = ref('followers');
      const relationSearch = ref('');

      const userReportDialogRef = ref(null);
      const userReportReason = ref('');
      const isSubmittingUserReport = ref(false);

      const isSelf = computed(
        () => Boolean(currentUser?.userName && profile.value?.userName === currentUser.userName),
      );

      const feed = usePhotoFeed({
        currentUser,
        pageSize: 8,
        autoLoad: !bootData.initialProfile?.isBlocked && !bootData.initialProfile?.isBlockedBy,
        buildUrl: (page, pageSize) =>
          `/api/users/${encodeURIComponent(bootData.userName)}/photos?page=${page}&pageSize=${pageSize}`,
      });

      const currentRelationList = computed(() => {
        if (!profile.value) {
          return [];
        }

        if (activeRelationTab.value === 'followings') {
          return profile.value.followings ?? [];
        }
        if (activeRelationTab.value === 'mutuals') {
          return profile.value.mutuals ?? [];
        }
        return profile.value.followers ?? [];
      });

      const filteredRelations = computed(() => {
        const needle = relationSearch.value.trim().toLowerCase();
        if (!needle) {
          return currentRelationList.value;
        }

        return currentRelationList.value.filter((person) => {
          const uname = (person.userName ?? '').toLowerCase();
          const rname = (person.realName ?? '').toLowerCase();
          return uname.includes(needle) || rname.includes(needle);
        });
      });

      const relationDialogTitle = computed(() => {
        if (activeRelationTab.value === 'followings') {
          return 'Following';
        }
        if (activeRelationTab.value === 'mutuals') {
          return 'Mutual connections';
        }
        return 'Followers';
      });

      async function refreshProfile() {
        try {
          const updated = await withLoading(() =>
            apiGet(`/api/users/${encodeURIComponent(bootData.userName)}`),
          );
          if (updated) {
            profile.value = updated;
          }
        } catch (error) {
          showToast(error?.message || 'Unable to refresh profile.', 'danger');
        }
      }

      async function toggleFollowProfile() {
        if (!isAuthenticated || !profile.value || isActionBusy.value) {
          if (!isAuthenticated) {
            showToast('Please sign in to follow photographers.', 'warning');
          }
          return;
        }

        isActionBusy.value = true;
        const wasFollowed = Boolean(profile.value.isFollowed);

        try {
          if (wasFollowed) {
            await apiDelete(`/api/users/${encodeURIComponent(profile.value.userName)}/follow`);
            showToast(`Unfollowed @${profile.value.userName}.`, 'info');
          } else {
            await apiPost(`/api/users/${encodeURIComponent(profile.value.userName)}/follow`);
            showToast(`Now following @${profile.value.userName}.`, 'success');
          }
          await refreshProfile();
        } catch (error) {
          showToast(error?.message || 'Could not update follow status.', 'danger');
        } finally {
          isActionBusy.value = false;
        }
      }

      async function toggleBlockProfile() {
        if (!isAuthenticated || !profile.value || isActionBusy.value) {
          return;
        }

        isActionBusy.value = true;
        const wasBlocked = Boolean(profile.value.isBlocked);

        try {
          if (wasBlocked) {
            await apiDelete(`/api/users/${encodeURIComponent(profile.value.userName)}/block`);
            showToast(`Unblocked @${profile.value.userName}.`, 'info');
            await refreshProfile();
            await feed.resetAndLoad();
          } else {
            await apiPost(`/api/users/${encodeURIComponent(profile.value.userName)}/block`);
            showToast(`Blocked @${profile.value.userName}.`, 'warning');
            await refreshProfile();
            feed.posts.value = [];
            feed.hasMore.value = false;
          }
        } catch (error) {
          showToast(error?.message || 'Could not update block status.', 'danger');
        } finally {
          isActionBusy.value = false;
        }
      }

      async function toggleFollowRelation(person) {
        if (!isAuthenticated || !person || relationBusy[person.userName]) {
          return;
        }

        const wasFollowed = Boolean(person.isFollowed);
        person.isFollowed = !wasFollowed;
        relationBusy[person.userName] = true;

        try {
          if (wasFollowed) {
            await apiDelete(`/api/users/${encodeURIComponent(person.userName)}/follow`);
          } else {
            await apiPost(`/api/users/${encodeURIComponent(person.userName)}/follow`);
          }
        } catch (error) {
          person.isFollowed = wasFollowed;
          showToast(error?.message || 'Could not update follow status.', 'danger');
        } finally {
          relationBusy[person.userName] = false;
        }
      }

      async function openRelationsModal(tab) {
        activeRelationTab.value = tab;
        relationSearch.value = '';
        await nextTick();
        openDialog(relationsDialogRef.value);
      }

      function closeRelationsModal() {
        closeDialog(relationsDialogRef.value);
      }

      async function openUserReportModal() {
        if (!isAuthenticated) {
          showToast('Please sign in to report a user.', 'warning');
          return;
        }
        userReportReason.value = '';
        await nextTick();
        openDialog(userReportDialogRef.value);
      }

      function closeUserReportModal() {
        closeDialog(userReportDialogRef.value);
      }

      async function submitUserReport() {
        if (!profile.value || isSubmittingUserReport.value) {
          return;
        }

        const reason = userReportReason.value.trim();
        if (!reason) {
          return;
        }

        isSubmittingUserReport.value = true;
        try {
          await apiPost(`/api/users/${encodeURIComponent(profile.value.userName)}/reports`, {
            reason,
          });
          closeUserReportModal();
          userReportReason.value = '';
          showToast('User report submitted. Thank you.', 'success');
        } catch (error) {
          showToast(error?.message || 'Could not submit report.', 'danger');
        } finally {
          isSubmittingUserReport.value = false;
        }
      }

      onMounted(() => {
        if (!profile.value) {
          refreshProfile();
        }
      });

      return {
        ...feed,
        profile,
        isSelf,
        isActionBusy,
        relationBusy,
        relationsDialogRef,
        activeRelationTab,
        relationSearch,
        filteredRelations,
        relationDialogTitle,
        userReportDialogRef,
        userReportReason,
        isSubmittingUserReport,
        toggleFollowProfile,
        toggleBlockProfile,
        toggleFollowRelation,
        openRelationsModal,
        closeRelationsModal,
        openUserReportModal,
        closeUserReportModal,
        submitUserReport,
      };
    },
  }).mount(mountEl);
}
