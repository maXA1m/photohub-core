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

      function firstNumeric(value) {
        if (Array.isArray(value)) {
          return firstNumeric(value[0]);
        }
        const num = typeof value === 'number' ? value : Number(value);
        return Number.isFinite(num) ? num : null;
      }

      function cleanExifText(value) {
        if (typeof value !== 'string') {
          return '';
        }
        return value.replace(/\0/g, '').trim();
      }

      async function extractExif(file) {
        clearCameraMetadata();
        try {
          const data = await exifr.parse(file, {
            tiff: true,
            exif: true,
            gps: false,
            mergeOutput: true,
          });

          if (!data || typeof data !== 'object') {
            exifStatus.value = 'No EXIF camera metadata found in this image (you can enter it manually).';
            return;
          }

          let extractedCount = 0;

          const make = cleanExifText(data.Make);
          if (make) {
            camera.manufacturer = make;
            extractedCount += 1;
          }

          const model = cleanExifText(data.Model);
          if (model) {
            camera.model = model;
            extractedCount += 1;
          }

          const iso = firstNumeric(
            data.ISO ??
              data.ISOSpeedRatings ??
              data.PhotographicSensitivity ??
              data.RecommendedExposureIndex ??
              data.StandardOutputSensitivity,
          );
          if (iso !== null && iso >= 1 && iso <= 1_000_000) {
            camera.iso = Math.round(iso);
            extractedCount += 1;
          }

          let exposure = firstNumeric(data.ExposureTime);
          if (exposure === null || exposure <= 0) {
            const shutterSpeed = firstNumeric(data.ShutterSpeedValue);
            if (shutterSpeed !== null) {
              exposure = Math.pow(2, -shutterSpeed);
            }
          }
          if (exposure !== null && exposure > 0) {
            camera.exposure = Number(exposure.toFixed(6));
            extractedCount += 1;
          }

          let aperture = firstNumeric(data.FNumber);
          if (aperture === null || aperture <= 0) {
            const apertureValue = firstNumeric(data.ApertureValue);
            if (apertureValue !== null) {
              aperture = Math.pow(2, apertureValue / 2);
            }
          }
          if (aperture !== null && aperture > 0 && aperture <= 128) {
            camera.aperture = Number(aperture.toFixed(2));
            extractedCount += 1;
          }

          const focalLength = firstNumeric(data.FocalLength ?? data.FocalLengthIn35mmFormat);
          if (focalLength !== null && focalLength >= 3) {
            camera.focalLength = Number(focalLength.toFixed(1));
            extractedCount += 1;
          }

          exifStatus.value =
            extractedCount > 0
              ? `Auto-filled ${extractedCount} EXIF field${extractedCount === 1 ? '' : 's'} from image.`
              : 'No EXIF camera metadata found in this image (you can enter it manually).';
        } catch {
          exifStatus.value = 'No EXIF camera metadata found in this image (you can enter it manually).';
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
