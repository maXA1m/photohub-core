/**
 * Live appearance preview for Manage/ChangeTheme: updates <html data-theme>,
 * <meta name="color-scheme">, and <html data-accent> immediately as the user
 * switches theme mode or accent color before submitting.
 */

const form = document.getElementById('theme-settings-form');
const systemHintEl = document.getElementById('system-scheme-hint');

function updateSystemSchemeHint() {
  if (!systemHintEl || typeof window.matchMedia !== 'function') {
    return;
  }

  const prefersDark = window.matchMedia('(prefers-color-scheme: dark)').matches;
  systemHintEl.textContent = prefersDark ? 'Currently dark' : 'Currently light';
}

function applyLivePreview() {
  if (!form) {
    return;
  }

  const modeInput = form.querySelector('input[name="Mode"]:checked');
  const accentInput = form.querySelector('input[name="Accent"]:checked');
  const htmlEl = document.documentElement;
  const metaColorScheme = document.querySelector('meta[name="color-scheme"]');

  if (modeInput) {
    const mode = modeInput.value.toLowerCase();
    if (mode === 'light' || mode === 'dark') {
      htmlEl.setAttribute('data-theme', mode);
      if (metaColorScheme) {
        metaColorScheme.setAttribute('content', mode);
      }
    } else {
      htmlEl.removeAttribute('data-theme');
      if (metaColorScheme) {
        metaColorScheme.setAttribute('content', 'light dark');
      }
    }
  }

  if (accentInput) {
    htmlEl.setAttribute('data-accent', accentInput.value.toLowerCase());
    form.querySelectorAll('.color-swatch').forEach((swatch) => {
      const radio = swatch.querySelector('input[type="radio"]');
      swatch.classList.toggle('is-selected', Boolean(radio?.checked));
    });
  }
}

if (form) {
  form.addEventListener('change', applyLivePreview);
  updateSystemSchemeHint();

  if (typeof window.matchMedia === 'function') {
    const mediaQuery = window.matchMedia('(prefers-color-scheme: dark)');
    if (typeof mediaQuery.addEventListener === 'function') {
      mediaQuery.addEventListener('change', updateSystemSchemeHint);
    }
  }
}
