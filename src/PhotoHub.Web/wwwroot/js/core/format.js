/**
 * Date and camera EXIF metadata formatting helpers using Intl.DateTimeFormat.
 */

const dateFormatter = new Intl.DateTimeFormat('en-US', {
  month: 'long',
  day: 'numeric',
  year: 'numeric',
});

const dateTimeFormatter = new Intl.DateTimeFormat('en-US', {
  month: 'short',
  day: 'numeric',
  year: 'numeric',
  hour: '2-digit',
  minute: '2-digit',
});

export function formatDate(isoString) {
  if (!isoString) {
    return '';
  }

  const parsed = new Date(isoString);
  if (Number.isNaN(parsed.getTime())) {
    return '';
  }

  return dateFormatter.format(parsed);
}

export function formatDateTime(isoString) {
  if (!isoString) {
    return '';
  }

  const parsed = new Date(isoString);
  if (Number.isNaN(parsed.getTime())) {
    return '';
  }

  return dateTimeFormatter.format(parsed);
}

export function formatExposure(exposure) {
  if (exposure === null || exposure === undefined || Number.isNaN(Number(exposure))) {
    return '';
  }

  const value = Number(exposure);
  if (value <= 0) {
    return '';
  }

  if (value < 1) {
    const denominator = Math.round(1 / value);
    return `1/${denominator}s`;
  }

  return `${Number(value.toFixed(2))}s`;
}

export function formatAperture(aperture) {
  if (aperture === null || aperture === undefined || Number.isNaN(Number(aperture))) {
    return '';
  }

  const value = Number(aperture);
  if (value <= 0) {
    return '';
  }

  return `f/${Number(value.toFixed(2))}`;
}

export function formatFocalLength(focalLength) {
  if (focalLength === null || focalLength === undefined || Number.isNaN(Number(focalLength))) {
    return '';
  }

  const value = Number(focalLength);
  if (value <= 0) {
    return '';
  }

  return `${Number(value.toFixed(1))} mm`;
}

export function formatIso(iso) {
  if (iso === null || iso === undefined || Number.isNaN(Number(iso))) {
    return '';
  }

  const value = Math.round(Number(iso));
  return value > 0 ? `ISO ${value}` : '';
}

export function hasCameraMetadata(camera) {
  if (!camera) {
    return false;
  }

  return Boolean(
    camera.manufacturer ||
      camera.model ||
      camera.iso ||
      camera.exposure ||
      camera.aperture ||
      camera.focalLength,
  );
}
