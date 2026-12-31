import { createApp, onMounted, reactive, ref } from 'vue';
import { apiDelete, apiGet } from '../core/api.js';
import { formatDate } from '../core/format.js';
import { showToast, withLoading } from '../core/ui.js';

const mountEl = document.getElementById('blocklist-app');

if (mountEl) {
  createApp({
    setup() {
      const blockedUsers = ref([]);
      const page = ref(0);
      const hasMore = ref(true);
      const isLoading = ref(false);
      const hasLoadedOnce = ref(false);
      const busyMap = reactive({});

      async function loadMore() {
        if (isLoading.value || !hasMore.value) {
          return;
        }

        isLoading.value = true;
        try {
          const result = await withLoading(() =>
            apiGet(`/api/users/me/blocks?page=${page.value}&pageSize=12`),
          );
          const items = Array.isArray(result?.items) ? result.items : [];
          const existing = new Set(blockedUsers.value.map((u) => u.id));
          for (const user of items) {
            if (!existing.has(user.id)) {
              blockedUsers.value.push(user);
              existing.add(user.id);
            }
          }

          hasMore.value = Boolean(result?.hasMore);
          page.value += 1;
          hasLoadedOnce.value = true;
        } catch (error) {
          showToast(error?.message || 'Unable to load blocked accounts.', 'danger');
        } finally {
          isLoading.value = false;
        }
      }

      async function unblock(user) {
        if (!user || busyMap[user.userName]) {
          return;
        }

        busyMap[user.userName] = true;
        try {
          await apiDelete(`/api/users/${encodeURIComponent(user.userName)}/block`);
          blockedUsers.value = blockedUsers.value.filter((item) => item.id !== user.id);
          showToast(`Unblocked @${user.userName}.`, 'success');
        } catch (error) {
          showToast(error?.message || 'Could not unblock user.', 'danger');
        } finally {
          busyMap[user.userName] = false;
        }
      }

      onMounted(() => {
        loadMore();
      });

      return {
        blockedUsers,
        hasMore,
        isLoading,
        hasLoadedOnce,
        busyMap,
        loadMore,
        unblock,
        formatDate,
      };
    },
  }).mount(mountEl);
}
