import { computed, createApp, onBeforeUnmount, onMounted, reactive, ref } from 'vue';
import { apiGet } from '../core/api.js';
import { enableDragScroll } from '../core/dragScroll.js';
import { closeDialog, openDialog, readJsonScript, showToast } from '../core/ui.js';

const MAX_TAGS = 6;

function parseInitialTags(raw) {
  if (!raw || typeof raw !== 'string') {
    return [];
  }

  const normalized = [];
  const seen = new Set();

  for (const token of raw.split(/[\s,]+/)) {
    const cleaned = token.replace(/^#+/, '').trim().toLowerCase();
    if (cleaned && !seen.has(cleaned) && normalized.length < MAX_TAGS) {
      seen.add(cleaned);
      normalized.push(cleaned);
    }
  }

  return normalized;
}

function normalizeTagName(value) {
  return String(value ?? '')
    .replace(/^#+/, '')
    .trim()
    .toLowerCase()
    .replace(/[^a-z0-9_-]/g, '');
}

const mountEl = document.getElementById('photo-edit-app');
const bootData = readJsonScript('photo-edit-data', null);

if (mountEl && bootData) {
  createApp({
    setup() {
      const filters = ref(Array.isArray(bootData.filters) ? bootData.filters : []);
      const allTags = ref([]);
      const imageUrl = ref(bootData.imageUrl || '/images/defaults/def-photo.png');
      const selectedFilter = ref(bootData.initial?.filter || 'pure');
      const description = ref(bootData.initial?.description || '');
      const selectedTags = ref(parseInitialTags(bootData.initial?.tags));
      const tagSearch = ref('');
      const customTagInput = ref('');

      const camera = reactive({
        manufacturer: bootData.initial?.manufacturer ?? '',
        model: bootData.initial?.model ?? '',
        iso: bootData.initial?.iso ?? '',
        exposure: bootData.initial?.exposure ?? '',
        aperture: bootData.initial?.aperture ?? '',
        focalLength: bootData.initial?.focalLength ?? '',
      });

      const filterPickerRef = ref(null);
      const tagsDialogRef = ref(null);
      const metadataDialogRef = ref(null);

      let disposeDragScroll = null;

      const serializedTags = computed(() => selectedTags.value.map((tag) => `#${tag}`).join(' '));

      const filteredAvailableTags = computed(() => {
        const query = tagSearch.value.trim().toLowerCase();
        return allTags.value.filter((tag) => {
          const name = (tag.name ?? '').toLowerCase();
          return !query || name.includes(query);
        });
      });

      const hasAnyCameraData = computed(() =>
        Boolean(
          camera.manufacturer ||
            camera.model ||
            camera.iso ||
            camera.exposure ||
            camera.aperture ||
            camera.focalLength,
        ),
      );

      function isTagSelected(name) {
        return selectedTags.value.includes(normalizeTagName(name));
      }

      function toggleTag(name) {
        const normalized = normalizeTagName(name);
        if (!normalized) {
          return;
        }

        const existingIndex = selectedTags.value.indexOf(normalized);
        if (existingIndex >= 0) {
          selectedTags.value.splice(existingIndex, 1);
          return;
        }

        if (selectedTags.value.length >= MAX_TAGS) {
          showToast(`You can attach up to ${MAX_TAGS} tags per photo.`, 'warning');
          return;
        }

        selectedTags.value.push(normalized);
      }

      function addCustomTag() {
        const normalized = normalizeTagName(customTagInput.value);
        if (!normalized) {
          return;
        }

        if (selectedTags.value.includes(normalized)) {
          customTagInput.value = '';
          return;
        }

        if (selectedTags.value.length >= MAX_TAGS) {
          showToast(`You can attach up to ${MAX_TAGS} tags per photo.`, 'warning');
          return;
        }

        selectedTags.value.push(normalized);
        customTagInput.value = '';
      }

      function removeTag(name) {
        selectedTags.value = selectedTags.value.filter((tag) => tag !== name);
      }

      function clearCameraMetadata() {
        camera.manufacturer = '';
        camera.model = '';
        camera.iso = '';
        camera.exposure = '';
        camera.aperture = '';
        camera.focalLength = '';
      }

      function openTagsDialog() {
        openDialog(tagsDialogRef.value);
      }

      function closeTagsDialog() {
        closeDialog(tagsDialogRef.value);
      }

      function openMetadataDialog() {
        openDialog(metadataDialogRef.value);
      }

      function closeMetadataDialog() {
        closeDialog(metadataDialogRef.value);
      }

      async function loadTags() {
        try {
          const result = await apiGet('/api/tags');
          if (Array.isArray(result)) {
            allTags.value = result;
          }
        } catch {
          // Tags can still be entered manually
        }
      }

      onMounted(() => {
        if (filterPickerRef.value) {
          disposeDragScroll = enableDragScroll(filterPickerRef.value);
        }
        loadTags();
      });

      onBeforeUnmount(() => {
        if (disposeDragScroll) {
          disposeDragScroll();
        }
      });

      return {
        filters,
        allTags,
        imageUrl,
        selectedFilter,
        description,
        selectedTags,
        serializedTags,
        tagSearch,
        customTagInput,
        filteredAvailableTags,
        maxTags: MAX_TAGS,
        camera,
        hasAnyCameraData,
        filterPickerRef,
        tagsDialogRef,
        metadataDialogRef,
        isTagSelected,
        toggleTag,
        addCustomTag,
        removeTag,
        clearCameraMetadata,
        openTagsDialog,
        closeTagsDialog,
        openMetadataDialog,
        closeMetadataDialog,
      };
    },
  }).mount(mountEl);
}
