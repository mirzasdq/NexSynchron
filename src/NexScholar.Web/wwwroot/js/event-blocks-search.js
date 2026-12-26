/* ==========================================================================
   NexScholar Event Block Live Search (Reports Page)
   Zero inline scripts (strict-CSP safe).
   ========================================================================== */
(function () {
    'use strict';

    function boot() {
        var searchInput = document.querySelector('[data-event-block-search]');
        var cards = document.querySelectorAll('[data-event-card-id]');
        var emptyBox = document.querySelector('[data-event-blocks-empty]');

        if (!searchInput || cards.length === 0) return;

        searchInput.addEventListener('input', function () {
            var term = (searchInput.value || '').trim().toLowerCase();
            var visibleCount = 0;

            cards.forEach(function (card) {
                var text = card.getAttribute('data-event-search-text') || '';
                var match = !term || text.indexOf(term) !== -1;
                card.classList.toggle('nxs-is-hidden', !match);
                if (match) visibleCount++;
            });

            if (emptyBox) {
                emptyBox.classList.toggle('nxs-is-hidden', visibleCount > 0);
            }
        });
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();
