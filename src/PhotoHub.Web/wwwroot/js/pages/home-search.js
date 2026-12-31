import { computed, createApp, onMounted, reactive, ref } from 'vue';
import { usePhotoFeed } from '../composables/usePhotoFeed.js';
import { apiDelete, apiGet, apiPost } from '../core/api.js';
import { readJsonScript, showToast, withLoading } from '../core/ui.js';

const mountEl = document.getElementById('search-app');
const bootData = readJsonScript('search-page-data', null);

if (mountEl) {
  const currentUser = bootData?.currentUser ?? null;
  const initialTags = Array.isArray(bootData?.tags) ? bootData.tags : [];

  createApp({
    setup() {
      const activeTab = ref('photos');
      const query = ref('');
      const showExifFilters = ref(false);

      const exifFilters = reactive({
        iso: '',
        exposure: '',
        aperture: '',
        focalLength: '',
      });

      const users = ref([]);
      const usersPage = ref(0);
      const usersHasMore = ref(false);
      const isLoadingUsers = ref(false);
      const hasSearchedUsers = ref(false);
      const followingBusy = reactive({});

      const allTags = ref(initialTags);

      const filteredTags = computed(() => {
        const needle = query.value.trim().toLowerCase().replace(/^#+/, '');
        if (!needle) {
          return allTags.value;
        }

        return allTags.value.filter((tag) => (tag.name ?? '').toLowerCase().includes(needle));
      });

      const hasActiveExif = computed(() =>
        Boolean(
          exifFilters.iso !== '' ||
            exifFilters.exposure !== '' ||
            exifFilters.aperture !== '' ||
            exifFilters.focalLength !== '',
        ),
      );

      function buildPhotoSearchUrl(page, pageSize) {
        const params = new URLSearchParams();
        const trimmed = query.value.trim();

        if (trimmed) {
          params.set('q', trimmed);
        }
        if (exifFilters.iso !== '' && exifFilters.iso !== null) {
          params.set('iso', String(exifFilters.iso));
        }
        if (exifFilters.exposure !== '' && exifFilters.exposure !== null) {
          params.set('exposure', String(exifFilters.exposure));
        }
        if (exifFilters.aperture !== '' && exifFilters.aperture !== null) {
          params.set('aperture', String(exifFilters.aperture));
        }
        if (exifFilters.focalLength !== '' && exifFilters.focalLength !== null) {
          params.set('focalLength', String(exifFilters.focalLength));
        }

        params.set('page', String(page));
        params.set('pageSize', String(pageSize));
        return `/api/photos/search?${params.toString()}`;
      }

      const feed = usePhotoFeed({
        currentUser,
        pageSize: 8,
        autoLoad: true,
        buildUrl: buildPhotoSearchUrl,
      });

      async function loadUsers(reset = false) {
        if (isLoadingUsers.value) {
          return;
        }

        if (reset) {
          users.value = [];
          usersPage.value = 0;
          usersHasMore.value = true;
        }

        isLoadingUsers.value = true;
        try {
          const params = new URLSearchParams();
          const trimmed = query.value.trim();
          if (trimmed) {
            params.set('q', trimmed);
          }
          params.set('page', String(usersPage.value));
          params.set('pageSize', '12');

          const result = await withLoading(() => apiGet(`/api/users/search?${params.toString()}`));
          const items = Array.isArray(result?.items) ? result.items : [];
          const existing = new Set(users.value.map((u) => u.id));
          for (const item of items) {
            if (!existing.has(item.id)) {
              users.value.push(item);
              existing.add(item.id);
            }
          }

          usersHasMore.value = Boolean(result?.hasMore);
          usersPage.value += 1;
          hasSearchedUsers.value = true;
        } catch (error) {
          showToast(error?.message || 'Unable to search users.', 'danger');
        } finally {
          isLoadingUsers.value = false;
        }
      }

      async function toggleFollow(user) {
        if (!user || followingBusy[user.userName]) {
          return;
        }

        const wasFollowed = Boolean(user.isFollowed);
        user.isFollowed = !wasFollowed;
        followingBusy[user.userName] = true;

        try {
          if (wasFollowed) {
            await apiDelete(`/api/users/${encodeURIComponent(user.userName)}/follow`);
            showToast(`Unfollowed @${user.userName}.`, 'info');
          } else {
            await apiPost(`/api/users/${encodeURIComponent(user.userName)}/follow`);
            showToast(`Now following @${user.userName}.`, 'success');
          }
        } catch (error) {
          user.isFollowed = wasFollowed;
          showToast(error?.message || 'Could not update follow status.', 'danger');
        } finally {
          followingBusy[user.userName] = false;
        }
      }

      function runSearch() {
        if (activeTab.value === 'photos') {
          feed.resetAndLoad();
        } else if (activeTab.value === 'users') {
          loadUsers(true);
        }
      }

      function switchTab(tab) {
        activeTab.value = tab;
        if (tab === 'users' && !hasSearchedUsers.value) {
          loadUsers(true);
        }
      }

      function clearExifFilters() {
        exifFilters.iso = '';
        exifFilters.exposure = '';
        exifFilters.aperture = '';
        exifFilters.focalLength = '';
        if (activeTab.value === 'photos') {
          feed.resetAndLoad();
        }
      }

      onMounted(() => {
        if (allTags.value.length === 0) {
          apiGet('/api/tags')
            .then((result) => {
              if (Array.isArray(result)) {
                allTags.value = result;
              }
            })
            .catch(() => {});
        }
      });

      return {
        ...feed,
        activeTab,
        query,
        showExifFilters,
        exifFilters,
        hasActiveExif,
        users,
        usersHasMore,
        isLoadingUsers,
        hasSearchedUsers,
        followingBusy,
        filteredTags,
        switchTab,
        runSearch,
        loadUsers,
        toggleFollow,
        clearExifFilters,
      };
    },
  }).mount(mountEl);
}
