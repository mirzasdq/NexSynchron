/* ==========================================================================
   NexScholar Event Details Page Actions (Strict-CSP safe)
   ========================================================================== */
(function () {
    'use strict';

    function boot() {
        var shareBtn = document.querySelector('[data-details-copy-link]');
        if (!shareBtn) return;

        var labelEl = shareBtn.querySelector('[data-details-copy-label]');
        var defaultText = labelEl ? labelEl.textContent : 'Share';
        var resetTimer = null;

        function showFeedback(text, success) {
            if (labelEl) labelEl.textContent = text;
            shareBtn.classList.toggle('is-copied', success);
            if (resetTimer) window.clearTimeout(resetTimer);
            resetTimer = window.setTimeout(function () {
                if (labelEl) labelEl.textContent = defaultText;
                shareBtn.classList.remove('is-copied');
            }, 2000);
        }

        function fallbackCopy(value) {
            var temp = document.createElement('textarea');
            temp.value = value;
            temp.setAttribute('readonly', 'readonly');
            temp.className = 'nxs-copy-helper';
            document.body.appendChild(temp);
            temp.select();
            var copied = false;
            try {
                copied = document.execCommand('copy');
            } catch (_) {
                copied = false;
            }
            document.body.removeChild(temp);
            return copied;
        }

        shareBtn.addEventListener('click', function () {
            var url = window.location.href;
            if (navigator.clipboard && typeof navigator.clipboard.writeText === 'function') {
                navigator.clipboard.writeText(url).then(
                    function () { showFeedback('Copied!', true); },
                    function () { showFeedback(fallbackCopy(url) ? 'Copied!' : 'Copy failed', false); }
                );
            } else {
                showFeedback(fallbackCopy(url) ? 'Copied!' : 'Copy failed', false);
            }
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();