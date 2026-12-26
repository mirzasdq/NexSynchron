/* ==========================================================================
   NexScholar Explore Workshops Filter Enhancement
   Strict-CSP safe (no inline scripts). Filters apply on button click/Enter.
   ========================================================================== */
(function () {
    'use strict';

    function boot() {
        var root = document.querySelector('[data-explore-root]');
        if (!root) return;

        var form = root.querySelector('[data-explore-form]');
        var scopeInput = root.querySelector('[data-explore-scope-input]');
        var availabilitySelect = root.querySelector('[data-explore-availability]');
        var radioInputs = root.querySelectorAll('input[type="radio"][name="fee"]');
        var feeInputs = root.querySelectorAll('[data-explore-fee-input]');
        var searchInput = root.querySelector('[data-explore-search]');
        var cards = root.querySelectorAll('[data-explore-card]');
        var emptyBox = root.querySelector('[data-explore-empty]');
        var countEl = root.querySelector('[data-explore-visible-count]');
        var unitEl = root.querySelector('[data-explore-unit]');

        // Keep radio tile ring synced visually without submitting the form
        radioInputs.forEach(function (radio) {
            radio.addEventListener('change', function () {
                radioInputs.forEach(function (r) {
                    var tile = r.closest('.nxs-radio-tile');
                    if (tile) {
                        tile.classList.toggle('is-checked', r.checked);
                    }
                });

                if (radio.hasAttribute('data-explore-clear-fees') && radio.checked) {
                    feeInputs.forEach(function (inp) {
                        inp.value = '';
                    });
                }
            });
        });

        // Only normalize conflicting hidden scope right when Apply filters is clicked
        if (form) {
            form.addEventListener('submit', function () {
                if (availabilitySelect && scopeInput) {
                    var val = availabilitySelect.value;
                    if (val === 'available' || val === 'queue' || val === 'closed') {
                        scopeInput.value = '';
                    }
                }
            });
        }

        // Instant client-side narrowing while typing in the search bar
        if (searchInput && cards.length > 0) {
            searchInput.addEventListener('input', function () {
                var term = (searchInput.value || '').trim().toLowerCase();
                var visibleCount = 0;

                cards.forEach(function (card) {
                    var text = card.getAttribute('data-explore-search-text') || '';
                    var match = !term || text.indexOf(term) !== -1;
                    card.classList.toggle('nxs-is-hidden', !match);
                    if (match) visibleCount++;
                });

                if (countEl) {
                    countEl.textContent = String(visibleCount);
                }
                if (unitEl) {
                    unitEl.textContent = visibleCount === 1 ? 'workshop' : 'workshops';
                }
                if (emptyBox) {
                    emptyBox.classList.toggle('nxs-is-hidden', visibleCount > 0);
                }
            });
        }

        var selectedCard = root.querySelector('[data-selected-event="true"]');
        if (selectedCard && typeof selectedCard.scrollIntoView === 'function') {
            selectedCard.scrollIntoView({ behavior: 'smooth', block: 'center' });
        }
    }

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', boot);
    } else {
        boot();
    }
})();