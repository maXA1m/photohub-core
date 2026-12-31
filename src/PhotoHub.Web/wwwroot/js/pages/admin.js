import { computed, createApp, onMounted, reactive, ref } from 'vue';
import { apiGet, apiPost } from '../core/api.js';
import { formatDate, formatDateTime } from '../core/format.js';
import { showToast, withLoading } from '../core/ui.js';

const mountEl = document.getElementById('admin-app');

if (mountEl) {
  const viewMode = mountEl.dataset.adminView || 'index';

  createApp({
    setup() {
      const stats = ref(null);
      const isLoadingStats = ref(false);

      const users = ref([]);
      const usersPage = ref(0);
      const usersTotalCount = ref(0);
      const usersHasMore = ref(true);
      const isLoadingUsers = ref(false);
      const userSearch = ref('');
      const verifyBusy = reactive({});

      const photoReports = ref([]);
      const userReports = ref([]);
      const openOnly = ref(true);
      const activeReportTab = ref('photos');
      const isLoadingReports = ref(false);
      const reportBusy = reactive({});

      const filteredUsers = computed(() => {
        const needle = userSearch.value.trim().toLowerCase();
        if (!needle) {
          return users.value;
        }
        return users.value.filter((u) => {
          const uname = (u.userName ?? '').toLowerCase();
          const rname = (u.realName ?? '').toLowerCase();
          return uname.includes(needle) || rname.includes(needle);
        });
      });

      const totalOpenReports = computed(() => {
        if (!stats.value) {
          return 0;
        }
        return (stats.value.openPhotoReportsCount ?? 0) + (stats.value.openUserReportsCount ?? 0);
      });

      async function loadStats() {
        isLoadingStats.value = true;
        try {
          stats.value = await withLoading(() => apiGet('/api/admin/stats'));
        } catch (error) {
          showToast(error?.message || 'Unable to load platform statistics.', 'danger');
        } finally {
          isLoadingStats.value = false;
        }
      }

      async function loadUsers(reset = false) {
        if (isLoadingUsers.value) {
          return;
        }

        if (reset) {
          users.value = [];
          usersPage.value = 0;
          usersHasMore.value = true;
        }

        if (!usersHasMore.value) {
          return;
        }

        isLoadingUsers.value = true;
        try {
          const result = await withLoading(() =>
            apiGet(`/api/admin/users?page=${usersPage.value}&pageSize=20`),
          );
          const items = Array.isArray(result?.items) ? result.items : [];
          const existing = new Set(users.value.map((u) => u.id));
          for (const item of items) {
            if (!existing.has(item.id)) {
              users.value.push(item);
              existing.add(item.id);
            }
          }

          usersTotalCount.value = typeof result?.totalCount === 'number' ? result.totalCount : users.value.length;
          usersHasMore.value = Boolean(result?.hasMore);
          usersPage.value += 1;
        } catch (error) {
          showToast(error?.message || 'Unable to load users.', 'danger');
        } finally {
          isLoadingUsers.value = false;
        }
      }

      async function toggleVerify(user) {
        if (!user || verifyBusy[user.id]) {
          return;
        }

        verifyBusy[user.id] = true;
        try {
          const response = await apiPost(`/api/admin/users/${user.id}/verify`);
          user.isVerified = Boolean(response?.isVerified);
          showToast(
            user.isVerified
              ? `@${user.userName} is now verified.`
              : `Verification removed from @${user.userName}.`,
            'success',
          );
        } catch (error) {
          showToast(error?.message || 'Could not toggle verification.', 'danger');
        } finally {
          verifyBusy[user.id] = false;
        }
      }

      async function loadReports() {
        isLoadingReports.value = true;
        try {
          const result = await withLoading(() =>
            apiGet(`/api/admin/reports?openOnly=${openOnly.value ? 'true' : 'false'}`),
          );
          photoReports.value = Array.isArray(result?.photoReports) ? result.photoReports : [];
          userReports.value = Array.isArray(result?.userReports) ? result.userReports : [];
        } catch (error) {
          showToast(error?.message || 'Unable to load moderation reports.', 'danger');
        } finally {
          isLoadingReports.value = false;
        }
      }

      function toggleOpenOnly(nextValue) {
        openOnly.value = nextValue;
        loadReports();
      }

      async function handlePhotoReport(reportId, action) {
        const key = `photo-${reportId}`;
        if (reportBusy[key]) {
          return;
        }

        reportBusy[key] = true;
        try {
          await apiPost(`/api/admin/reports/photos/${reportId}/${action}`);
          showToast(
            action === 'resolve' ? 'Photo report marked resolved.' : 'Photo report dismissed.',
            'success',
          );
          await loadReports();
        } catch (error) {
          showToast(error?.message || 'Could not update photo report.', 'danger');
        } finally {
          reportBusy[key] = false;
        }
      }

      async function handleUserReport(reportId, action) {
        const key = `user-${reportId}`;
        if (reportBusy[key]) {
          return;
        }

        reportBusy[key] = true;
        try {
          await apiPost(`/api/admin/reports/users/${reportId}/${action}`);
          showToast(
            action === 'resolve' ? 'User report marked resolved.' : 'User report dismissed.',
            'success',
          );
          await loadReports();
        } catch (error) {
          showToast(error?.message || 'Could not update user report.', 'danger');
        } finally {
          reportBusy[key] = false;
        }
      }

      function reportStatusClass(status) {
        const normalized = String(status ?? '').toLowerCase();
        if (normalized === 'open') {
          return 'is-warning';
        }
        if (normalized === 'resolved') {
          return 'is-success';
        }
        return 'is-light';
      }

      onMounted(() => {
        if (viewMode === 'index') {
          loadStats();
          loadReports();
        } else if (viewMode === 'stats') {
          loadStats();
        } else if (viewMode === 'users') {
          loadUsers(true);
        } else if (viewMode === 'reports') {
          loadReports();
        }
      });

      return {
        viewMode,
        stats,
        isLoadingStats,
        totalOpenReports,
        users,
        filteredUsers,
        usersTotalCount,
        usersHasMore,
        isLoadingUsers,
        userSearch,
        verifyBusy,
        photoReports,
        userReports,
        openOnly,
        activeReportTab,
        isLoadingReports,
        reportBusy,
        loadStats,
        loadUsers,
        toggleVerify,
        loadReports,
        toggleOpenOnly,
        handlePhotoReport,
        handleUserReport,
        reportStatusClass,
        formatDate,
        formatDateTime,
      };
    },
  }).mount(mountEl);
}
