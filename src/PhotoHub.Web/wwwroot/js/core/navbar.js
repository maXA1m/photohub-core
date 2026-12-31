/**
 * Lightweight passive scroll handler for the sticky desktop navbar and mobile nav shadow.
 */

const desktopNav = document.querySelector('.desktop-navbar');
const mobileNav = document.querySelector('.mobile-navbar');

if (desktopNav || mobileNav) {
  let lastScrollY = window.scrollY;
  let scheduled = false;

  const updateNavbar = () => {
    scheduled = false;
    const currentY = window.scrollY;
    const hasShadow = currentY > 4;

    if (desktopNav) {
      desktopNav.classList.toggle('has-nav-shadow', hasShadow);
      const scrollingDown = currentY > lastScrollY && currentY > 80;
      desktopNav.classList.toggle('is-hidden-navbar', scrollingDown);
    }

    if (mobileNav) {
      mobileNav.classList.toggle('has-nav-shadow', hasShadow);
    }

    lastScrollY = Math.max(0, currentY);
  };

  window.addEventListener(
    'scroll',
    () => {
      if (!scheduled) {
        scheduled = true;
        window.requestAnimationFrame(updateNavbar);
      }
    },
    { passive: true },
  );

  updateNavbar();
}
