import { computed, createApp, onBeforeUnmount, onMounted, reactive, ref } from 'vue';
import exifr from 'exifr';
import { apiGet } from '../core/api.js';
import { enableDragScroll } from '../core/dragScroll.js';
import { closeDialog, openDialog, readJsonScript, showToast } from '../core/ui.js';

const MAX_UPLOAD_BYTES = 10 * 1024 * 1024;
const MAX_TAGS = 6;
const ALLOWED_MIME_TYPES = new Set(['image/jpeg', 'image/png', 'image/webp', 'image/gif']);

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

const mountEl = document.getElementById('photo-create-app');
const bootData = readJsonScript('photo-create-data', null);

if (mountEl && bootData) {
  createApp({
    setup() {
      const filters = ref(Array.isArray(bootData.filters) ? bootData.filters : []);
      const allTags = ref([]);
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

      const fileInputRef = ref(null);
      const filterPickerRef = ref(null);
      const tagsDialogRef = ref(null);
      const metadataDialogRef = ref(null);

      const previewUrl = ref('/images/defaults/def-photo.png');
      const hasFile = ref(false);
      const fileName = ref('');
      const isDragOver = ref(false);
      const exifStatus = ref('');

      let activeObjectUrl = null;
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

      function revokePreviewUrl() {
        if (activeObjectUrl) {
          URL.revokeObjectURL(activeObjectUrl);
          activeObjectUrl = null;
        }
      }

      async function extractExif(file) {
        exifStatus.value = '';
        try {
          const data = await exifr.parse(file, [
            'Make',
            'Model',
            'ISO',
            'ExposureTime',
            'FNumber',
            'FocalLength',
          ]);

          if (!data) {
            return;
          }

          let extractedCount = 0;

          if (typeof data.Make === 'string' && data.Make.trim()) {
            camera.manufacturer = data.Make.trim();
            extractedCount += 1;
          }
          if (typeof data.Model === 'string' && data.Model.trim()) {
            camera.model = data.Model.trim();
            extractedCount += 1;
          }
          if (typeof data.ISO === 'number' && Number.isFinite(data.ISO) && data.ISO > 0) {
            camera.iso = Math.round(data.ISO);
            extractedCount += 1;
          }
          if (typeof data.ExposureTime === 'number' && Number.isFinite(data.ExposureTime) && data.ExposureTime > 0) {
            camera.exposure = Number(data.ExposureTime.toFixed(5));
            extractedCount += 1;
          }
          if (typeof data.FNumber === 'number' && Number.isFinite(data.FNumber) && data.FNumber > 0) {
            camera.aperture = Number(data.FNumber.toFixed(2));
            extractedCount += 1;
          }
          if (typeof data.FocalLength === 'number' && Number.isFinite(data.FocalLength) && data.FocalLength > 0) {
            camera.focalLength = Number(data.FocalLength.toFixed(1));
            extractedCount += 1;
          }

          if (extractedCount > 0) {
            exifStatus.value = `Auto-filled ${extractedCount} EXIF field${extractedCount === 1 ? '' : 's'} from image.`;
          }
        } catch {
          // Image may not include EXIF headers; ignore silently.
        }
      }

      function applySelectedFile(file) {
        if (!file) {
          return;
        }

        if (file.type && !ALLOWED_MIME_TYPES.has(file.type)) {
          showToast('Please choose a JPEG, PNG, WebP, or GIF image.', 'warning');
          return;
        }

        if (file.size > MAX_UPLOAD_BYTES) {
          showToast('Image exceeds the 10 MB upload limit.', 'danger');
          return;
        }

        revokePreviewUrl();
        activeObjectUrl = URL.createObjectURL(file);
        previewUrl.value = activeObjectUrl;
        hasFile.value = true;
        fileName.value = file.name;

        extractExif(file);
      }

      function onFileInputChange(event) {
        const file = event.target?.files?.[0];
        applySelectedFile(file);
      }

      function onDrop(event) {
        isDragOver.value = false;
        const file = event.dataTransfer?.files?.[0];
        if (!file) {
          return;
        }

        if (fileInputRef.value && typeof DataTransfer === 'function') {
          const dt = new DataTransfer();
          dt.items.add(file);
          fileInputRef.value.files = dt.files;
        }

        applySelectedFile(file);
      }

      function triggerFilePicker() {
        fileInputRef.value?.click();
      }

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
        exifStatus.value = '';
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
        revokePreviewUrl();
        if (disposeDragScroll) {
          disposeDragScroll();
        }
      });

      return {
        filters,
        allTags,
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
        fileInputRef,
        filterPickerRef,
        tagsDialogRef,
        metadataDialogRef,
        previewUrl,
        hasFile,
        fileName,
        isDragOver,
        exifStatus,
        onFileInputChange,
        onDrop,
        triggerFilePicker,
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
