/* ==========================================================================
   NexScholar Homepage Slideshow & Responsive Navigation Controller
   Zero-dependency, strict-CSP safe, WCAG 2.1 AA keyboard/motion compliant.
   ========================================================================== */
(function () {
    'use strict';

    function initSlideshow(root) {
        var slides = Array.prototype.slice.call(root.querySelectorAll('[data-slide-index]'));
        if (slides.length <= 1) return;

        var dots = Array.prototype.slice.call(root.querySelectorAll('[data-slide-dot]'));
        var prevBtn = root.querySelector('[data-slideshow-prev]');
        var nextBtn = root.querySelector('[data-slideshow-next]');
        var toggleBtn = root.querySelector('[data-slideshow-toggle]');
        var pauseIcon = root.querySelector('[data-icon-pause]');
        var playIcon = root.querySelector('[data-icon-play]');
        var counterEl = root.querySelector('[data-slideshow-counter]');
        var statusEl = root.querySelector('[data-slideshow-status]');
        var viewport = root.querySelector('[data-slideshow-viewport]');

        var prefersReducedMotion = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        var intervalMs = parseInt(root.getAttribute('data-interval') || '6500', 10);
        if (isNaN(intervalMs) || intervalMs < 2500) intervalMs = 6500;

        var currentIndex = 0;
        var userPaused = prefersReducedMotion;
        var hoveredOrFocused = false;
        var inViewport = true;
        var timerId = null;

        function pad2(n) {
            return n < 10 ? '0' + n : String(n);
        }

        function syncPlayToggleUI() {
            if (!toggleBtn) return;
            toggleBtn.setAttribute('aria-pressed', userPaused ? 'true' : 'false');
            toggleBtn.setAttribute('aria-label', userPaused ? 'Resume automatic slideshow' : 'Pause automatic slideshow');
            if (pauseIcon) {
                pauseIcon.classList.toggle('nxs-is-hidden', userPaused);
            }
            if (playIcon) {
                playIcon.classList.toggle('nxs-is-hidden', !userPaused);
            }
        }

        function goTo(index, announce) {
            var total = slides.length;
            var nextIndex = ((index % total) + total) % total;
            if (nextIndex === currentIndex && !announce) return;

            currentIndex = nextIndex;

            slides.forEach(function (slide, idx) {
                var active = idx === currentIndex;
                slide.classList.toggle('is-active', active);
                slide.setAttribute('aria-hidden', active ? 'false' : 'true');
            });

            dots.forEach(function (dot, idx) {
                var active = idx === currentIndex;
                dot.classList.toggle('is-active', active);
                dot.setAttribute('aria-selected', active ? 'true' : 'false');
            });

            if (counterEl) {
                counterEl.textContent = pad2(currentIndex + 1) + ' / ' + pad2(total);
            }

            if (announce && statusEl) {
                var label = slides[currentIndex].getAttribute('aria-label') || ('Slide ' + (currentIndex + 1));
                statusEl.textContent = label;
            }
        }

        function stopTimer() {
            if (timerId !== null) {
                window.clearInterval(timerId);
                timerId = null;
            }
        }

        function startTimer() {
            stopTimer();
            if (userPaused || hoveredOrFocused || !inViewport || document.hidden) return;
            timerId = window.setInterval(function () {
                goTo(currentIndex + 1, false);
            }, intervalMs);
        }

        if (prevBtn) {
            prevBtn.addEventListener('click', function () {
                goTo(currentIndex - 1, true);
                startTimer();
            });
        }

        if (nextBtn) {
            nextBtn.addEventListener('click', function () {
                goTo(currentIndex + 1, true);
                startTimer();
            });
        }

        dots.forEach(function (dot) {
            dot.addEventListener('click', function () {
                var idx = parseInt(dot.getAttribute('data-slide-dot') || '0', 10);
                if (!isNaN(idx)) {
                    goTo(idx, true);
                    startTimer();
                }
            });
        });

        if (toggleBtn) {
            toggleBtn.addEventListener('click', function () {
                userPaused = !userPaused;
                syncPlayToggleUI();
                if (userPaused) stopTimer();
                else startTimer();
            });
        }

        root.addEventListener('mouseenter', function () {
            hoveredOrFocused = true;
            stopTimer();
        });

        root.addEventListener('mouseleave', function () {
            hoveredOrFocused = false;
            startTimer();
        });

        root.addEventListener('focusin', function () {
            hoveredOrFocused = true;
            stopTimer();
        });

        root.addEventListener('focusout', function (event) {
            if (!root.contains(event.relatedTarget)) {
                hoveredOrFocused = false;
                startTimer();
            }
        });

        root.addEventListener('keydown', function (event) {
            if (event.key === 'ArrowLeft') {
                event.preventDefault();
                goTo(currentIndex - 1, true);
                startTimer();
            } else if (event.key === 'ArrowRight') {
                event.preventDefault();
                goTo(currentIndex + 1, true);
                startTimer();
            } else if (event.key === 'Home') {
                event.preventDefault();
                goTo(0, true);
                startTimer();
            } else if (event.key === 'End') {
                event.preventDefault();
                goTo(slides.length - 1, true);
                startTimer();
            }
        });

        // Passive touch-swipe gestures on mobile
        if (viewport) {
            var touchStartX = 0;
            var touchStartY = 0;

            viewport.addEventListener('touchstart', function (event) {
                if (event.touches.length !== 1) return;
                touchStartX = event.touches[0].clientX;
                touchStartY = event.touches[0].clientY;
            }, { passive: true });

            viewport.addEventListener('touchend', function (event) {
                if (!event.changedTouches.length) return;
                var dx = event.changedTouches[0].clientX - touchStartX;
                var dy = event.changedTouches[0].clientY - touchStartY;
                if (Math.abs(dx) > 45 && Math.abs(dx) > Math.abs(dy)) {
                    goTo(dx < 0 ? currentIndex + 1 : currentIndex - 1, true);
                    startTimer();
                }
            }, { passive: true });
        }

        // Pause when tab is hidden or scrolled out of viewport
        document.addEventListener('visibilitychange', function () {
            if (document.hidden) stopTimer();
            else startTimer();
        });

        if ('IntersectionObserver' in window) {
            var observer = new IntersectionObserver(function (entries) {
                entries.forEach(function (entry) {
                    inViewport = entry.isIntersecting;
                    if (inViewport) startTimer();
                    else stopTimer();
                });
            }, { threshold: 0.25 });
            observer.observe(root);
        }

        syncPlayToggleUI();
        startTimer();
    }

    function boot() {
        var slideshows = document.querySelectorAll('[data-slideshow]');
        slideshows.forEach(initSlideshow);
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();
